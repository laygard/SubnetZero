using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>
/// Shows muzzle flashes, explosions and burning ground on a map, moment by moment, without a match. Start with:
/// godot --fixed-fps 60 -- --fire folder --place map,x,y,z,yaw[,pitch] [--weapons id,id] [--blasts 8.5,5,0] [--burning 3.4] [--smokes 3.6 [--measure 1]] [--quality 0-3] [--size 960,540] [--parts glow=0]
/// [--only-sights 1]: of each weapon only what one sees while aiming, [--sight-cost 1]: and what that costs, only with a real card
/// [--compare rays=1/rays=2] [--stay 1] [--calm 3] [--weather 1|2] [--flash 3] [--moments 9,36] [--views "from x,y,z,to x,y,z,explosion x,y,z,radius,frames…;…"], a single number instead of an explosion: so many bullet holes
/// [--map-views overview,street]: places, or how many of them, from <see cref="Tour.MapViews"/>
/// [--turning 3]: one picture of a view that turns by so many degrees each time
/// [--compare soft_lamps=1/soft_lamps=2]: each of these places once more with other parts, without loading again
/// [--people x,z,yaw,character,person,weapon,speed[,crouched[,turn[,fall[,shoots[,pitch]]]]]/…]: figures that have just walked to these places, weapons by their number in the list, turn in degrees per second, a fall in meters, 1 to shoot, look up in degrees; [--film 6]: a picture of it every so many frames
/// [--flood 10.6]: how high the water stands on a map where it rises
/// [--hits upscaling=0/glow=0,reflections=0]: bullets, once for each group of changed parts
/// </summary>
public sealed partial class FireStage(ModContent content, string folder) : Node
{
    /// <summary>Pictures after the start of an explosion.</summary>
    private static readonly int[] m_Moments = [1, 4, 9, 18, 36, 66, 104];

    private readonly ModAssets m_Assets = new(content);
    private readonly SubViewport m_View = new() { RenderTargetUpdateMode = SubViewport.UpdateMode.Always, OwnWorld3D = true };
    private readonly Camera3D m_Camera = new() { Fov = 75, Near = 0.03f };
    private readonly WorldView m_World = new();

    public static FireStage? FromCommandLine(Func<IReadOnlyList<string>, ModContent> load) => Value("--fire") is string folder ? new FireStage(load([]), folder) : null;

    /// <summary>The quality, with single parts changed as in "upscaling=2,glow=0". The names are those of the file with the settings.</summary>
    private static GraphicsChoice Graphics(string? parts) => new(
        int.Parse(Value("--quality") ?? "1", System.Globalization.CultureInfo.InvariantCulture),
        (parts?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? []).Select(part => part.Split('=')).ToDictionary(part => part[0], part => int.Parse(part[1], System.Globalization.CultureInfo.InvariantCulture)));

