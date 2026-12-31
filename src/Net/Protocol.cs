using System;
using System.Security.Cryptography;
using System.Text;

namespace SubnetZero.Net;

public enum PacketType : byte
{
    // Discovery. The layout up to the version fields must never change,
    // so that old and new versions can at least see each other.
    DiscoveryQuery = 1,
    DiscoveryReply = 2,

    Hello = 10,
    Challenge = 11,
    Connect = 12,
    Accepted = 13,
    Rejected = 14,

    Input = 20,
    Snapshot = 21,
    Roster = 22,
    Leave = 23,
    ServerClosing = 24,
    Reliable = 25,
    Entities = 26,
    Kicked = 27,
}

public enum RejectReason : byte
{
    None = 0,
    WrongVersion = 1,
    WrongPassword = 2,
    ServerFull = 3,
    InvalidName = 4,
}

public static class Protocol
{
    public const ushort Magic = 0x5A53;

    /// <summary>Increase whenever a packet layout or the simulation changes.</summary>
    public const ushort Version = 23;

    /// <summary>How long after joining a connection may be silent. Later the limit is much lower.</summary>
    internal const double StartSeconds = 40;

    /// <summary>For tests that draw without a graphics card: a connection may at least be silent for this long, because one picture can take many seconds.</summary>
    public static double PatienceForTests { get; set; }

    public const int DefaultGamePort = 47771;
    public const int DiscoveryPort = 47770;

    /// <summary>Stays below the usual Ethernet MTU, so packets are never fragmented.</summary>
    public const int MaxPacketSize = 1200;

    public const int NonceSize = 16;
    public const int ProofSize = 32;

    public static string GameVersion { get; } =
        typeof(Protocol).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>Proves knowledge of the password without sending it over the network.</summary>
    public static byte[] PasswordProof(string password, ReadOnlySpan<byte> nonce) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(password), nonce);

    public static ulong RandomId()
    {
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        return BitConverter.ToUInt64(bytes);
    }
}
