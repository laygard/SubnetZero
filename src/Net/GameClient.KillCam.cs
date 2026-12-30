using System;
using System.Collections.Generic;
using System.Linq;

namespace SubnetZero.Net;

/// <summary>How much of the own death a player wants to see.</summary>
public enum KillCamWish : byte
{
    /// <summary>Nothing, also not the last kill of a match.</summary>
    Off,

    /// <summary>As much as fits into the time until the next life, so nobody waits for it.</summary>
    Short,

    /// <summary>All of it. The next life begins afterwards, or as soon as the player skips the rest.</summary>
    Full,
}

public sealed partial class GameClient
{
    private const int MaxClipParts = 1000;

    private readonly SortedDictionary<ushort, byte[]> m_ClipParts = [];
    private ushort m_ClipNumber;

    /// <summary>A replay that has arrived. Whoever draws it takes it away.</summary>
    public KillClip? NextKillClip { get; set; }

    public void SendKillCamWish(KillCamWish wish) =>
        m_Reliable.Send(m_MessageWriter.Clear().Byte((byte)ClientMessageType.KillCam).Byte((byte)wish));

    /// <summary>The player has seen enough and does not want to wait any longer.</summary>
    public void SkipKillCam() => m_Reliable.Send(m_MessageWriter.Clear().Byte((byte)ClientMessageType.KillCamSkipped));

    private void Collect(KillClipPart part)
    {
        if (part.Clip != m_ClipNumber)
        {
            m_ClipParts.Clear();
            m_ClipNumber = part.Clip;
        }

        if (part.Parts is 0 or > MaxClipParts || part.Part >= part.Parts)
        {
            return;
        }

        m_ClipParts[part.Part] = part.Data;
        if (m_ClipParts.Count == part.Parts)
        {
            NextKillClip = KillClip.Read(m_ClipParts.Values.SelectMany(data => data).ToArray());
            m_ClipParts.Clear();
        }
    }
}