    private static string? Value(string name)
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        return Array.IndexOf(arguments, name) is >= 0 and int i && i + 1 < arguments.Length ? arguments[i + 1] : null;
    }

    private static float[] Numbers(string? text) => text is null ? [] : [.. text.Split(',').Select(part => float.Parse(part, System.Globalization.CultureInfo.InvariantCulture))];

    public override void _ExitTree() => m_Assets.Dispose();

    public override void _Ready()
    {
        Directory.CreateDirectory(folder);
        float[] size = Numbers(Value("--size") ?? "960,540");
        m_View.Size = new Vector2I((int)size[0], (int)size[1]);
        AddChild(m_View);
        m_View.AddChild(m_Camera);
        m_View.AddChild(m_World);
        string[] place = (Value("--place") ?? "base:arena,0,1.7,0,0").Split(',');
        GameMap map = content.Maps[place[0]];
        (m_Map, m_Field) = (map, new ThingField(map));
        ModAssets.MapModel? model = null;
        m_Assets.MapWork(map, read => model = read).Run().Store();
        foreach (LoadStep _ in m_World.Build(map, m_Assets, model!, Graphics(Value("--parts")), new LoadingJob(_ => [])))
        {
        }

        // What stands around, as it does at the start of a match
        var things = new DecorView();
        m_View.AddChild(things);
        m_World.Loose = things;
        things.ShowField(new DecorField(map, content.Decor), m_Assets);

        float[] numbers = Numbers(string.Join(',', place.Skip(1)));
        m_Camera.Position = new Vector3(numbers[0], numbers[1], numbers[2]);
        m_Camera.RotationDegrees = new Vector3(numbers.Length > 4 ? numbers[4] : 0, numbers[3], 0);
        // "--night 2" is pitch dark.
        m_World.SetNight(Value("--night") is not null, Value("--night") == "2");
        m_World.SetWeather((Weather)int.Parse(Value("--weather") ?? "0", System.Globalization.CultureInfo.InvariantCulture));
        m_World.ShowAlert(Value("--alert") is not null, 1, Value("--emergency") is not null);
        // With "--flash 3" the third lightning stands in the sky.
        m_World.WorldSeconds = Value("--flash") is string number ? StormPlan.Of(int.Parse(number, System.Globalization.CultureInfo.InvariantCulture)).Second + 0.03 : 0;
        RenderingServer.RenderLoopEnabled = false;
        Run();
    }

    private ThingField? m_Field;
    private double m_Seconds;

    private readonly System.Collections.Generic.Dictionary<PlayerFigure, Net.PlayerSnapshot> m_People = [];

    public override void _Process(double delta)
    {
        m_Seconds += delta;
        m_Field!.Move(m_Seconds);
        m_World.ShowThings(m_Field, m_Seconds);
        // "--torch 1" is the own one, 2 those of the others, 3 all.
        m_World.ShowTorches(m_Camera, Value("--torch") is "1" or "3", m_People.Select(entry => (entry.Key, entry.Value)), (float)delta);
        m_World.ShowWalls(m_Map!.WithPlaces(m_Field.Places));
    }

    private GameMap? m_Map;

    /// <summary>What the server does with the large things around an explosion.</summary>
    private void Push(Vector3 center, float radius)
    {
        System.Numerics.Vector3 origin = WorldView.ToCore(center);
        List<ThingPush> pushes = [];
        for (int i = 0; i < m_Field!.Count; i++)
        {
            MapThing thing = m_Field[i].Thing;
            System.Numerics.Vector3 near = ThingBlast.NearestPoint(thing, m_Field[i].Pose, origin), way = (thing.Bounds.Min + thing.Bounds.Max) / 2;
            float share = ThingBlast.ShareAt(System.Numerics.Vector3.Distance(near, origin), radius);
            if (share > 0.08f)
            {
                m_Field[i].Scar(new DecorHit(DecorHitKind.Blast, near - thing.Pivot, System.Numerics.Vector3.Normalize(way - origin), Math.Min(1, share)), (byte)(share > 0.7f ? 15 : 0));
            }

            // With "--stay 1" they only get their damage.
            if (Value("--stay") is null && ThingBlast.On(thing, m_Field[i].Pose, i, origin, radius, 100) is ThingPush push)
            {
                pushes.Add(push);
            }
        }

        foreach ((ThingPush push, TumblePath path, System.Numerics.Quaternion turn) in ThingPlan.Make(m_Map!, m_Field.Ends, pushes, null, float.NegativeInfinity).Ways)
        {
            m_Field.Begin(new DecorPush(push.Index, m_Seconds, push.Velocity, push.Spin, path.End.Center, turn, path.Seconds, false), path);
        }
    }

    private async void Run()
    {
        await Frames(5);
        // The view would be drawn even with the loop off, and waiting for lamps takes minutes then without a graphics card.
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        if (Value("--turning") is string degrees)
        {
            await ShowTurn(Numbers(degrees)[0]);
        }

        bool early = Value("--weapons") is not null;
        if (early)
        {
            await ShowPeople();
        }

        foreach (string id in Value("--weapons")?.Split(',') ?? [])
        {
            await ShowWeapon(content.Weapons.All.First(weapon => weapon.Id == id));
        }

        foreach (string parts in Value("--hits")?.Split('/') ?? [])
        {
            await ShowHits(parts);
        }

        // Low above the ground, a good look away
        Vector3 ahead = -m_Camera.GlobalBasis.Z * float.Parse(Value("--away") ?? "8", System.Globalization.CultureInfo.InvariantCulture);
        Vector3 ground = m_World.GroundBelow(m_Camera.Position + ahead) + (Vector3.Up * float.Parse(Value("--up") ?? "0.15", System.Globalization.CultureInfo.InvariantCulture));
        m_Camera.LookAt(ground + (Vector3.Up * 1.1f));
        for (int i = 0; i < int.Parse(Value("--calm") ?? "0", System.Globalization.CultureInfo.InvariantCulture); i++)
        {
            // Only the wind
            await Frames(18);
            await Draw($"calm-{i:00}");
        }

        foreach (string view in Value("--views")?.Split(';') ?? [])
        {
            // From where, to where, where the explosion is, its radius, and when the picture is taken: before it and at these frames
            float[] n = Numbers(view);
            string name = $"view-{n[0]:0}-{n[2]:0}";
            m_World.ClearField();
            m_Field!.Reset();
            m_Camera.LookAtFromPosition(new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]));
            for (int i = 0; n.Length == 7 && i < n[6]; i++)
            {
                Shoot(((i % 4) - 1.5f) * 0.2f, (((i / 4) % 2) - 0.5f) * 0.24f);
            }

            await Frames(n.Length == 7 ? 150 : 2);
            await Draw($"{name}-000");
            if (Value("--time") is string pictures)
            {
                int count = int.Parse(pictures, System.Globalization.CultureInfo.InvariantCulture);
                Weather weather = (Weather)int.Parse(Value("--weather") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
                foreach (string without in (string[])["dry", "", "drops", "sky", "shadows", "ground", "water", "dry"])
                {
                    m_World.SetWeather(Weather.Dry);
                    Rain.Left = [without];
                    m_World.SetWeather(without == "dry" ? Weather.Dry : weather);
                    await Measure($"{name} {(without == "dry" ? "dry" : without == "" ? "with everything" : $"without {without}")}", count);
                }
            }

            if (n.Length > 9)
            {
                m_World.ShowExplosion(new Vector3(n[6], n[7], n[8]), n[9]);
                Push(new Vector3(n[6], n[7], n[8]), n[9]);
                int gone = 0;
                foreach (float moment in n.Skip(10))
                {
                    await Frames((int)moment - gone);
                    gone = (int)moment;
                    await Draw($"{name}-{gone:000}");
                }
            }
        }

        if (!early)
        {
            await ShowPeople();
        }

        // The places that the tours of the maps show too, but without a match. So it also works where a picture takes long.
        string map = (Value("--place") ?? "base:arena").Split(',')[0].Split(':')[1];
        string shown = Value("--map-views") ?? "";
        foreach ((string name, Vector3 from, Vector3 to) in shown == "" ? [] : int.TryParse(shown, out int first) ? Tour.MapViews[map].Take(first) : Tour.MapViews[map].Where(view => shown.Split(',').Contains(view.Name)))
        {
            m_World.ClearField();
            m_Camera.LookAtFromPosition(from, to);
            // Lamps near a new place come on slowly.
            await Frames(75);
            await Draw($"{map}-{name}");
            for (int i = 1; i < int.Parse(Value("--alert") ?? "0", System.Globalization.CultureInfo.InvariantCulture); i++)
            {
                // The red light swells and fades, a tenth of a second from picture to picture.
                m_World.ShowAlert(true, 0.1f, Value("--emergency") is not null);
                await Frames(1);
                await Draw($"{map}-{name}-alert-{i:00}");
            }

            foreach (string parts in Value("--compare")?.Split('/') ?? [])
            {
                m_World.SetGraphics(Graphics(parts));
                await Frames(75);
                await Draw($"{map}-{name}-{parts.Replace(',', '-').Replace("=", "")}");
            }

            m_World.SetGraphics(Graphics(Value("--parts")));
        }

        // [--looks 1,1.6,2,4,0,2[,40]/...]: from x, y, z to x, y, z, and the degrees from top to bottom
        foreach ((string look, int number) in (Value("--looks") ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries).Select((look, number) => (look, number)))
        {
            float[] at = [.. Numbers(look)];
            m_World.ClearField();
            m_Camera.LookAtFromPosition(new Vector3(at[0], at[1], at[2]), new Vector3(at[3], at[4], at[5]));
            m_Camera.Fov = at.Length > 6 ? at[6] : 75;
            Flood();

            await Frames(2);
            await Draw($"{map}-look{number}");
            foreach (string parts in Value("--compare")?.Split('/') ?? [])
            {
                m_World.SetGraphics(Graphics(parts));
                await Frames(2);
                await Draw($"{map}-look{number}-{parts.Replace(',', '-').Replace("=", "")}");
            }

            m_World.SetGraphics(Graphics(Value("--parts")));
        }

        foreach (float radius in Numbers(Value("--blasts")))
        {
            m_World.ShowExplosion(ground, radius);
            int passed = 0;
            foreach (int moment in Value("--moments") is string moments ? [.. Numbers(moments).Select(moment => (int)moment)] : m_Moments)
            {
                await Frames(moment - passed);
                passed = moment;
                await Draw($"blast-{radius.ToString(System.Globalization.CultureInfo.InvariantCulture)}-{moment:000}");
            }

            await Frames(60);
        }

        foreach (float radius in Numbers(Value("--smokes")))
        {
            await ShowSmoke(ground, radius);
        }

        foreach (float radius in Numbers(Value("--burning")))
        {
            m_World.ShowFire(ground, radius, 6, null);
            await Frames(50);
            await Draw($"burning-{radius.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            await Frames(7);
            await Draw($"burning-{radius.ToString(System.Globalization.CultureInfo.InvariantCulture)}-b");
        }

        GetTree().Quit();
    }

    /// <summary>Lets the figures walk for a moment, so that all of their movements have settled. They stay for the pictures after this.</summary>
    private async Task ShowPeople()
    {
        const float step = 1 / 60f;
        List<(PlayerFigure Figure, float[] Plan)> people = [.. (Value("--people") ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries).Select(plan => (new PlayerFigure(m_Assets), Numbers(plan)))];
        people.ForEach(person =>
        {
            person.Figure.GroundBelow = m_World.GroundBelow;
            person.Figure.Ground = feet => feet.Y - m_World.GroundBelow(feet + (Vector3.Up * 0.3f)).Y > 0.05f ? Footing.Air : Footing.Ground;
            m_View.AddChild(person.Figure);
        });
        int pictures = int.Parse(Value("--people-frames") ?? "90", System.Globalization.CultureInfo.InvariantCulture);
        for (int i = pictures; i >= 0 && people.Count > 0; i--)
        {
            foreach ((PlayerFigure figure, float[] plan) in people)
            {
                float yaw = Mathf.DegToRad(plan[2] - ((plan.Length > 8 ? plan[8] : 0) * i * step));
                Vector3 place = new Vector3(plan[0], 0, plan[1]) - (new Basis(Vector3.Up, Mathf.DegToRad(plan[2])) * Vector3.Forward * plan[6] * i * step);
                place.Y = m_World.GroundBelow(new Vector3(place.X, m_Camera.Position.Y + 0.3f, place.Z)).Y;
                // A jump from a wall that ends in the middle of the time
                float falls = (i - (pictures / 2)) * step;
                place.Y += plan.Length > 9 && falls > 0 ? Mathf.Min(plan[9], falls * falls * 9.81f) : 0;
                byte character = (byte)plan[3];
                var person = new Net.PlayerSnapshot((ushort)plan[4], WorldView.ToCore(place), yaw, plan.Length > 11 ? Mathf.DegToRad(plan[11]) : 0, plan.Length > 7 && plan[7] > 0, true, (byte)(character == 0 ? 1 : 2), false, (byte)plan[5]) { Torch = Value("--torch") is "2" or "3" };
                m_People[figure] = person;
                figure.Show(
                    person, content.Weapons, new Net.Cosmetics(character, []), null, "", false, step);
                if (plan.Length > 10 && i % 8 == 0)
                {
                    figure.ShowShot(content.Weapons.All[(int)plan[5]]);
                }
            }

            await Frames(1);
            if (Value("--film") is string between && i % int.Parse(between, System.Globalization.CultureInfo.InvariantCulture) == 0)
            {
                float[] at = Numbers(Value("--looks")!.Split('/')[0]);
                m_Camera.LookAtFromPosition(new Vector3(at[0], at[1], at[2]), new Vector3(at[3], at[4], at[5]));
                m_Camera.Fov = at.Length > 6 ? at[6] : 75;
                await Draw($"film-{pictures - i:000}");
            }
        }
    }

    /// <summary>The cloud of a grenade while it grows, stands and passes, then from its edge and from its middle.</summary>
    private async Task ShowSmoke(Vector3 ground, float radius)
    {
        const float seconds = 16;
        string name = $"smoke-{radius.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        m_World.ShowSmoke(ground, radius, seconds);
        int passed = 0;
        foreach (int moment in new[] { 15, 40, 200 })
        {
            await Frames(moment - passed);
            passed = moment;
            await Draw($"{name}-{moment:000}");
        }

        Transform3D before = m_Camera.GlobalTransform;
        Vector3 back = (before.Origin - ground) with { Y = 0 };
        back = back.Normalized();
        foreach ((string place, float share) in new[] { ("edge", 1.05f), ("middle", 0.2f) })
        {
            m_Camera.LookAtFromPosition(ground + (back * radius * share) + (Vector3.Up * 1.6f), ground - (back * 4) + (Vector3.Up * 1.5f));
            await Frames(2);
            await Draw($"{name}-{place}");
            await Measure($"{name}-{place}");
        }

        // From the other side of the sun
        m_Camera.LookAtFromPosition(ground - (back * 8) + (Vector3.Up * 1.6f), ground + (Vector3.Up * 1.4f));
        await Frames(2);
        await Draw($"{name}-behind");
        m_Camera.GlobalTransform = before;
        await Measure($"{name}-ahead");
        await Frames((int)((seconds - 1.2f) * 60) - passed);
        await Draw($"{name}-passing");
        m_World.ClearField();
        await Frames(5);
    }

    /// <summary>What the graphics card needs for a picture with and without everything that is in the air, only with "--measure 1" and a real card.</summary>
    private async Task Measure(string name)
    {
        if (Value("--measure") is null)
        {
            return;
        }

        const int pictures = 90;
        Rid view = m_View.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(view, true);
        GetTree().Paused = true;
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        RenderingServer.RenderLoopEnabled = true;
        Dictionary<bool, List<double>> times = new() { [true] = [], [false] = [] };
        // In turns, because the speed of the card changes with its temperature.
        for (int turn = 0; turn < 6; turn++)
        {
            bool shown = turn % 2 == 0;
            m_World.ShowClouds(shown);
            await Drawn(20);
            for (int i = 0; i < pictures / 3; i++)
            {
                await Drawn(1);
                times[shown].Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(view));
            }
        }

        m_World.ShowClouds(true);
        RenderingServer.RenderLoopEnabled = false;
        GetTree().Paused = false;
        double Middle(bool shown) => times[shown].Order().ElementAt(pictures / 2);
        GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Graphics card, {name}: {Middle(true):0.00} ms with smoke, {Middle(false):0.00} ms without"));
    }

    /// <summary>What a picture costs, with "--time 5" on average of five: dry, with rain, and without each part of the rain. Without a graphics card only good for comparing.</summary>
    private async Task Measure(string name, int pictures)
    {
        Rid view = m_View.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(view, true);
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        RenderingServer.RenderLoopEnabled = true;
        // The first ones still belong to what was before.
        await Frames(3);
        double sum = 0;
        for (int i = 0; i < pictures; i++)
        {
            await Frames(1);
            sum += RenderingServer.ViewportGetMeasuredRenderTimeGpu(view);
        }

        RenderingServer.RenderLoopEnabled = false;
        GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"TIME {name}: {sum / pictures:0.0} ms"));
    }

    /// <summary>One picture while the view turns, by so many degrees in every picture, and one that stands still.</summary>
    private async Task ShowTurn(float degrees)
    {
        await Draw("still");
        RenderingServer.RenderLoopEnabled = true;
        for (int i = 0; i < 6; i++)
        {
            await Drawn(1);
            m_Camera.RotateY(Mathf.DegToRad(degrees));
        }

        await Drawn(1);
        m_View.GetTexture().GetImage().SaveJpg($"{folder}/turning.jpg", 0.92f);
        m_Camera.RotateY(Mathf.DegToRad(-6 * degrees));
        RenderingServer.RenderLoopEnabled = false;
    }

    /// <summary>What the graphics card needs while aiming with a scope whose glass is real, with one that fills the screen, and from the hip.</summary>
    private async Task MeasureSights(string name, ViewModel view, Action<bool, bool> sights, Func<int, Task> hold)
    {
        if (Value("--sight-cost") is null)
        {
            return;
        }

        const int turns = 4, pictures = 25;
        Rid[] views = [m_View.GetViewportRid(), m_World.SightGlass.PictureView];
        Array.ForEach(views, one => RenderingServer.ViewportSetMeasureRenderTime(one, true));
        string[] ways = ["hip", "full screen", "glass"];
        List<double>[] times = [[], [], []], glass = [[], [], []];
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        RenderingServer.RenderLoopEnabled = true;
        // In turns, because the speed of the card changes with its temperature.
        for (int i = 0; i < turns * ways.Length; i++)
        {
            int way = i % ways.Length;
            sights(way > 0, way == 2);
            await hold(20);
            for (int picture = 0; picture < pictures; picture++)
            {
                await hold(1);
                double inside = way == 2 && view.Glass is { ZoomFov: > 0 } ? RenderingServer.ViewportGetMeasuredRenderTimeGpu(views[1]) : 0;
                glass[way].Add(inside);
                times[way].Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(views[0]) + inside);
            }
        }

        RenderingServer.RenderLoopEnabled = false;
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        sights(true, true);
        await hold(20);
        double Middle(List<double> all) => all.Order().ElementAt(all.Count / 2);
        for (int way = 0; way < ways.Length; way++)
        {
            GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"SIGHTS {name}, {ways[way]}: {Middle(times[way]):0.00} ms, of that {Middle(glass[way]):0.00} ms in the glass"));
        }
    }

    private void Flood()
    {
        if (Value("--flood") is string level)
        {
            m_World.ShowFlood(float.Parse(level, System.Globalization.CultureInfo.InvariantCulture), WaterPhase.Still, m_Camera.Position, 0);
        }
    }

    private async Task ShowWeapon(Weapon weapon)
    {
        Flood();
        string name = weapon.Id.Split(':')[1];
        byte number = (byte)content.Weapons.All.ToList().FindIndex(other => other.Id == weapon.Id);
        CharacterLook look = content.Characters[0].LookOf(0);
        var view = new ViewModel();
        m_Camera.AddChild(view);
        view.Equip(m_Assets, weapon, null, m_Assets.CreateArms(look), look.Gloves ?? look.Arms, sharp: true);
        m_World.PrepareViewModel(view);
        var state = new PlayerState { OnGround = true, ActiveSlot = 1, Primary = new WeaponSlot(number, (short)weapon.Magazine, 100) };
        async Task Hold(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                view.Update(new ViewFrame(state, weapon, 60, 0, Vector2.Zero, false), 1f / 60);
                m_World.ShowBarrel(view.Muzzle, view.Heat, 1f / 60);
                m_World.ShowAim(view.Aimed, view.SightDistance);
                // As in a match
                m_Camera.Fov = Mathf.Lerp(62, weapon.CanAim ? weapon.AimFov : state.Zoomed && !view.ShowsGlass ? weapon.ZoomFov : 62 * 0.88f, state.AimShare);
                m_World.ShowSight(m_Camera, view.Glass);
                await Frames(1);
            }
        }

        void Shoot()
        {
            view.Shoot(weapon);
            (Vector3 muzzle, Vector3 forward) = view.Flash(weapon);
            m_World.ShowOwnMuzzle(muzzle, forward, weapon);
        }

        await Hold(60);
        Shoot();
        await Hold(1);
        await Draw($"{name}-hip");
        await Hold(8);
        await Draw($"{name}-smoke");
        state.AimShare = 1;
        await Hold(60);
        await Draw($"{name}-sights");
        await MeasureSights(name, view, (aims, real) => (state.AimShare, state.Zoomed, view.HasRealScopes) = (aims ? 1 : 0, aims, real), Hold);
        if (Value("--only-sights") is not null)
        {
            view.QueueFree();
            m_World.ShowSight(m_Camera, null);
            return;
        }

        Shoot();
        await Hold(1);
        await Draw($"{name}-aimed");
        for (int i = 0; weapon.Automatic && i < 25; i++)
        {
            await Hold(5);
            Shoot();
        }

        await Hold(1);
        await Draw($"{name}-burst");
        await Hold(30);
        await Draw($"{name}-hot");
        view.QueueFree();
        m_World.ShowSight(m_Camera, null);
        m_Camera.Fov = 75;

        // The same weapon in the hands of somebody else, from the side
        Vector3 there = m_Camera.GlobalTransform * new Vector3(0, -0.1f, -1.3f);
        Vector3 aside = m_Camera.GlobalBasis.X;
        m_World.ShowMuzzle(there - (aside * 0.15f), aside, weapon);
        await Frames(1);
        await Draw($"{name}-side");
        m_World.ShowMuzzle(there, (m_Camera.GlobalPosition - there + (aside * 0.7f)).Normalized(), weapon);
        await Frames(1);
        await Draw($"{name}-front");
        m_World.ClearField();
        await Frames(10);
    }

    /// <summary>
    /// Bullets on everything ahead, with pictures that follow each other as in the game: FSR 2 and bounced light also use the pictures before.
    /// The output says how many pixels have become white since the first picture, for each of the moments.
    /// </summary>
    private async Task ShowHits(string parts)
    {
        string name = parts.Length == 0 ? "hits" : "hits-" + parts.Replace(',', '-').Replace("=", "");
        m_World.ClearField();
        m_World.SetGraphics(Graphics(parts));
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        RenderingServer.RenderLoopEnabled = true;
        await Drawn(45);
        int before = CountWhite($"{name}-000");
        for (int i = 0; i < 24; i++)
        {
            Shoot(((i % 8) - 3.5f) * 0.16f, ((i / 8) - 1.2f) * 0.14f);
        }

        List<string> white = [];
        int last = int.Parse(Value("--last") ?? "60", System.Globalization.CultureInfo.InvariantCulture);
        for (int moment = 1; moment <= last; moment++)
        {
            await Drawn(1);
            if (moment % 6 == 0 && moment <= 36)
            {
                Shoot(((moment / 6) - 3.5f) * 0.1f, 0.03f);
            }

            if (moment is 1 or 2 or 4 or 8 or 14 or 20 or 30 or 40 or 60 or 120 or 180 or 240)
            {
                white.Add($"{moment}: {CountWhite($"{name}-{moment:000}") - before}");
            }
        }

        RenderingServer.RenderLoopEnabled = false;
        GD.Print($"White pixels, {name}: {string.Join(", ", white)}");
    }

    private void Shoot(float right, float up)
    {
        Vector3 way = m_Camera.GlobalBasis * new Vector3(right, up, -1).Normalized();
        m_World.ShowHit(m_Camera.GlobalPosition + (way * 0.6f), way, content.Weapons.All.First(weapon => weapon.Look == ShotLook.Bullet && weapon.Class == WeaponClass.Rifle));
    }

    private int CountWhite(string name)
    {
        Image image = m_View.GetTexture().GetImage();
        image.SaveJpg($"{folder}/{name}.jpg", 0.95f);
        image.Convert(Image.Format.Rgb8);
        byte[] data = image.GetData();
        int count = 0;
        for (int i = 0; i < data.Length; i += 3)
        {
            count += Math.Min(data[i], Math.Min(data[i + 1], data[i + 2])) > 247 ? 1 : 0;
        }

        return count;
    }

    private async Task Drawn(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Draw(string name)
    {
        if (m_World.WantsRays)
        {
            // Rays need the map, and many pictures until there is no noise left.
            while (!m_World.KnowsRayMap)
            {
                await Frames(1);
            }

            RenderingServer.RenderLoopEnabled = true;
            m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
            while (!m_World.ShowsRays)
            {
                await Frames(1);
            }

            await Drawn(int.Parse(Value("--ray-pictures") ?? "24", System.Globalization.CultureInfo.InvariantCulture));
        }

        await Frames(2);
        if (m_World.MirrorPictures > 0)
        {
            // The engine looks at one room after the other, and only at those in view. A tiny view is enough for that.
            Vector2I size = m_View.Size;
            m_View.Size = size / 10;
            m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
            RenderingServer.RenderLoopEnabled = true;
            await Drawn(m_World.MirrorPictures);
            m_View.Size = size;
        }

        // Time stands still, otherwise the picture would be one of a later moment.
        GetTree().Paused = true;
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        RenderingServer.RenderLoopEnabled = true;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        m_View.GetTexture().GetImage().SaveJpg($"{folder}/{name}.jpg", 0.92f);
        RenderingServer.RenderLoopEnabled = false;
        // Without a graphics card everything between two pictures would take minutes.
        m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        GetTree().Paused = false;
    }
}
