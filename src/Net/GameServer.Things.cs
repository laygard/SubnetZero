using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>
/// Large crates, vehicles, parasols and fences. Explosions push them around, bullets take the air out of tires. Before something moves, the
/// server makes sure in the background that it closes no way. In modes with still decoration, such as Prop Hunt, everything stays fixed.
/// </summary>
public sealed partial class GameServer
{
    private const float TireHealth = 34;

    /// <summary>An explosion this close bursts a tire.</summary>
    private const float TireBlastMeters = 2;

    /// <summary>About two grenades right beside a vehicle or a magazine make it smoke, the next ones let it burn.</summary>
    private const float VehicleHealth = 500, VehicleBlastPoints = 160, VehicleBulletShare = 0.35f;

    /// <summary>What was crushed by something large, on the scale of the health of loose things.</summary>
    private const float CrushPoints = 90;

    private ThingField m_Things;

    /// <summary>Pushes that wait until the ways of the last ones are found.</summary>
    private readonly Dictionary<int, ThingPush> m_ThingPushes = [];
    private (GameMap Original, Task<(ThingPlan Plan, NavGrid Whole)> Search)? m_ThingPlan;

    /// <summary>The ways of the bots for the moment when everything lies still.</summary>
    private (GameMap Map, NavGrid Grid)? m_ThingGrid;
    private readonly Dictionary<(int Thing, int Wheel), float> m_TireHealth = [];

    /// <summary>For tests: the large things as the server knows them.</summary>
    public ThingField LargeThings => m_Things;

    /// <summary>For tests: the map as it is now.</summary>
    public GameMap CurrentMap => m_Map;

    /// <summary>For tests: nothing moves, and nobody calculates anything.</summary>
    public bool ThingsAreStill => m_ThingPlan is null && m_ThingPushes.Count == 0 && !m_Things.AnyMoving;

    private void BlastThings(Vector3 origin, float radius, int damage)
    {
        if (!DecorMoves || damage <= 0)
        {
            return;
        }

        for (int i = 0; i < m_Things.Count; i++)
        {
            ThingPiece piece = m_Things[i];
            Vector3 near = ThingBlast.NearestPoint(piece.Thing, piece.Pose, origin);
            float distance = Vector3.Distance(near, origin);
            // Something that lies askew has steps in its collision, those reach a little further than the thing.
            float spare = piece.WasPushed ? 0.3f : 0.05f;
            if (distance >= radius || !m_Map.IsOpenTo(piece.Thing, piece.Pose, origin, near, spare))
            {
                continue;
            }

            float share = ThingBlast.ShareAt(distance, radius) * MathF.Min(1, damage / 100f);
            byte flat = 0;
            if (piece.Thing.Kind == ThingKind.Vehicle)
            {
                List<WheelInfo> wheels = WheelsOf(piece);
                for (int wheel = 0; wheel < wheels.Count; wheel++)
                {
                    if (Vector3.Distance(piece.Thing.Place(piece.Pose, WheelAt(piece, wheels[wheel])), origin) < TireBlastMeters)
                    {
                        flat |= (byte)(1 << wheel);
                    }
                }
            }

            if (share > 0.08f && piece.Thing.Kind is ThingKind.Vehicle or ThingKind.Crate)
            {
                Vector3 middle = (piece.Thing.Bounds.Min + piece.Thing.Bounds.Max) / 2, at = piece.Thing.Back(piece.Pose, near), from = piece.Thing.Back(piece.Pose, origin);
                Vector3 through = middle - from;
                MarkThing(i, new DecorHit(DecorHitKind.Blast, at - piece.Thing.Pivot, through.LengthSquared() > 1e-4f ? Vector3.Normalize(through) : -Vector3.UnitY, MathF.Min(1, share)), flat);
            }
            else if (flat != 0)
            {
                MarkThing(i, null, flat);
            }

            HarmVehicle(i, share * VehicleBlastPoints / VehicleHealth);
            if (!piece.IsMoving && ThingBlast.On(piece.Thing, piece.Pose, i, origin, radius, damage) is ThingPush push)
            {
                PushThing(push);
            }
        }
    }

    /// <summary>For pictures and tests: one push without an explosion.</summary>
    public void PushThing(ThingPush push)
    {
        m_ThingPushes[push.Index] = m_ThingPushes.TryGetValue(push.Index, out ThingPush before) ? push with { Velocity = Shorten(before.Velocity + push.Velocity, 9), Spin = before.Spin + push.Spin } : push;
    }

