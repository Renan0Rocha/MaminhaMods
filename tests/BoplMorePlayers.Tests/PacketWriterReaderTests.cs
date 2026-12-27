using System.IO;
using System.Linq;
using BoplMorePlayers.Network;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class PacketWriterReaderTests
    {
        [Fact]
        public void RoundTripsEveryType()
        {
            var writer = new PacketWriter(capacity: 1);
            writer.WriteByte(0xAB);
            writer.WriteUInt16(0xBEEF);
            writer.WriteUInt32(0xDEADBEEF);
            writer.WriteUInt64(76561198012345678UL);
            writer.WriteString("Olá, Bopl ção");
            writer.WriteString("");

            var reader = new PacketReader(writer.Buffer, 0, writer.Length);

            Assert.Equal(0xAB, reader.ReadByte());
            Assert.Equal(0xBEEF, reader.ReadUInt16());
            Assert.Equal(0xDEADBEEFu, reader.ReadUInt32());
            Assert.Equal(76561198012345678UL, reader.ReadUInt64());
            Assert.Equal("Olá, Bopl ção", reader.ReadString());
            Assert.Equal("", reader.ReadString());
            Assert.Equal(0, reader.Remaining);
        }

        [Fact]
        public void WritesBigEndianLikeTheVanillaPackets()
        {
            var writer = new PacketWriter();
            writer.WriteUInt16(0x1234);
            writer.WriteUInt32(0x01020304);

            Assert.Equal(new byte[] { 0x12, 0x34, 0x01, 0x02, 0x03, 0x04 }, writer.Buffer.Take(writer.Length));
        }

        [Fact]
        public void ReaderStopsAtItsCountEvenWhenTheBufferIsLarger()
        {
            byte[] buffer = { 1, 2, 3, 4, 5, 6, 7, 8 };
            var reader = new PacketReader(buffer, 2, 3);

            Assert.Equal(0x0304, reader.ReadUInt16());
            Assert.Equal(5, reader.ReadByte());
            Assert.Throws<InvalidDataException>(() => reader.ReadByte());
        }

        [Fact]
        public void ReadingAStringLongerThanThePayloadThrows()
        {
            var writer = new PacketWriter();
            writer.WriteUInt16(10);
            writer.WriteByte((byte)'a');

            var reader = new PacketReader(writer.Buffer, 0, writer.Length);

            Assert.Throws<InvalidDataException>(() => reader.ReadString());
        }
    }
}
