using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

public sealed partial class FireStage
{
    /// <summary>A vehicle from the same place in every stage: whole, shot at, smoking, in flames and burnt out.</summary>
    private async Task ShowVehicle(int number)
    {
        int index = Enumerable.Range(0, m_Field!.Count).Where(thing => m_Field[thing].Thing.Kind == ThingKind.Vehicle).ElementAt(number);
        MapThing thing = m_Field[index].Thing;
        MapFixture fixture = m_Map!.Fixtures[thing.Fixture];
        var place = new Transform3D(new Basis(Vector3.Up, fixture.Yaw), WorldView.ToGodot(fixture.Position));
        Vector3 middle = (WorldView.ToGodot(thing.Bounds.Min) + WorldView.ToGodot(thing.Bounds.Max)) / 2;
        float[] from = Numbers(Value("--looks-from") ?? "2.5,1.55,-3.5");
        m_Camera.Fov = float.Parse(Value("--angle") ?? "55", System.Globalization.CultureInfo.InvariantCulture);
        m_Camera.LookAtFromPosition(place * new Vector3(from[0], from[1], from[2]), middle + (Vector3.Up * 0.15f));
        Weapon rifle = content.Weapons.All.First(weapon => weapon.Look == ShotLook.Bullet && weapon.Class == WeaponClass.Rifle);
        string[] stages = (Value("--stages") ?? "whole,damaged,smoking,burning,burning2,burnt").Split(',');
        for (int i = 0; i < stages.Length; i++)
        {
            m_World.ClearField();
            m_Field.Reset();
            (float damage, double burns, int shots, int hits) = stages[i] switch
            {
                "whole" => (0f, -1.0, 0, 0),
                "damaged" => (0.3f, -1.0, 14, 0),
                "smoking" => (0.75f, -1.0, 14, 1),
                "burning" => (1f, 5.0, 14, 2),
                "burning2" => (1f, 11.0, 14, 2),
                _ => (1f, ThingPiece.BurnSeconds + 3, 14, 2),
            };
            // Below the sides, so that the dents are where one looks
            foreach (Vector3 blast in (Vector3[])[.. new Vector3[] { new(1.3f, 0.5f, -1.4f), new(1.3f, 0.6f, 1.1f) }.Take(hits)])
            {
                Vector3 at = place * blast, way = (middle - at).Normalized();
                System.Numerics.Vector3 near = ThingBlast.NearestPoint(thing, thing.Home, WorldView.ToCore(at));
                m_Field[index].Scar(new DecorHit(DecorHitKind.Blast, near - thing.Pivot, WorldView.ToCore(way), 0.85f), 0);
            }

            await Frames(2);
            if (burns >= 0)
            {
                foreach (int pane in m_Loose!.PaneNumbersOf(m_Map, thing.Fixture))
                {
                    m_Loose.MarkGone(pane);
                }

                m_LooseView!.ShowField(m_Loose, m_Assets);
                m_Field[index].Scar(null, 15);
            }

            for (int shot = 0; shot < shots; shot++)
            {
                Vector3 aim = place * new Vector3(0.5f, 0.55f + (0.13f * (shot % 4)), -1.9f + (0.27f * shot));
                System.Numerics.Vector3 start = WorldView.ToCore(place * new Vector3(3.2f, 1.5f, -2.2f)), along = System.Numerics.Vector3.Normalize(WorldView.ToCore(aim) - start);
                m_World.ShowShot(WorldView.ToGodot(start), [HitTest.Trace(m_Map, start, along, rifle, [])], rifle, (uint)shot);
            }

            // Smoke needs a moment to rise.
            const double run = 3;
            m_Field[index].Wears(damage, burns < 0 ? null : m_Seconds + run - burns);
            await Frames(stages[i] is "whole" or "damaged" ? 40 : (int)(run * 60));
            await Draw($"vehicle-{i}-{stages[i]}");
        }
    }
}
