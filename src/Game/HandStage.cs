using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>
/// Shows every weapon in the own hands and in the hands of a figure: at rest, aimed and while reloading. Writes pictures and the
/// places of all hands and parts for tools/assets/check_hands.py. Start with: godot -- --hands folder [--weapons id,id] [--character n] [--person n] [--mods id] [--close] [--empty]
/// </summary>
public sealed partial class HandStage(ModContent content, string folder, IReadOnlyCollection<string> wanted, byte character, bool pictures, IReadOnlyList<float> shares) : Node
{
    private const int TickRate = 60;
    private const float Aimed = -1, Resting = -2;

    /// <summary>The view of the player, the figure from its right, from its left front and from its left.</summary>
    private static readonly (Vector3 From, Vector3 To, float Fov)[] m_Eyes =
    [
        (Vector3.Zero, Vector3.Forward, 62), (new(2.1f, 1.45f, -0.35f), new(0, 1.3f, -0.3f), 32),
        (new(-1.15f, 1.6f, -1.95f), new(0.02f, 1.3f, -0.2f), 32), (new(-2.1f, 1.4f, -0.35f), new(0, 1.3f, -0.3f), 32),
    ];

    private readonly ModAssets m_Assets = new(content);
    private readonly List<object> m_Report = [];
    private readonly List<SubViewport> m_Views = [];
    private Camera3D m_Head = null!;

    /// <summary>Share of a movement for the picture, or -1 for the worst moment.</summary>
    private float m_At = -1;

    /// <summary>Which of the people of the character, see <see cref="CharacterInfo.Looks"/>.</summary>
    private readonly ushort m_Person = (ushort)Setting("--person", 0);

