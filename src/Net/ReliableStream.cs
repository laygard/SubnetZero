using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace SubnetZero.Net;

/// <summary>
/// Ordered messages that always arrive, on top of unreliable packets. Unconfirmed messages are sent again
/// until the other side reports them. Meant for rare events, not for positions or large files.
/// </summary>
public sealed class ReliableStream
{
    public const int MaxMessageSize = 1000;

    private const double ResendMilliseconds = 80;
    private const int MaxPending = 4000;

    private readonly Queue<byte[]> m_Pending = new();
    private uint m_FirstPending = 1;
    private uint m_LastReceived;

    /// <summary>How many of the waiting messages are on their way. The rest has never been sent, or has to be sent again.</summary>
    private int m_OnTheWay;

    private long m_LastProgress;
    private bool m_MustConfirm;

    /// <summary>True if the other side has not confirmed anything for so long that it is hopeless.</summary>
    public bool Overflowed { get; private set; }

    public void Send(PacketWriter message)
    {
        if (m_Pending.Count >= MaxPending)
        {
            Overflowed = true;
            return;
        }

        if (m_Pending.Count == 0)
        {
            m_LastProgress = Stopwatch.GetTimestamp();
        }

        m_Pending.Enqueue(message.Data.ToArray());
    }

    /// <summary>
    /// Appends confirmation and waiting messages to a packet. Returns false if there is nothing to send now.
    /// Can be called several times in a row if there is more than fits into one packet.
    /// </summary>
    public bool Write(PacketWriter writer)
    {
        if (m_OnTheWay > 0 && Stopwatch.GetElapsedTime(m_LastProgress).TotalMilliseconds >= ResendMilliseconds)
        {
            // Something was lost. The other side only takes messages in order, so everything goes again.
            m_OnTheWay = 0;
            m_LastProgress = Stopwatch.GetTimestamp();
        }

        if (m_OnTheWay == m_Pending.Count && !m_MustConfirm)
        {
            return false;
        }

        writer.UInt(m_LastReceived).UInt(m_FirstPending + (uint)m_OnTheWay);
        int countPosition = writer.Length;
        writer.Byte(0);
        byte count = 0;
        foreach (byte[] message in m_Pending.Skip(m_OnTheWay))
        {
            if (count == byte.MaxValue || writer.Length + message.Length + 2 > Protocol.MaxPacketSize)
            {
                break;
            }

            writer.UShort((ushort)message.Length).Bytes(message);
            count++;
        }

        writer.PatchByte(countPosition, count);
        m_OnTheWay += count;
        m_MustConfirm = false;
        return true;
    }

    /// <summary>Reads what <see cref="Write"/> produced and returns the new messages in order.</summary>
    public List<byte[]> Read(ref PacketReader reader)
    {
        uint confirmed = reader.UInt();
        uint sequence = reader.UInt();
        int count = reader.Byte();
        var messages = new List<byte[]>();
        for (int i = 0; i < count; i++, sequence++)
        {
            byte[] message = reader.Bytes(reader.UShort());
            if (reader.Failed)
            {
                return messages;
            }

            m_MustConfirm = true;
            if (sequence == m_LastReceived + 1)
            {
                m_LastReceived = sequence;
                messages.Add(message);
            }
        }

        while (!reader.Failed && m_Pending.Count > 0 && m_FirstPending <= confirmed)
        {
            m_Pending.Dequeue();
            m_FirstPending++;
            m_OnTheWay = Math.Max(0, m_OnTheWay - 1);
            m_LastProgress = Stopwatch.GetTimestamp();
        }

        return messages;
    }
}
