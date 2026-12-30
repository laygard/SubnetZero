using System.Collections.Generic;

namespace SubnetZero.Game;

/// <summary>While a replay is shown, everybody who plays right now waits out of sight. So nothing has to be built again afterwards.</summary>
public sealed partial class WorldView
{
    private Dictionary<ushort, PlayerFigure>? m_Waiting;

    /// <param name="seconds">How far the replay goes back. Whoever has fallen since then stands again in it.</param>
    public void BeginReplay(float seconds)
    {
        if (m_Waiting is not null)
        {
            return;
        }

        m_Waiting = m_Figures;
        m_Figures = [];
        foreach (PlayerFigure figure in m_Waiting.Values)
        {
            figure.Visible = false;
            figure.ProcessMode = ProcessModeEnum.Disabled;
        }

        m_LastHits.Clear();
        m_Corpses.BeginReplay(seconds);
    }

    public void EndReplay()
    {
        if (m_Waiting is null)
        {
            return;
        }

        foreach (PlayerFigure figure in m_Figures.Values)
        {
            figure.QueueFree();
        }

        m_Figures = m_Waiting;
        m_Waiting = null;
        foreach (PlayerFigure figure in m_Figures.Values)
        {
            // Visible again as soon as it is shown the next time.
            figure.ProcessMode = ProcessModeEnum.Inherit;
        }

        m_LastHits.Clear();
        m_Corpses.EndReplay();
    }
}
