using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace SubnetZero.Net;

/// <summary>
/// Reads packets from the network. Never throws on bad data: reading past the end returns
/// zeros and sets <see cref="Failed"/>, which callers check before using anything.
/// </summary>
public ref struct PacketReader
{
    private ReadOnlySpan<byte> m_Rest;

    public PacketReader(ReadOnlySpan<byte> data)
    {
        m_Rest = data;
        Failed = false;
    }

    public bool Failed { get; private set; }

    /// <summary>Nothing is left. Older servers end some packets earlier.</summary>
    public readonly bool AtEnd => m_Rest.Length == 0;

    public bool TryReadHeader(out PacketType type)
    {
        ushort magic = UShort();
        type = (PacketType)Byte();
        return !Failed && magic == Protocol.Magic;
    }

    public byte Byte() => Take(1)[0];

    public bool Bool() => Byte() != 0;

    public ushort UShort() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    public short Short() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));

    public int Int() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public uint UInt() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    public ulong ULong() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));

    public float Float() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));

    public double Double() => BinaryPrimitives.ReadDoubleLittleEndian(Take(8));

    public Vector3 Vector() => new(Float(), Float(), Float());

    public byte[] Bytes(int count) => Take(count).ToArray();

    public string Text()
    {
        int size = Byte();
        return size == 0 ? "" : Encoding.UTF8.GetString(Take(size));
    }

    private ReadOnlySpan<byte> Take(int size)
    {
        if (Failed || m_Rest.Length < size)
        {
            Failed = true;
            return new byte[Math.Max(size, 1)];
        }

        ReadOnlySpan<byte> result = m_Rest[..size];
        m_Rest = m_Rest[size..];
        return result;
    }
}
