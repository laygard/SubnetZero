using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace SubnetZero.Net;

/// <summary>Writes little-endian values into a fixed packet buffer.</summary>
public sealed class PacketWriter
{
    private readonly byte[] m_Buffer = new byte[Protocol.MaxPacketSize];
    private int m_Length;

    public int Length => m_Length;
    public ReadOnlySpan<byte> Data => m_Buffer.AsSpan(0, m_Length);

    public PacketWriter Begin(PacketType type)
    {
        m_Length = 0;
        return UShort(Protocol.Magic).Byte((byte)type);
    }

    /// <summary>Starts a message without packet header.</summary>
    public PacketWriter Clear()
    {
        m_Length = 0;
        return this;
    }

    public PacketWriter Byte(byte value)
    {
        Reserve(1)[0] = value;
        return this;
    }

    public PacketWriter Bool(bool value) => Byte(value ? (byte)1 : (byte)0);

    public PacketWriter UShort(ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(Reserve(2), value);
        return this;
    }

    public PacketWriter Short(short value)
    {
        BinaryPrimitives.WriteInt16LittleEndian(Reserve(2), value);
        return this;
    }

    public PacketWriter Int(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(Reserve(4), value);
        return this;
    }

    public PacketWriter UInt(uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(Reserve(4), value);
        return this;
    }

    public PacketWriter ULong(ulong value)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(Reserve(8), value);
        return this;
    }

    public PacketWriter Float(float value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(Reserve(4), value);
        return this;
    }

    public PacketWriter Double(double value)
    {
        BinaryPrimitives.WriteDoubleLittleEndian(Reserve(8), value);
        return this;
    }

    public PacketWriter Vector(Vector3 value) => Float(value.X).Float(value.Y).Float(value.Z);

    public PacketWriter Bytes(ReadOnlySpan<byte> value)
    {
        value.CopyTo(Reserve(value.Length));
        return this;
    }

    public PacketWriter Text(string value)
    {
        int size = Encoding.UTF8.GetByteCount(value);
        if (size > byte.MaxValue)
        {
            throw new ArgumentException("Text is too long for a packet.", nameof(value));
        }

        Byte((byte)size);
        Encoding.UTF8.GetBytes(value, Reserve(size));
        return this;
    }

    /// <summary>Overwrites a byte written earlier, for counts that are only known at the end.</summary>
    public void PatchByte(int position, byte value) => m_Buffer[position] = value;

    private Span<byte> Reserve(int size)
    {
        if (m_Length + size > m_Buffer.Length)
        {
            throw new InvalidOperationException("Packet is full.");
        }

        Span<byte> span = m_Buffer.AsSpan(m_Length, size);
        m_Length += size;
        return span;
    }
}
