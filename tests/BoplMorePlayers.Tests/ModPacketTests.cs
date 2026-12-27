using System;
using System.Linq;
using System.Runtime.InteropServices;
using BoplMorePlayers.Network;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class ModPacketTests
    {
        // Tamanhos reconhecidos por SteamSocket.OnMessage e Host.ReadPacket na versão 2.5.1.
        private static readonly int[] VanillaSizes = { 1, 2, 3, 4, 6, 14, 15, 67, 83, 105 };

        [Fact]
        public void HeaderHasMagicProtocolTypeAndPayloadLength()
        {
            PacketWriter packet = ModPacket.Create(ModMessageType.Hello);
            packet.WriteUInt32(0xCAFEBABE);

            int size = ModPacket.Seal(packet);

            Assert.Equal(new byte[] { (byte)'B', (byte)'M', (byte)'P', (byte)'K' }, packet.Buffer.Take(4));
            Assert.Equal(Protocol.Version, packet.Buffer[4]);
            Assert.Equal((byte)ModMessageType.Hello, packet.Buffer[5]);
            Assert.Equal(new byte[] { 0, 4 }, packet.Buffer.Skip(6).Take(2));

            Assert.True(ModPacket.TryReadHeader(packet.Buffer, size, out byte protocol, out ModMessageType type, out int payloadLength));
            Assert.Equal(Protocol.Version, protocol);
            Assert.Equal(ModMessageType.Hello, type);
            Assert.Equal(4, payloadLength);
        }

        [Fact]
        public void SealedSizeNeverMatchesAVanillaSize()
        {
            for (int payloadLength = 0; payloadLength <= 200; payloadLength++)
            {
                PacketWriter packet = ModPacket.Create(ModMessageType.Hello);
                for (int i = 0; i < payloadLength; i++)
                {
                    packet.WriteByte(0xFF);
                }

                int size = ModPacket.Seal(packet);

                Assert.DoesNotContain(size, VanillaSizes);
                Assert.InRange(size, ModPacket.HeaderSize + payloadLength, ModPacket.HeaderSize + payloadLength + 2);
                Assert.All(packet.Buffer.Skip(ModPacket.HeaderSize + payloadLength).Take(size - ModPacket.HeaderSize - payloadLength),
                    padding => Assert.Equal(0, padding));
                Assert.True(ModPacket.TryReadHeader(packet.Buffer, size, out _, out _, out int readPayloadLength));
                Assert.Equal(payloadLength, readPayloadLength);
            }
        }

        [Fact]
        public void SealCanBeCalledAgainOnTheSamePacket()
        {
            PacketWriter packet = ModPacket.Create(ModMessageType.Hello);
            packet.WriteString("0.1.0");
            byte[] header = packet.Buffer.Take(ModPacket.HeaderSize).ToArray();

            int first = ModPacket.Seal(packet);
            byte[] sealedHeader = packet.Buffer.Take(ModPacket.HeaderSize).ToArray();
            int second = ModPacket.Seal(packet);

            Assert.Equal(first, second);
            Assert.Equal(sealedHeader, packet.Buffer.Take(ModPacket.HeaderSize));
            Assert.NotEqual(header, sealedHeader);
        }

        [Fact]
        public void TruncatedPacketIsRejected()
        {
            PacketWriter packet = ModPacket.Create(ModMessageType.Hello);
            packet.WriteBytes(new byte[20]);
            ModPacket.Seal(packet);

            Assert.False(ModPacket.TryReadHeader(packet.Buffer, ModPacket.HeaderSize + 10, out _, out _, out _));
        }

        [Fact]
        public void MagicIsRecognizedOnlyInModPackets()
        {
            PacketWriter modPacket = ModPacket.Create(ModMessageType.Hello);
            modPacket.WriteString("0.1.0");
            int modSize = ModPacket.Seal(modPacket);

            byte[] vanillaAck = { 1, 0, 0, 0, 0, 1 };
            byte[] vanillaInput = new byte[83];
            vanillaInput[0] = 2;
            byte[] tooShort = { (byte)'B', (byte)'M', (byte)'P', (byte)'K', 1, 1, 0 };

            Assert.True(HasMagic(modPacket.Buffer, modSize));
            Assert.False(HasMagic(vanillaAck, vanillaAck.Length));
            Assert.False(HasMagic(vanillaInput, vanillaInput.Length));
            Assert.False(HasMagic(tooShort, tooShort.Length));
        }

        // O jogo entrega as mensagens como ponteiro para memória nativa.
        private static bool HasMagic(byte[] bytes, int size)
        {
            IntPtr native = Marshal.AllocHGlobal(Math.Max(size, 1));
            try
            {
                Marshal.Copy(bytes, 0, native, size);
                return ModPacket.HasMagic(native, size);
            }
            finally
            {
                Marshal.FreeHGlobal(native);
            }
        }
    }
}
