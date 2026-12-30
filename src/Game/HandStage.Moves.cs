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
/// [--motions name,name] [--at share] [--fov degrees] [--width pixels] [--height pixels] [--no-pictures]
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
        yield return new("shoot", 0.7f, view => view.Shoot(weapon), (_, state) => state);
        yield return new("shoot-other", 0.7f, view => view.Shoot(weapon), (_, state) => state);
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
            if (weapon.Slot == 2 && shield is not null)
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
        CharacterInfo look = content.Characters[character];
        string[] arguments = OS.GetCmdlineUserArgs();
        string[] only = Array.IndexOf(arguments, "--motions") is >= 0 and int at ? arguments[at + 1].Split(',') : [];
        foreach (Motion motion in MotionsOf(weapon).Where(motion => only.Length == 0 || only.Contains(motion.Name)))
        {
            // Everything starts from new, so that the picture later shows the same moment again.
            (ViewModel view, OwnShield? own) = Create(weapon, shield, look);
            int frames = Mathf.CeilToInt(motion.Seconds * TickRate), worst = -1;
            var most = new float[m_Screens.Length];
            await Play(view, own, shield, weapon, number, motion, frames, frame =>
            {
                bool worse = false;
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
            m_Moves.Add(new { weapon = weapon.Id, shield = shield is not null, motion = motion.Name, frame = worst, frames, shown = most });
            if (pictures)
            {
                (view, own) = Create(weapon, shield, look);
                await Play(view, own, shield, weapon, number, motion, m_At >= 0 ? Mathf.RoundToInt(m_At * frames) : worst > 0 ? worst : frames / 3, _ => { });
                await Draw($"{folder}/{weapon.Id.Replace(':', '_')}{(shield is null ? "" : "-shield")}-{motion.Name}");
                view.QueueFree();
                own?.QueueFree();
            }
        }
    }

    private (ViewModel View, OwnShield? Shield) Create(Weapon weapon, Weapon? shield, CharacterInfo look)
    {
        var view = new ViewModel();
        m_Head.AddChild(view);
        view.Equip(m_Assets, weapon, null, m_Assets.CreateModel(look.Arms, OwnArms.Prepare), look.Arms, sharp: pictures);
        view.MagazineFell += (copy, _, _, _) => copy.QueueFree();
        if (shield is null)
        {
            return (view, null);
        }

        var own = new OwnShield();
        m_Head.AddChild(own);
        own.Show(m_Assets, shield, () => m_Assets.CreateModel(look.Arms, OwnArms.Prepare));
        return (view, own);
    }

    private async System.Threading.Tasks.Task Play(ViewModel view, OwnShield? own, Weapon? shield, Weapon weapon, byte number, Motion motion, int frames, Action<int> seen)
    {
        const float delta = 1f / TickRate;
        var rest = new PlayerState { OnGround = true, ActiveSlot = 1, Primary = new WeaponSlot(number, (short)weapon.Magazine, 100) };
        void Update(PlayerState state, Vector2 look)
        {
            if (own is not null)
            {
                own.Update(state, new ShieldLook { Raised = 1 }, 0, alone: shield == weapon, delta);
                (view.Beside, view.Shield) = (OwnShield.WeaponAside, own.Model);
            }

            view.Update(new ViewFrame(state, weapon, TickRate, 0, look, false), delta);
        }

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
            Update(motion.At(i / (float)frames, rest), motion.Look);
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
        RenderingServer.RenderLoopEnabled = false;
    }
}
