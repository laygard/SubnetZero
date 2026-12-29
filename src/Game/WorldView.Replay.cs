using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The past in place of the present. It has figures of its own, so nothing gets mixed up when the replay ends.</summary>
public sealed partial class WorldView
{
    private readonly Dictionary<ushort, PlayerFigure> m_ReplayFigures = [];

    public bool IsReplaying { get; private set; }

    /// <param name="killer">The camera is inside of this one.</param>
    /// <param name="speed">Below 1 for slow motion.</param>
    public void ShowReplay(IReadOnlyList<PlayerSnapshot> players, GameClient client, ushort killer, float delta, float speed)
    {
        IsReplaying = true;
        SetPresentVisible(false);
        foreach (PlayerSnapshot player in players)
        {
            if (!m_ReplayFigures.TryGetValue(player.PlayerId, out PlayerFigure? figure))
            {
                if (!player.Alive)
                {
                    continue;
                }

                m_ReplayFigures[player.PlayerId] = figure = new PlayerFigure(m_Assets!);
                figure.Stepped += PlayStep;
                AddChild(figure);
            }

            figure.Pace = speed;
            if (!player.Alive)
            {
                if (figure.Lives)
                {
                    figure.Fall(FallStyle.Forward, 1.2f, keepsWeapon: true);
                }

                continue;
            }

            figure.Show(player, client.Weapons, client.GetCosmetics(player.PlayerId), client.GetDisguise(player.PlayerId), "", friend: false, delta * speed);
            figure.Visible &= player.PlayerId != killer;
        }
    }

    public void EndReplay()
    {
        if (!IsReplaying)
        {
            return;
        }

        IsReplaying = false;
        foreach (PlayerFigure figure in m_ReplayFigures.Values)
        {
            figure.QueueFree();
        }

        m_ReplayFigures.Clear();
        SetPresentVisible(true);
    }

    /// <summary>Position of the barrel of somebody in the replay.</summary>
    public Vector3? ReplayMuzzleOf(ushort playerId) => m_ReplayFigures.TryGetValue(playerId, out PlayerFigure? figure) && figure.Visible ? figure.NextMuzzle() : null;

    /// <summary>The living appear again by themselves as soon as they are shown.</summary>
    private void SetPresentVisible(bool visible)
    {
        m_Corpses.SetVisible(visible);
        foreach (PlayerFigure figure in m_Figures.Values.Append(m_Self).Append(m_OwnLegs).OfType<PlayerFigure>())
        {
            figure.Visible = visible && figure.Lives;
        }
    }
}
