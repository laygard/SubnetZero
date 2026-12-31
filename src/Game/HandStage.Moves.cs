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
/// The own arms in every movement: blows, throws, reloads, tricks, running, falling and turning, with and without a shield. Looks for moments in
/// which an arm ends inside the picture and draws the worst ones. Start with: godot -- --hands folder --moves [--weapons id,id]
/// [--motions name,name] [--at share] [--fov degrees] [--width pixels] [--height pixels] [--map id,x,y,z,yaw] [--around] [--figure] [--no-pictures]
/// </summary>
public sealed partial class HandStage
{
    /// <summary>Narrow and wide fields of view on usual, wide and very wide screens.</summary>
    private static readonly (string Name, float Fov, float Aspect)[] m_Screens =
        [("62 16:9", 62, 16f / 9), ("85 16:9", 85, 16f / 9), ("85 21:9", 85, 21f / 9), ("85 32:9", 85, 32f / 9)];

    private const int Tricks = 3;

    private readonly List<object> m_Moves = [];

    private sealed record Motion(string Name, float Seconds, Action<ViewModel>? Start, Func<float, PlayerState, PlayerState> At, Vector2 Look = default);

    private static IEnumerable<Motion> MotionsOf(Weapon weapon)
    {
        yield return new("rest", 0.3f, null, (_, state) => state);
        yield return new("run", 0.9f, null, (_, state) => state with { Velocity = new(0, 0, -7) });
        yield return new("fall", 0.6f, null, (_, state) => state with { OnGround = false, Velocity = new(0, -9, 0) });
        yield return new("jump", 0.4f, null, (_, state) => state with { OnGround = false, Velocity = new(0, 6, 0) });
        yield return new("turn-left", 0.4f, null, (_, state) => state, new Vector2(0.12f, 0.05f));
        yield return new("turn-right", 0.4f, null, (_, state) => state, new Vector2(-0.12f, -0.05f));
        yield return new("shoot", 0.9f, view => view.Shoot(weapon), (_, state) => state);
        yield return new("shoot-other", 0.9f, view => view.Shoot(weapon), (_, state) => state);
        if (weapon.CanAim)
        {
            yield return new("aim", 0.4f, null, (share, state) => state with { AimShare = Mathf.Min(1, share * 2) });
        }

        for (int i = 0; i < Tricks && !weapon.IsGrenade; i++)
        {
            yield return new($"trick-{i}", 3, view => view.Play(), (_, state) => state);
        }

        if (weapon.ReloadSeconds > 0 && weapon.Slot <= 2)
        {
            int total = Mathf.CeilToInt(weapon.ReloadSeconds * TickRate);
            foreach (bool empty in new[] { true, false })
            {
                yield return new(empty ? "reload-empty" : "reload", weapon.ReloadSeconds, null, (share, state) =>
                {
                    state.Primary = state.Primary with { Magazine = (short)(empty ? 0 : Math.Max(1, weapon.Magazine / 2)) };
                    state.ReloadTicks = (ushort)Math.Max(1, total - Mathf.RoundToInt(total * share));
                    return state;
                });
            }
        }
    }

    private async void RunMoves()
    {
        Weapon? shield = content.Weapons.All.FirstOrDefault(weapon => weapon.Shield is not null);
        foreach (Weapon weapon in content.Weapons.All.Where(weapon => wanted.Count == 0 || wanted.Contains(weapon.Id)))
        {
            await Move(weapon, weapon.Shield is null ? null : weapon);
            if (weapon.Slot == 2 && shield is not null && ShieldHandling.FitsBeside(weapon))
            {
                await Move(weapon, shield);
            }
        }

        File.WriteAllText($"{folder}/moves.json", JsonSerializer.Serialize(m_Moves));
        GetTree().Quit();
    }