    public static HandStage? FromCommandLine(Func<IReadOnlyList<string>, ModContent> load)
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        string? Value(string name) => Array.IndexOf(arguments, name) is >= 0 and int i && i + 1 < arguments.Length ? arguments[i + 1] : null;
        return Value("--hands") is not string folder ? null : new HandStage(
            load(Value("--mods")?.Split(',') ?? []), folder, Value("--weapons")?.Split(',') ?? [], byte.Parse(Value("--character") ?? "0"), !arguments.Contains("--no-pictures"),
            Value("--shares")?.Split(',').Select(text => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture)).ToArray() ?? [Resting, Aimed, 0.1f, 0.22f, 0.35f, 0.5f, 0.57f, 0.66f, 0.8f, 0.92f]);
    }

    public override void _ExitTree() => m_Assets.Dispose();

    public override void _Ready()
    {
        Directory.CreateDirectory(folder);
        for (int i = 0; i < m_Eyes.Length; i++)
        {
            // --close: only the view of the player, as sharp as on the screen
            bool close = OS.GetCmdlineUserArgs().Contains("--close");
            var view = new SubViewport { Size = OS.GetCmdlineUserArgs().Contains("--fine") ? new Vector2I(3840, 2160) : close ? new Vector2I(1920, 1080) : OS.GetCmdlineUserArgs().Contains("--large") ? new Vector2I(1440, 900) : new Vector2I(480, 300), Msaa3D = close ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Disabled, OwnWorld3D = i < 2, RenderTargetUpdateMode = pictures && (i == 0 || !close) ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled };
            AddChild(view);
            m_Views.Add(view);
            if (i > 1)
            {
                view.World3D = m_Views[1].FindWorld3D();
            }

            var camera = new Camera3D { Fov = m_Eyes[i].Fov, Near = 0.03f };
            view.AddChild(camera);
            camera.LookAtFromPosition(m_Eyes[i].From, m_Eyes[i].To);
            m_Head = i == 0 ? camera : m_Head;
            if (i < 2)
            {
                // --sky: metal has something to reflect, like outside on a map
                var sky = new Sky { RadianceSize = Sky.RadianceSizeEnum.Size256, SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color(0.16f, 0.27f, 0.45f), SkyHorizonColor = new Color(0.72f, 0.72f, 0.7f), SkyCurve = 0.12f, GroundHorizonColor = new Color(0.34f, 0.3f, 0.25f), GroundBottomColor = new Color(0.09f, 0.08f, 0.07f) } };
                if (OS.GetCmdlineUserArgs().Contains("--sky"))
                {
                    view.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = sky, AmbientLightSource = Godot.Environment.AmbientSource.Sky, ReflectedLightSource = Godot.Environment.ReflectionSource.Sky, TonemapMode = Godot.Environment.ToneMapper.Agx, SsaoEnabled = true } });
                    view.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-38, -62, 0), LightEnergy = 1.8f, LightColor = new Color(1, 0.93f, 0.82f), ShadowEnabled = true });
                    continue;
                }

                view.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.55f, 0.6f, 0.65f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.7f } });
                view.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 35, 0), LightEnergy = 1.5f, ShadowEnabled = true });
            }
        }

        RenderingServer.RenderLoopEnabled = false;
        if (OS.GetCmdlineUserArgs().Contains("--moves"))
        {
            m_Head.Fov = Setting("--fov", 85);
            m_Views[0].Size = new Vector2I((int)Setting("--width", 1260), (int)Setting("--height", 540));
            m_Views.Skip(OS.GetCmdlineUserArgs().Contains("--figure") ? 3 : 1).ToList().ForEach(view => view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled);
            m_At = Setting("--at", -1);
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--map") is >= 0 and int at)
            {
                OpenMap(OS.GetCmdlineUserArgs()[at + 1]);
            }

            RunMoves();
            return;
        }

        Run();
    }

    private static float Setting(string name, float otherwise)
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        return Array.IndexOf(arguments, name) is >= 0 and int i ? float.Parse(arguments[i + 1], System.Globalization.CultureInfo.InvariantCulture) : otherwise;
    }

    private async void Run()
    {
        foreach (Weapon weapon in content.Weapons.All.Where(weapon => wanted.Count == 0 || wanted.Contains(weapon.Id)))
        {
            await Show(weapon);
        }

        File.WriteAllText($"{folder}/hands.json", JsonSerializer.Serialize(m_Report));
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task Show(Weapon weapon)
    {
        byte number = (byte)content.Weapons.All.ToList().FindIndex(other => other.Id == weapon.Id);
        CharacterLook look = content.Characters[character].LookOf(m_Person);
        var view = new ViewModel();
        m_Head.AddChild(view);
        view.Equip(m_Assets, weapon, null, m_Assets.CreateArms(look), look.Gloves ?? look.Arms, sharp: true);
        view.MagazineFell += (copy, _, _, _) => copy.QueueFree();
        var figure = new PlayerFigure(m_Assets);
        m_Views[1].AddChild(figure);
        for (ulong start = Time.GetTicksMsec(); pictures && !view.IsSharp && Time.GetTicksMsec() - start < 20_000;)
        {
            // The large pictures are read in the background.
            view.Update(new ViewFrame(new PlayerState { OnGround = true, ActiveSlot = 1, Primary = new WeaponSlot(number, (short)weapon.Magazine, 100) }, weapon, TickRate, 0, Vector2.Zero, false), 1f / TickRate);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        var cosmetics = new Cosmetics(character, []);
        foreach (float share in shares)
        {
            bool reloads = share >= 0;
            if (reloads && (weapon.ReloadSeconds <= 0 || weapon.Slot > 2))
            {
                continue;
            }

            int total = Mathf.CeilToInt(weapon.ReloadSeconds * TickRate);
            var state = new PlayerState
            {
                OnGround = true, ActiveSlot = 1, AimShare = share == Aimed ? 1 : 0, Primary = new WeaponSlot(number, reloads || OS.GetCmdlineUserArgs().Contains("--empty") ? (short)0 : (short)weapon.Magazine, 100),
                ReloadTicks = 0,
            };
            // All steps up to this moment, so that whatever falls or swings has its time.
            int steps = reloads ? 40 : 90;
            for (int i = 1; i <= steps; i++)
            {
                state.ReloadTicks = reloads ? (ushort)Math.Max(1, total - Mathf.RoundToInt(total * share * i / steps)) : (ushort)0;
                view.Update(new ViewFrame(state, weapon, TickRate, 0, Vector2.Zero, false), 1f / TickRate);
            }

            for (int i = 0; i < (share == Resting ? 12 : 3); i++)
            {
                figure.Show(new PlayerSnapshot(m_Person, System.Numerics.Vector3.Zero, 0, 0, false, true, 0, false, number, reloads), content.Weapons, cosmetics, null, "", false, 1f / TickRate);
                if (figure.Hold is not null)
                {
                    figure.Hold.FixedReload = reloads ? share : null;
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                // Parts of the weapon move once in every frame, the hands follow them.
                view.Update(new ViewFrame(state, weapon, TickRate, 0, Vector2.Zero, false), 1f / TickRate);
            }

            if (pictures)
            {
                // Nothing is drawn in between, that takes most of the time.
                RenderingServer.RenderLoopEnabled = true;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                for (int i = 0; i < (OS.GetCmdlineUserArgs().Contains("--close") ? 1 : m_Views.Count); i++)
                {
                    m_Views[i].GetTexture().GetImage().SaveJpg($"{folder}/{weapon.Id.Replace(':', '_')}-{Moment(share)}-{i}.jpg", OS.GetCmdlineUserArgs().Contains("--fine") ? 0.97f : 0.9f);
                }

                RenderingServer.RenderLoopEnabled = false;
            }

            if (figure.Hold is FigureHold hold)
            {
                // The bones only have the places they are drawn at while the skeleton works on them.
                void Processed() => Report(weapon, share, "figure", figure.HeldWeapon!, hold.GetSkeleton());
                hold.ModificationProcessed += Processed;
                await ToSignal(hold, SkeletonModifier3D.SignalName.ModificationProcessed);
                hold.ModificationProcessed -= Processed;
            }

            Report(weapon, share, "view", view.Model!, ModAssets.FindAll<Skeleton3D>(view).FirstOrDefault());
        }

        view.QueueFree();
        figure.QueueFree();
    }

    private static string Moment(float share) => share == Resting ? "0rest" : share == Aimed ? "1aim" : $"r{share:0.00}";

    private void Report(Weapon weapon, float share, string who, WeaponModel model, Skeleton3D? skeleton)
    {
        if (skeleton is null)
        {
            return;
        }

        Transform3D seen = model.GlobalTransform.AffineInverse() * skeleton.GlobalTransform;
        if (who == "figure" && model.GetParent() is Node3D hand && skeleton.FindBone("weapon") is >= 0 and int bone)
        {
            seen = (skeleton.GetBoneGlobalPose(bone) * hand.Transform * model.Transform).AffineInverse();
        }

        var hands = new Dictionary<string, object>();
        foreach ((string side, string tail) in new[] { ("right", "_r"), ("left", "_l") })
        {
            int wrist = skeleton.FindBone("hand" + tail);
            if (wrist < 0 || skeleton.GetParentOrNull<Node3D>()?.IsVisibleInTree() != true || (who == "view" && model.SupportHand is null && side == "left"))
            {
                continue;
            }

            var turns = new[] { wrist }.Concat(OwnArms.FingersOf(skeleton, tail)).Select(joint => joint < 0 ? [] : Turned(seen, skeleton, joint)).ToArray();
            hands[side] = new { at = Numbers(seen * skeleton.GetBoneGlobalPose(wrist).Origin), turns };
        }

        var parts = new[] { model.Magazine, model.Cylinder, model.Barrels, model.Round, model.Cover, model.Handle }.OfType<MovingPart>()
            .Select(part => new { name = part.Node.Name.ToString(), shown = part.Node.Visible, at = Numbers(part.Offset.Origin), turn = Numbers(part.Offset.Basis.GetRotationQuaternion()) }).ToArray();
        m_Report.Add(new { weapon = weapon.Id, model = weapon.Model, share, moment = Moment(share), who, hands, parts });
    }

    private static float[] Turned(Transform3D seen, Skeleton3D skeleton, int bone) =>
        Numbers((seen.Basis.GetRotationQuaternion() * skeleton.GetBoneGlobalPose(bone).Basis.GetRotationQuaternion() * skeleton.GetBoneGlobalRest(bone).Basis.GetRotationQuaternion().Inverse()).Normalized());

    private static float[] Numbers(Vector3 at) => [at.X, at.Y, at.Z];

    private static float[] Numbers(Quaternion turn) => [turn.X, turn.Y, turn.Z, turn.W];
}