    /// <summary>What stands above or beside a new hole may fall.</summary>
    private void LoosenThings(in Aabb hole)
    {
        if (!DecorMoves)
        {
            return;
        }

        var around = new Aabb(hole.Min - new Vector3(0.1f), hole.Max + new Vector3(0.1f));
        for (int i = 0; i < m_Things.Count; i++)
        {
            if (m_Things[i].Thing.Boxes.Count > 0 && !m_Things[i].IsMoving && ThingField.SpaceAt(m_Things[i].Thing, m_Things[i].End).Overlaps(around))
            {
                m_ThingPushes.TryAdd(i, new ThingPush(i, Vector3.Zero, Vector3.Zero));
            }
        }
    }

    private void MarkThing(int index, DecorHit? hit, byte flatTires)
    {
        if (m_Things[index].Scar(hit, flatTires))
        {
            SendToAll(new ThingHurtMessage((byte)index, m_Things[index].FlatTires, hit));
        }
    }

    /// <summary>At the end a vehicle burns. It loses its glass and its tires then, but it does not explode and its fire hurts nobody.</summary>
    private void HarmVehicle(int index, float share)
    {
        ThingPiece piece = m_Things[index];
        if (piece.Thing.Kind != ThingKind.Vehicle || m_Map.Fixtures[piece.Thing.Fixture].Type.Paint is null || !piece.Harm(share, DecorSeconds))
        {
            return;
        }

        SendToAll(WornOf(index));
        if (piece.BurnsFrom is null)
        {
            return;
        }

        MarkThing(index, null, (byte)((1 << WheelsOf(piece).Count) - 1));
        foreach (int pane in m_Decor.PaneNumbersOf(m_Map, piece.Thing.Fixture).ToList())
        {
            if (Exists(pane))
            {
                BreakDecor(pane, null, Vector3.UnitY);
            }
        }
    }

    private VehicleWornMessage WornOf(int index) =>
        new((byte)index, (byte)MathF.Round(m_Things[index].Damage * byte.MaxValue), m_Things[index].BurnsFrom is double from ? Math.Max(1, (uint)Math.Round(from * Settings.TickRate)) : 0);

    private List<WheelInfo> WheelsOf(ThingPiece piece) => WheelInfo.Of(m_Map.Fixtures[piece.Thing.Fixture].Type);

    /// <summary>Middle of a wheel while the vehicle is at home.</summary>
    private Vector3 WheelAt(ThingPiece piece, in WheelInfo wheel)
    {
        MapFixture fixture = m_Map.Fixtures[piece.Thing.Fixture];
        return fixture.Position + DecorInfo.Turn(wheel.Center, fixture.Yaw);
    }

    private static Aabb SpaceOf(SolidInfo part)
    {
        Vector3 center = new(part.Center[0], part.Center[1], part.Center[2]), half = new Vector3(part.Size[0], part.Size[1], part.Size[2]) / 2;
        return new Aabb(center - half, center + half);
    }

    /// <summary>A bullet or a blade that hits a vehicle, perhaps in one of its tires.</summary>
    private void HurtVehicles(Weapon weapon, Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        float length = way.Length();
        if (!DecorMoves || length < 1e-4f)
        {
            return;
        }

        way /= length;
        for (int i = 0; i < m_Things.Count; i++)
        {
            ThingPiece piece = m_Things[i];
            if (piece.Thing.Kind != ThingKind.Vehicle || piece.IsMoving || !(ThingField.Intersect(piece.Thing, piece.Pose, from, way) <= length + 0.05f))
            {
                continue;
            }

            MapFixture fixture = m_Map.Fixtures[piece.Thing.Fixture];
            Vector3 start = DecorInfo.Turn(piece.Thing.Back(piece.Pose, from) - fixture.Position, -fixture.Yaw);
            Vector3 along = DecorInfo.Turn(Vector3.Transform(way, Quaternion.Conjugate(piece.Pose.Turn)), -fixture.Yaw);
            // Most bullets go through sheet metal and end behind the vehicle. What flies past it or only through its windows does not count.
            if (weapon.Class != WeaponClass.Melee && (fixture.Type.Solids ?? []).Any(part => part.Build != BoxBuild.Glass && SpaceOf(part).Intersect(start, along) is (float meets, _) && meets <= length + 0.05f))
            {
                HarmVehicle(i, weapon.Damage * weapon.DamageShareAt(length) * VehicleBulletShare / VehicleHealth);
            }

            List<WheelInfo> wheels = WheelInfo.Of(fixture.Type);
            for (int wheel = 0; wheel < wheels.Count; wheel++)
            {
                WheelInfo one = wheels[wheel];
                Vector3 half = new(one.Width / 2, one.Radius, one.Radius);
                if ((piece.FlatTires & (1 << wheel)) != 0 || new Aabb(one.Center - half, one.Center + half).Intersect(start, along) is not (float near, _) || near > length + 0.05f)
                {
                    continue;
                }

                // The rim is of metal, only what is around it bursts.
                Vector3 place = start + (along * near) - one.Center;
                float middle = new Vector2(place.Y, place.Z).Length() / one.Radius;
                if (middle is > 1.05f or < 0.55f)
                {
                    continue;
                }

                float left = m_TireHealth.GetValueOrDefault((i, wheel), TireHealth) - (weapon.Damage * weapon.DamageShareAt(near));
                m_TireHealth[(i, wheel)] = left;
                if (left <= 0)
                {
                    MarkThing(i, null, (byte)(1 << wheel));
                }
            }
        }
    }

