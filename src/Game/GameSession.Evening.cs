using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Shows the awards of the evening when the host wants it.</summary>
public sealed partial class GameSession
{
    private const string AwardSound = "base:assets/sounds/menu.ogg";

    private EveningMessage? m_EveningTable;

    /// <summary>For the host alone, or for everybody by a message of the server.</summary>
    public void ShowEvening(EveningSummary summary, float seconds) => m_Hud.Evening.Open(summary, seconds);

    /// <returns>False if nothing was open.</returns>
    public bool CloseEvening()
    {
        bool open = m_Hud.Evening.Visible;
        if (open)
        {
            m_Hud.Evening.Close();
        }

        return open;
    }

    private void OnEvening(EveningAwardsMessage message)
    {
        if (m_EveningTable is EveningMessage table)
        {
            ShowEvening(new EveningSummary(table.Matches, table.Minutes, table.Rows, message.Awards), message.Seconds);
        }

        m_EveningTable = null;
    }

    private void PlayAward(bool last)
    {
        if (last && m_Assets!.AnyOf(FanfareSounds.FilesOf(m_Settings.FanfareSound)) is AudioStream fanfare)
        {
            Play(m_Fanfare, fanfare);
        }
        else if (m_Assets!.Sound(AwardSound) is AudioStream sound)
        {
            Play(m_Feedback, sound);
        }
    }
}