    private async System.Threading.Tasks.Task Move(Weapon weapon, Weapon? shield)
    {
        byte number = (byte)content.Weapons.All.ToList().FindIndex(other => other.Id == weapon.Id);
        CharacterLook look = content.Characters[character].LookOf(m_Person);
        string[] arguments = OS.GetCmdlineUserArgs();
        string[] only = Array.IndexOf(arguments, "--motions") is >= 0 and int at ? arguments[at + 1].Split(',') : [];
        foreach (Motion motion in MotionsOf(weapon).Where(motion => only.Length == 0 || only.Contains(motion.Name)))
        {
            // Everything starts from new, so that the picture later shows the same moment again.
            (ViewModel view, OwnShield? own) = Create(weapon, shield, look);
            int frames = Mathf.CeilToInt(motion.Seconds * TickRate), worst = -1;
            var most = new float[m_Screens.Length];
            float longest = 0;
            await Play(view, own, shield, weapon, number, motion, frames, frame =>
            {
                bool worse = false;
                longest = Mathf.Max(longest, view.Arms?.Longest ?? 0);
                for (int i = 0; i < m_Screens.Length; i++)
                {
                    OwnArms? arms = shield == weapon ? own?.Arms : view.Arms;
                    float shown = arms?.EndShown(m_Head, m_Screens[i].Fov, m_Screens[i].Aspect) ?? 0;
                    worse |= shown > most[i];
                    most[i] = Mathf.Max(most[i], shown);
                }

                worst = worse ? frame : worst;
            });
            view.QueueFree();
            own?.QueueFree();
            m_Moves.Add(new { weapon = weapon.Id, shield = shield is not null, motion = motion.Name, frame = worst, frames, shown = most, longest });
            if (pictures)
            {
                (view, own) = Create(weapon, shield, look);
                await Play(view, own, shield, weapon, number, motion, m_At >= 0 ? Mathf.RoundToInt(m_At * (weapon.Slot == 3 && motion.Name.StartsWith("shoot", StringComparison.Ordinal) ? BladeMoves.SecondsOf(weapon) * TickRate : frames)) : worst > 0 ? worst : frames / 3, _ => { });
                await Draw($"{folder}/{weapon.Id.Replace(':', '_')}{(shield is null ? "" : "-shield")}-{motion.Name}");
                view.QueueFree();
                own?.QueueFree();
                if (OS.GetCmdlineUserArgs().Contains("--figure"))
                {
                    await DrawFigure(weapon, number, motion.Name);
                }
            }
        }
    }

