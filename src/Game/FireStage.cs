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
/// godot --fixed-fps 60 -- --fire folder --place map,x,y,z,yaw [--weapons id,id] [--blasts 8.5,5,0] [--burning 3.4] [--quality 0-3] [--size 960,540]
/// [--calm 3] [--moments 9,36] [--views "from x,y,z,to x,y,z,explosion x,y,z,radius,frames…;…"]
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
        ModAssets.MapModel? model = null;
        m_Assets.MapWork(map, read => model = read).Run().Store();
        foreach (LoadStep _ in m_World.Build(map, m_Assets, model!, new GraphicsChoice(int.Parse(Value("--quality") ?? "1", System.Globalization.CultureInfo.InvariantCulture)), new LoadingJob(_ => [])))
        {
        }

        float[] numbers = Numbers(string.Join(',', place.Skip(1)));
        m_Camera.Position = new Vector3(numbers[0], numbers[1], numbers[2]);
        m_Camera.RotationDegrees = new Vector3(0, numbers[3], 0);
        m_World.SetNight(Value("--night") is not null);
        RenderingServer.RenderLoopEnabled = false;
        Run();
    }

    private async void Run()
    {
        await Frames(5);
        foreach (string id in Value("--weapons")?.Split(',') ?? [])
        {
            await ShowWeapon(content.Weapons.All.First(weapon => weapon.Id == id));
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
            m_Camera.LookAtFromPosition(new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]));
            await Frames(2);
            await Draw($"{name}-000");
            if (n.Length > 9)
            {
                m_World.ShowExplosion(new Vector3(n[6], n[7], n[8]), n[9]);
                int gone = 0;
                foreach (float moment in n.Skip(10))
                {
                    await Frames((int)moment - gone);
                    gone = (int)moment;
                    await Draw($"{name}-{gone:000}");
                }
            }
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

    private async Task ShowWeapon(Weapon weapon)
    {
        string name = weapon.Id.Split(':')[1];
        byte number = (byte)content.Weapons.All.ToList().FindIndex(other => other.Id == weapon.Id);
        CharacterLook look = content.Characters[0].LookOf(0);
        var view = new ViewModel();
        m_Camera.AddChild(view);
        view.Equip(m_Assets, weapon, null, m_Assets.CreateModel(look.Arms, OwnArms.Prepare), look.Gloves ?? look.Arms, sharp: true);
        var state = new PlayerState { OnGround = true, ActiveSlot = 1, Primary = new WeaponSlot(number, (short)weapon.Magazine, 100) };
        async Task Hold(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                view.Update(new ViewFrame(state, weapon, 60, 0, Vector2.Zero, false), 1f / 60);
                m_World.ShowBarrel(view.Muzzle, view.Heat, 1f / 60);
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

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Draw(string name)
    {
        // Time stands still, otherwise the picture would be one of a later moment.
        GetTree().Paused = true;
        RenderingServer.RenderLoopEnabled = true;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        m_View.GetTexture().GetImage().SaveJpg($"{folder}/{name}.jpg", 0.92f);
        RenderingServer.RenderLoopEnabled = false;
        GetTree().Paused = false;
    }
}