    private void UpdateThings()
    {
        if (m_Things.AnyMoving)
        {
            List<int> arrived = m_Things.Move(DecorSeconds);
            m_Decor.Carry(m_Things, m_Map);
            if (arrived.Count > 0)
            {
                Land(arrived);
            }
        }

        if (m_ThingPlan is (GameMap original, Task<(ThingPlan Plan, NavGrid Whole)> search) && search.IsCompleted)
        {
            m_ThingPlan = null;
            if (m_Map.Original == original)
            {
                m_WholeGrid ??= search.Result.Whole;
                Begin(search.Result.Plan);
            }
        }

        if (m_ThingPlan is null && m_ThingPushes.Count > 0)
        {
            // Those that are on their way already do not listen.
            List<ThingPush> pushes = [.. m_ThingPushes.Values.Where(push => !m_Things[push.Index].IsMoving)];
            m_ThingPushes.Clear();
            if (pushes.Count > 0)
            {
                (GameMap map, IReadOnlyList<ThingPlace> ends, NavGrid? whole, float water) = (m_Map, m_Things.Ends, m_WholeGrid, WaterLevel);
                m_ThingPlan = (map.Original, Task.Run(() =>
                {
                    NavGrid before = whole ?? new NavGrid(map.Original);
                    return (ThingPlan.Make(map, ends, pushes, before, water), before);
                }));
            }
        }
    }

    private void Begin(ThingPlan plan)
    {
        if (plan.Ways.Count == 0)
        {
            return;
        }

        double now = DecorSeconds;
        List<(Aabb Space, Vector3 Velocity)> left = [];
        foreach ((ThingPush push, TumblePath path, Quaternion turn) in plan.Ways)
        {
            left.Add((ThingField.SpaceAt(m_Things[push.Index].Thing, m_Things[push.Index].End), push.Velocity));
            var way = new DecorPush(push.Index, now, push.Velocity, push.Spin, path.End.Center, turn, MathF.Max(TumblePath.PoseSeconds, MathF.Round(path.Seconds * DecorPush.DurationUnits) / DecorPush.DurationUnits), false);
            m_Things.Begin(way, path);
            SendToAll(new ThingPushedMessage(new DecorPushedMessage(way, Tick)));
        }

        m_Map = m_Map.WithPlaces(m_Things.Places);
        m_ThingGrid = plan.Grid is null ? m_ThingGrid : (plan.Map, plan.Grid);
        // Small things that have stood on it
        foreach ((Aabb space, Vector3 velocity) in left)
        {
            for (int i = 0; i < m_Decor.Count; i++)
            {
                DecorPiece piece = m_Decor[i];
                if (Exists(i) && IsLoose(i) && piece.Type.CanMove && !piece.IsMoving && MathF.Abs(piece.Position.Y - space.Max.Y) < 0.15f
                    && piece.Center.X > space.Min.X && piece.Center.X < space.Max.X && piece.Center.Z > space.Min.Z && piece.Center.Z < space.Max.Z)
                {
                    AddPush(i, velocity * 0.6f, new Vector3(velocity.Z, 0.3f, -velocity.X) * 0.5f);
                }
            }
        }
    }

