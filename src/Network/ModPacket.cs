using System;
using System.Runtime.InteropServices;

namespace BoplMorePlayers.Network
{
    internal enum ModMessageType : byte
    {
        Hello = 1,
        StartRequest = 2,
        StateChecksum = 3,
        Commands = 4,
        CentralFrames = 5,
        RoundReport = 6
    }

    // Formato dos pacotes do mod:
    //
    //   offset  bytes  campo
    //   0       4      magic "BMPK"
    //   4       1      versão do protocolo (Protocol.Version)
    //   5       1      tipo (ModMessageType)
    //   6       2      tamanho do payload (big-endian)
    //   8       N      payload
    //   8+N     0..2   zeros, só quando o total coincidiria com um tamanho vanilla
    //
    // O jogo reconhece os próprios pacotes só pelo tamanho (ANALISE.md, 3.3). O mod reconhece os dele pelo
    // magic, antes do despacho vanilla, então um pacote novo numa atualização do jogo não colide com eles.
    internal static class ModPacket
    {
        public const int HeaderSize = 8;

        private const int ProtocolOffset = 4;
        private const int TypeOffset = 5;
        private const int PayloadLengthOffset = 6;

        private static readonly byte[] Magic = { (byte)'B', (byte)'M', (byte)'P', (byte)'K' };

        // Tamanhos tratados por SteamSocket.OnMessage e Host.ReadPacket (NetworkTools). Fora deles, um cliente
        // vanilla que receba um pacote do mod por engano (por exemplo, um membro fantasma) apenas o ignora.
        private static readonly int[] VanillaSizes = { 1, 2, 3, 4, 6, 14, 15, 67, 83, 105 };

        public static PacketWriter Create(ModMessageType type)
        {
            PacketWriter packet = new PacketWriter();
            Begin(packet, type);
            return packet;
        }

        // O mesmo que Create, reaproveitando um pacote já enviado.
        public static void Begin(PacketWriter packet, ModMessageType type)
        {
            packet.Clear();
            packet.WriteBytes(Magic);
            packet.WriteByte(Protocol.Version);
            packet.WriteByte((byte)type);
            packet.WriteUInt16(0); // tamanho do payload, gravado em Seal
        }

        // Grava o tamanho do payload e devolve quantos bytes de packet.Buffer enviar, já com o preenchimento.
        // Pode ser chamado mais de uma vez sobre o mesmo pacote, por exemplo num broadcast.
        public static int Seal(PacketWriter packet)
        {
            if (packet.Length < HeaderSize)
            {
                throw new ArgumentException("O pacote não foi criado por ModPacket.Create.", nameof(packet));
            }

            int payloadLength = packet.Length - HeaderSize;
            if (payloadLength > ushort.MaxValue)
            {
                throw new InvalidOperationException($"Payload de {payloadLength} bytes é grande demais.");
            }

            packet.SetUInt16At(PayloadLengthOffset, (ushort)payloadLength);

            int totalLength = packet.Length;
            while (Array.IndexOf(VanillaSizes, totalLength) >= 0)
            {
                totalLength++;
            }

            packet.EnsureCapacity(totalLength);
            return totalLength;
        }

        public static ModMessageType TypeOf(PacketWriter packet) => (ModMessageType)packet.Buffer[TypeOffset];

        // Confere o magic direto na memória nativa, sem copiar os pacotes vanilla.
        public static bool HasMagic(IntPtr data, int size)
        {
            if (size < HeaderSize)
            {
                return false;
            }

            for (int i = 0; i < Magic.Length; i++)
            {
                if (Marshal.ReadByte(data, i) != Magic[i])
                {
                    return false;
                }
            }

            return true;
        }

        public static bool TryReadHeader(byte[] packet, int size, out byte protocol, out ModMessageType type, out int payloadLength)
        {
            protocol = 0;
            type = 0;
            payloadLength = 0;

            if (size < HeaderSize || size > packet.Length)
            {
                return false;
            }

            for (int i = 0; i < Magic.Length; i++)
            {
                if (packet[i] != Magic[i])
                {
                    return false;
                }
            }

            protocol = packet[ProtocolOffset];
            type = (ModMessageType)packet[TypeOffset];
            payloadLength = (packet[PayloadLengthOffset] << 8) | packet[PayloadLengthOffset + 1];
            return HeaderSize + payloadLength <= size;
        }
    }
}
