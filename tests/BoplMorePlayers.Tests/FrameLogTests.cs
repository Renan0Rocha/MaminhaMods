using System.IO;
using BoplMorePlayers.Central;
using BoplMorePlayers.Network;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class FrameLogTests
    {
        [Fact]
        public void WhatIsWrittenIsWhatIsRead()
        {
            FrameLog source = RandomLog(300);
            var copy = new FrameLog();
            while (copy.Count < source.Count)
            {
                PacketWriter packet = Write(source, copy.Count + 1, maxBytes: 500);
                Assert.InRange(packet.Length, 6, 500);
                copy.Read(Reader(packet));
            }

            AssertSame(source, copy, 300);
        }

        [Fact]
        public void FramesAlreadyKnownAreSkipped()
        {
            FrameLog source = RandomLog(40);
            var copy = new FrameLog();
            copy.Read(Reader(Write(source, 1, 200)));
            int received = copy.Count;

            // O reenvio começa antes do que já chegou: aproveita só o final.
            copy.Read(Reader(Write(source, received - 3, 10_000)));

            Assert.InRange(received, 5, 39);
            AssertSame(source, copy, 40);
        }

        [Fact]
        public void APacketThatWouldLeaveAHoleIsIgnored()
        {
            FrameLog source = RandomLog(20);
            var copy = new FrameLog();

            copy.Read(Reader(Write(source, 2, 10_000)));

            Assert.Equal(0, copy.Count);
        }

        [Fact]
        public void NothingNewIsAnEmptyPacket()
        {
            FrameLog source = RandomLog(5);
            PacketWriter packet = Write(source, 6, 10_000);

            Assert.Equal(5, packet.Length);
            RandomLog(5).Read(Reader(packet));
        }

        [Fact]
        public void FramesWithoutChangesTakeOneByte()
        {
            var log = new FrameLog();
            var frame = new PlayerCommand[Protocol.MaxPlayers];
            frame[2] = new PlayerCommand(10, PlayerCommand.D);
            for (int i = 0; i < 10; i++)
            {
                log.Append(frame);
            }

            // Início (4) + quantidade (1) + 10 quadros de 1 byte + a única mudança (3).
            Assert.Equal(4 + 1 + 10 + 3, Write(log, 1, 10_000).Length);
        }

        [Fact]
        public void ATruncatedPacketIsRejected()
        {
            PacketWriter packet = Write(RandomLog(10), 1, 10_000);

            Assert.Throws<InvalidDataException>(() => new FrameLog().Read(new PacketReader(packet.Buffer, 0, packet.Length - 1)));
            Assert.Throws<InvalidDataException>(() => new FrameLog().Read(new PacketReader(new byte[5], 0, 5)));
        }

        [Fact]
        public void GrowsPastTheInitialSize()
        {
            FrameLog source = RandomLog(9000);

            Assert.Equal(9000, source.Count);
            Assert.True(source.Get(9000, 8).SameAs(RandomLog(9000).Get(9000, 8)));
        }

        private static FrameLog RandomLog(int frames)
        {
            var random = new Random(3);
            var log = new FrameLog();
            var frame = new PlayerCommand[Protocol.MaxPlayers];
            for (int i = 0; i < frames; i++)
            {
                for (int player = 0; player < frame.Length; player++)
                {
                    if (random.Next(3) == 0)
                    {
                        frame[player] = new PlayerCommand((byte)random.Next(256), (ushort)random.Next(1024));
                    }
                }

                log.Append(frame);
            }

            return log;
        }

        private static PacketWriter Write(FrameLog log, int first, int maxBytes)
        {
            var packet = new PacketWriter();
            log.Write(packet, first, maxBytes);
            return packet;
        }

        private static PacketReader Reader(PacketWriter packet) => new(packet.Buffer, 0, packet.Length);

        private static void AssertSame(FrameLog expected, FrameLog actual, int frames)
        {
            Assert.Equal(frames, actual.Count);
            for (int frame = 1; frame <= frames; frame++)
            {
                for (int id = 1; id <= Protocol.MaxPlayers; id++)
                {
                    Assert.True(expected.Get(frame, id).SameAs(actual.Get(frame, id)), $"quadro {frame}, jogador {id}");
                }
            }
        }
    }
}