    /// <summary>What has arrived is solid again. Nobody and nothing may be inside of it.</summary>
    private void Land(List<int> arrived)
    {
        GameMap before = m_Map;
        m_Map = m_Map.WithPlaces(m_Things.Places);
        if (!m_Things.AnyMoving)
        {
            if (m_ThingGrid is (GameMap map, NavGrid grid) && map.Stages.SequenceEqual(m_Map.Stages))
            {
                m_NextGrid = null;
                if (m_Grid is not null)
                {
                    UseWays(grid, m_Map);
                }
            }
            else if (m_Grid is not null)
            {
                FindWays();
            }
        }

        NavGrid? ways = m_ThingGrid?.Grid;
        if (!m_Things.AnyMoving)
        {
            m_ThingGrid = null;
        }

        List<MapBox> solid = [];
        foreach (int index in arrived)
        {
            m_Things[index].Thing.AddBoxes(m_Map.Original.Boxes, m_Things[index].End.Pose, solid);
        }

        foreach (Session session in m_Sessions.Values.Where(session => session.Alive))
        {
            StepAside(session, before, ways);
        }

        foreach (Entity entity in m_Entities.Values)
        {
            Vector3 half = entity.Description.Size / 2;
            var body = new Aabb(entity.Position - half, entity.Position + half);
            if (!entity.Description.Hovers && solid.Exists(box => box.Bounds.Overlaps(body)) && FreePlace(entity.Position, before, place => new Aabb(place - half, place + half)) is Vector3 beside)
            {
                ((IScriptEntity)entity).Position = beside;
            }
        }

        for (int i = 0; i < m_Decor.Count; i++)
        {
            if (Exists(i) && IsLoose(i) && m_Decor[i].Type.Explosive is null && solid.Exists(box => box.Bounds.Overlaps(new Aabb(m_Decor[i].Center, m_Decor[i].Center))))
            {
                DamageDecor(i, null, null, CrushPoints, Vector3.UnitY);
            }
        }
    }

    /// <summary>Whoever stands inside of something that has just become solid is put right beside it.</summary>
    /// <param name="without">The map without it.</param>
    private void StepAside(Session session, GameMap without, NavGrid? ways)
    {
        Vector3 place = session.State.Position;
        float height = session.State.Height;
        bool caught = !m_Map.IsFree(PlayerState.BoundsAt(place, height)) && without.IsFree(PlayerState.BoundsAt(place, height));
        if (caught && FreePlace(place, without, spot => PlayerState.BoundsAt(spot, height)) is Vector3 beside)
        {
            (place, caught) = (beside, false);
        }

        // A gap that is too narrow to get out of is no place either.
        if ((caught || (ways is not null && !ways.CanReturn(place))) && (ways ?? m_Grid)?.NearestOpenPlace(place) is Vector3 open)
        {
            place = open + new Vector3(0, 0.02f, 0);
        }

        if (place != session.State.Position)
        {
            ((IScriptPlayer)session).Position = place;
        }
    }

    /// <summary>The closest place around something where it fits, on this side of the walls.</summary>
    private Vector3? FreePlace(Vector3 place, GameMap without, Func<Vector3, Aabb> bodyAt)
    {
        const int ways = 16;
        var chest = new Vector3(0, 0.5f, 0);
        for (float reach = 0.1f; reach < 3.2f; reach += 0.15f)
        {
            for (int i = 0; i < ways; i++)
            {
                (float sine, float cosine) = MathF.SinCos(i * MathF.Tau / ways);
                Vector3 beside = place + (new Vector3(cosine, 0, sine) * reach);
                if (m_Map.IsFree(bodyAt(beside)) && without.IsFreeLine(place + chest, beside - place) && !m_Map.IsOutside(beside))
                {
                    return beside;
                }
            }
        }

        return null;
    }

    /// <summary>The clients do the same when they hear that the field is cleared. The map itself is reset together with the walls.</summary>
    private void ResetThings()
    {
        m_Things.Reset();
        m_ThingPushes.Clear();
        m_TireHealth.Clear();
        (m_ThingPlan, m_ThingGrid) = (null, null);
    }

    private void ChangeThings(GameMap map)
    {
        m_Things = new ThingField(map);
        m_ThingPushes.Clear();
        m_TireHealth.Clear();
        (m_ThingPlan, m_ThingGrid) = (null, null);
    }

    private void SendThings(Session session)
    {
        for (int i = 0; i < m_Things.Count; i++)
        {
            ThingPiece piece = m_Things[i];
            if (piece.Damage > 0)
            {
                SendTo(session, WornOf(i));
            }

            if (piece.LastPush is DecorPush push)
            {
                SendTo(session, new ThingPushedMessage(new DecorPushedMessage(push, Tick)));
            }

            foreach (DecorHit hit in piece.Hits)
            {
                SendTo(session, new ThingHurtMessage((byte)i, piece.FlatTires, hit));
            }

            if (piece.Hits.Count == 0 && piece.FlatTires != 0)
            {
                SendTo(session, new ThingHurtMessage((byte)i, piece.FlatTires, null));
            }
        }
    }
}