    /// <summary>A real map around the player instead of a gray room.</summary>
    /// <param name="place">Its name and a place on it: map,x,y,z,yaw. The place is that of the eyes.</param>
    private void OpenMap(string place)
    {
        string[] parts = place.Split(',');
        GameMap map = content.Maps[parts[0]];
        ModAssets.MapModel? model = null;
        m_Assets.MapWork(map, read => model = read).Run().Store();
        foreach (Node node in m_Views[0].GetChildren().Where(node => node is WorldEnvironment or DirectionalLight3D))
        {
            m_Views[0].RemoveChild(node);
            node.QueueFree();
        }

        var world = new WorldView();
        m_Views[0].AddChild(world);
        foreach (LoadStep _ in world.Build(map, m_Assets, model!, new GraphicsChoice(0), new LoadingJob(_ => [])))
        {
        }

        float[] numbers = [.. parts.Skip(1).Select(text => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture))];
        m_Head.Position = new Vector3(numbers[0], numbers[1], numbers[2]);
        m_Head.RotationDegrees = new Vector3(0, numbers[3], 0);
    }

    /// <summary>The same blow as the others see it, from the front left and from the right.</summary>
    private async System.Threading.Tasks.Task DrawFigure(Weapon weapon, byte number, string motion)
    {
        var figure = new PlayerFigure(m_Assets);
        m_Views[1].AddChild(figure);
        var cosmetics = new Cosmetics(character, []);
        void Show(float delta) => figure.Show(new PlayerSnapshot(m_Person, System.Numerics.Vector3.Zero, 0, 0, false, true, 0, false, number, false), content.Weapons, cosmetics, null, "", false, delta);
        for (int i = 0; i < 10; i++)
        {
            Show(1f / TickRate);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        if ((weapon.Slot == 3 || weapon.IsGrenade) && motion.StartsWith("shoot", StringComparison.Ordinal))
        {
            for (int i = 0; i < (motion == "shoot" ? 1 : 2); i++)
            {
                figure.ShowBlow(weapon);
            }

            figure.FixedBlow = Mathf.Max(0, m_At);
        }

        for (int i = 0; i < 3; i++)
        {
            Show(1f / TickRate);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        RenderingServer.RenderLoopEnabled = true;
        for (int i = 0; i < 3; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        for (int i = 1; i < 3; i++)
        {
            m_Views[i].GetTexture().GetImage().SaveJpg($"{folder}/{weapon.Id.Replace(':', '_')}-{motion}-figure{i}.jpg", 0.92f);
        }

        RenderingServer.RenderLoopEnabled = false;
        figure.QueueFree();
    }

    private (ViewModel View, OwnShield? Shield) Create(Weapon weapon, Weapon? shield, CharacterLook look)
    {
        var view = new ViewModel();
        m_Head.AddChild(view);
        view.Equip(m_Assets, weapon, null, m_Assets.CreateArms(look), look.Gloves ?? look.Arms, sharp: pictures);
        view.MagazineFell += (copy, _, _, _) => copy.QueueFree();
        if (shield is null)
        {
            return (view, null);
        }

        var own = new OwnShield();
        m_Head.AddChild(own);
        own.Show(m_Assets, shield, () => m_Assets.CreateArms(look));
        return (view, own);
    }

    private async System.Threading.Tasks.Task Play(ViewModel view, OwnShield? own, Weapon? shield, Weapon weapon, byte number, Motion motion, int frames, Action<int> seen)
    {
        const float delta = 1f / TickRate;
        var rest = new PlayerState { OnGround = true, ActiveSlot = 1, Primary = new WeaponSlot(number, (short)weapon.Magazine, 100) };
        float raised = 1;
        void Update(PlayerState state, Vector2 look)
        {
            if (own is not null)
            {
                // Like in the game it hangs at the side during a reload.
                float step = delta / (shield?.Shield?.RaiseSeconds ?? 1);
                state.ShieldRaised = raised = Mathf.Clamp(raised + (state.ReloadTicks > 0 ? -step : step), 0, 1);
                own.Update(state, new ShieldLook { Raised = raised }, 0, alone: shield == weapon, delta);
                (view.Beside, view.Shield) = (OwnShield.WeaponAside * raised, own.Model);
            }

            // No real frames pass here, so the bolt and other parts need their time by hand.
            view.Model?._Process(delta);
            view.Update(new ViewFrame(state, weapon, TickRate, 0, look, false), delta);
        }

        view.Model?.SetProcess(false);
        for (int i = 0; i < 40; i++)
        {
            Update(rest, Vector2.Zero);
        }

        if (motion.Name == "shoot-other")
        {
            view.Shoot(weapon);
            for (int i = 0; i < 90; i++)
            {
                Update(rest, Vector2.Zero);
            }
        }

        if (motion.Name.StartsWith("trick", StringComparison.Ordinal))
        {
            // Every press goes on to the next one.
            for (int i = 0; i < motion.Name[^1] - '0' + 2; i++)
            {
                view.Play();
            }
        }
        else
        {
            motion.Start?.Invoke(view);
            if (motion.Name.StartsWith("shoot", StringComparison.Ordinal))
            {
                own?.Strike(weapon);
            }
        }

        for (int i = 1; i <= frames; i++)
        {
            Update(motion.At(Mathf.Min(1, i / (motion.Seconds * TickRate)), rest), motion.Look);
            seen(i);
        }

        if (pictures)
        {
            // Pictures of the close-up and bones need a moment.
            for (int i = 0; i < 6; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
    }

    private async System.Threading.Tasks.Task Draw(string file)
    {
        RenderingServer.RenderLoopEnabled = true;
        for (int i = 0; i < 3; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        m_Views[0].GetTexture().GetImage().SaveJpg(file + ".jpg", 0.92f);
        if (m_Head.GetChildOrNull<ViewModel>(-1)?.Model is WeaponModel model && OS.GetCmdlineUserArgs().Contains("--around"))
        {
            // The hand from all sides.
            var camera = new Camera3D { Fov = 24, Near = 0.03f };
            m_Views[0].AddChild(camera);
            Vector3[] sides = [new(-1, 0.1f, 0), new(1, 0.1f, 0), new(-0.1f, 1, 0.2f), new(0, -1, 0.2f)];
            for (int i = 0; i < sides.Length; i++)
            {
                camera.Current = true;
                Vector3 middle = model.GlobalPosition;
                camera.LookAtFromPosition(middle + (model.GlobalBasis * sides[i].Normalized() * 0.75f), middle, model.GlobalBasis * (Mathf.Abs(sides[i].Y) > 0.5f ? Vector3.Forward : Vector3.Up));
                for (int k = 0; k < 2; k++)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                }

                m_Views[0].GetTexture().GetImage().SaveJpg($"{file}-side{i}.jpg", 0.92f);
            }

            m_Head.Current = true;
            camera.QueueFree();
        }

        if (m_Head.GetChildOrNull<ViewModel>(-1) is { Model: WeaponModel held, Moves: HandMoves moves } && OS.GetCmdlineUserArgs().Contains("--close"))
        {
            // Each hand from outside, from the inner side, from ahead and from behind, large enough to judge every finger.
            var camera = new Camera3D { Fov = 24, Near = 0.02f };
            m_Views[0].AddChild(camera);
            foreach ((string name, HandPose? pose, int side) in new[] { ("right", moves.Right, 1), ("left", moves.Left, -1) })
            {
                if (pose is null)
                {
                    continue;
                }

                Vector3 middle = held.ToGlobal(pose.Place.Origin + (pose.Place.Basis.Orthonormalized() * new Vector3(0.525f * side, -0.594f, -0.609f).Normalized() * 0.085f));
                Vector3[] ways = [new(side, 0.15f, -0.25f), new(-side, 0.2f, -0.1f), new(side * 0.35f, 0.15f, -1), new(-0.35f, 0.7f, 0.8f)];
                for (int i = 0; i < ways.Length; i++)
                {
                    camera.Current = true;
                    camera.LookAtFromPosition(middle + (held.GlobalBasis.Orthonormalized() * ways[i].Normalized() * 0.5f), middle, held.GlobalBasis * Vector3.Up);
                    for (int k = 0; k < 2; k++)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    }

                    m_Views[0].GetTexture().GetImage().SaveJpg($"{file}-{name}{i}.jpg", 0.92f);
                }
            }

            m_Head.Current = true;
            camera.QueueFree();
        }

        RenderingServer.RenderLoopEnabled = false;
    }
}
