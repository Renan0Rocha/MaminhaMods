using System;
using System.Text;

namespace BoplMorePlayers.Network
{
    // Escreve inteiros em big-endian, a mesma convenção dos pacotes vanilla (NetworkTools).
    internal sealed class PacketWriter
    {
        private byte[] buffer;
        private int length;

        public PacketWriter(int capacity = 64)
        {
            buffer = new byte[Math.Max(capacity, 1)];
        }

        public int Length => length;

        // Os bytes além de Length são sempre zero.
        public byte[] Buffer => buffer;

        // Recomeça o pacote no mesmo buffer, para quem manda dezenas por segundo.
        public void Clear()
        {
            Array.Clear(buffer, 0, length);
            length = 0;
        }

        public void WriteByte(byte value)
        {
            EnsureCapacity(length + 1);
            buffer[length++] = value;
        }

        public void WriteUInt16(ushort value)
        {
            EnsureCapacity(length + 2);
            buffer[length++] = (byte)(value >> 8);
            buffer[length++] = (byte)value;
        }

        public void WriteUInt32(uint value)
        {
            EnsureCapacity(length + 4);
            for (int shift = 24; shift >= 0; shift -= 8)
            {
                buffer[length++] = (byte)(value >> shift);
            }
        }

        public void WriteUInt64(ulong value)
        {
            EnsureCapacity(length + 8);
            for (int shift = 56; shift >= 0; shift -= 8)
            {
                buffer[length++] = (byte)(value >> shift);
            }
        }

        public void WriteBytes(byte[] bytes)
        {
            EnsureCapacity(length + bytes.Length);
            Array.Copy(bytes, 0, buffer, length, bytes.Length);
            length += bytes.Length;
        }

        // UTF-8 precedido do tamanho em bytes (ushort).
        public void WriteString(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
            if (bytes.Length > ushort.MaxValue)
            {
                throw new ArgumentException($"A string tem {bytes.Length} bytes e não cabe no pacote.", nameof(value));
            }

            WriteUInt16((ushort)bytes.Length);
            WriteBytes(bytes);
        }

        public void SetByteAt(int offset, byte value)
        {
            if (offset < 0 || offset >= length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            buffer[offset] = value;
        }

        public void SetUInt16At(int offset, ushort value)
        {
            if (offset < 0 || offset + 2 > length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            buffer[offset] = (byte)(value >> 8);
            buffer[offset + 1] = (byte)value;
        }

        public void EnsureCapacity(int capacity)
        {
            if (capacity > buffer.Length)
            {
                Array.Resize(ref buffer, Math.Max(capacity, buffer.Length * 2));
            }
        }
    }
}
