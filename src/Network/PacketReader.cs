using System;
using System.IO;
using System.Text;

namespace BoplMorePlayers.Network
{
    // Lê o formato de PacketWriter. Nunca passa de count, mesmo que o buffer seja maior, e lança
    // InvalidDataException se o pacote acabar antes do esperado.
    internal sealed class PacketReader
    {
        private readonly byte[] buffer;
        private readonly int end;
        private int position;

        public PacketReader(byte[] buffer, int offset, int count)
        {
            if (offset < 0 || count < 0 || offset + count > buffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            this.buffer = buffer;
            position = offset;
            end = offset + count;
        }

        public int Remaining => end - position;

        public byte ReadByte()
        {
            Require(1);
            return buffer[position++];
        }

        public ushort ReadUInt16()
        {
            Require(2);
            ushort value = (ushort)((buffer[position] << 8) | buffer[position + 1]);
            position += 2;
            return value;
        }

        public uint ReadUInt32()
        {
            Require(4);
            uint value = 0;
            for (int i = 0; i < 4; i++)
            {
                value = (value << 8) | buffer[position++];
            }

            return value;
        }

        public ulong ReadUInt64()
        {
            Require(8);
            ulong value = 0;
            for (int i = 0; i < 8; i++)
            {
                value = (value << 8) | buffer[position++];
            }

            return value;
        }

        public string ReadString()
        {
            int byteCount = ReadUInt16();
            Require(byteCount);
            string value = Encoding.UTF8.GetString(buffer, position, byteCount);
            position += byteCount;
            return value;
        }

        private void Require(int count)
        {
            if (count > Remaining)
            {
                throw new InvalidDataException($"Pacote truncado: faltam {count - Remaining} bytes.");
            }
        }
    }
}
