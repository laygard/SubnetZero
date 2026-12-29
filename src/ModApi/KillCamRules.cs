using System.Text.Json.Serialization;

namespace SubnetZero.ModApi;

/// <summary>What a mode allows at most. The host can only take away from it, see <see cref="KillCamRules"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<KillCamUse>))]
public enum KillCamUse
{
    /// <summary>Never, not even the last kill of a match.</summary>
    Off,

    /// <summary>Only the last kill, as soon as the round is decided.</summary>
    RoundEnd,

    /// <summary>Also for everybody who has just died, while the others go on.</summary>
    Death,
}

/// <summary>
/// Who may see a death through the eyes of the killer, and when. The replay shows where people were a moment ago. That is harmless
/// where everybody comes back at once, but it would tell a team in the same room everything in a mode with rounds.
/// </summary>
public static class KillCamRules
{
    /// <summary>The choice of the host.</summary>
    public const int Off = 0;
    public const int AsMode = 1;
    public const int Always = 2;

    /// <summary>Whether somebody who has died may see it while the others still play.</summary>
    public static bool WhilePlaying(GameModeInfo mode, int choice) =>
        // Nobody may ever learn from the game who the killer was as long as that is a secret. The host cannot change that.
        choice != Off && !mode.Secret && (mode.KillCam is KillCamUse use ? use == KillCamUse.Death : mode.Respawn || choice == Always);

    /// <summary>Whether everybody may see the last kill once a round or match is decided.</summary>
    public static bool AtTheEnd(GameModeInfo mode, int choice) => choice != Off && mode.KillCam != KillCamUse.Off;
}
