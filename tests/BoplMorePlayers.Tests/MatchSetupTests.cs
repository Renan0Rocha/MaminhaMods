using System.IO;
using BoplMorePlayers.Match;
using BoplMorePlayers.Network;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class MatchSetupTests
    {
        [Fact]
        public void RoundTripsEightPlayersSortedByPlayerId()
        {
            var setup = new MatchSetup
            {
                SeqNum = 3,
                Seed = 123456789,
                NrOfPlayers = 8,
                NrOfAbilities = 3,
                CurrentLevel = 17,
                FrameBufferSize = 6,
                IsDemoMask = 0xFF,
                HubPlayerId = 5
            };

            // Fora de ordem de propósito, como sai do host com FirstGuestPlayerId = 5.
            byte[] ids = { 1, 5, 6, 7, 8, 2, 3, 4 };
            foreach (byte id in ids)
            {
                setup.Players.Add(new PlayerSetup
                {
                    PlayerId = id,
                    SteamId = 76561198000000000UL + id,
                    Color = (byte)(id + 3),
                    Team = (byte)(id % 4),
                    Ability1 = (byte)(10 + id),
                    Ability2 = (byte)(20 + id),
                    Ability3 = (byte)(30 + id)
                });
            }

            MatchSetup read = MatchSetup.Read(Serialize(setup));

            Assert.Equal(setup.SeqNum, read.SeqNum);
            Assert.Equal(setup.Seed, read.Seed);
            Assert.Equal(setup.NrOfPlayers, read.NrOfPlayers);
            Assert.Equal(setup.NrOfAbilities, read.NrOfAbilities);
            Assert.Equal(setup.CurrentLevel, read.CurrentLevel);
            Assert.Equal(setup.FrameBufferSize, read.FrameBufferSize);
            Assert.Equal(setup.IsDemoMask, read.IsDemoMask);
            Assert.Equal(setup.HubPlayerId, read.HubPlayerId);

            Assert.Equal(8, read.Players.Count);
            for (int i = 0; i < 8; i++)
            {
                PlayerSetup player = read.Players[i];
                Assert.Equal(i + 1, player.PlayerId);
                Assert.Equal(76561198000000000UL + player.PlayerId, player.SteamId);
                Assert.Equal(player.PlayerId + 3, player.Color);
                Assert.Equal(player.PlayerId % 4, player.Team);
                Assert.Equal(10 + player.PlayerId, player.Ability1);
                Assert.Equal(20 + player.PlayerId, player.Ability2);
                Assert.Equal(30 + player.PlayerId, player.Ability3);
            }

            Assert.Same(read.Players[4], read.FindByPlayerId(5));
            Assert.Same(read.Players[4], read.FindBySteamId(76561198000000005UL));
            Assert.Null(read.FindByPlayerId(9));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(9)]
        public void RejectsPlayerIdOutOfRange(byte playerId)
        {
            var setup = new MatchSetup();
            setup.Players.Add(new PlayerSetup { PlayerId = playerId });

            Assert.Throws<InvalidDataException>(() => MatchSetup.Read(Serialize(setup)));
        }

        [Fact]
        public void RejectsRepeatedPlayerId()
        {
            var setup = new MatchSetup();
            setup.Players.Add(new PlayerSetup { PlayerId = 5, SteamId = 1 });
            setup.Players.Add(new PlayerSetup { PlayerId = 5, SteamId = 2 });

            Assert.Throws<InvalidDataException>(() => MatchSetup.Read(Serialize(setup)));
        }

        [Fact]
        public void RejectsAHubThatIsNotPlaying()
        {
            var setup = new MatchSetup { HubPlayerId = 3 };
            setup.Players.Add(new PlayerSetup { PlayerId = 1, SteamId = 1 });
            setup.Players.Add(new PlayerSetup { PlayerId = 2, SteamId = 2 });

            Assert.Throws<InvalidDataException>(() => MatchSetup.Read(Serialize(setup)));
        }

        [Fact]
        public void RejectsMoreThanEightPlayers()
        {
            var setup = new MatchSetup();
            for (byte id = 1; id <= 9; id++)
            {
                setup.Players.Add(new PlayerSetup { PlayerId = id });
            }

            Assert.Throws<InvalidDataException>(() => MatchSetup.Read(Serialize(setup)));
        }

        [Fact]
        public void EightPlayerStartRequestFitsAModPacket()
        {
            var setup = new MatchSetup();
            for (byte id = 1; id <= 8; id++)
            {
                setup.Players.Add(new PlayerSetup { PlayerId = id, SteamId = ulong.MaxValue });
            }

            PacketWriter packet = ModPacket.Create(ModMessageType.StartRequest);
            setup.Write(packet);
            int size = ModPacket.Seal(packet);

            Assert.True(ModPacket.TryReadHeader(packet.Buffer, size, out _, out ModMessageType type, out int payloadLength));
            Assert.Equal(ModMessageType.StartRequest, type);
            // 12 bytes de campos comuns + 1 de contagem + 8 × (playerId 1 + steamId 8 + cor 1 + time 1 + habilidades 3).
            Assert.Equal(12 + 1 + 8 * 14, payloadLength);
            Assert.Equal(8, MatchSetup.Read(new PacketReader(packet.Buffer, ModPacket.HeaderSize, payloadLength)).Players.Count);
        }

        private static PacketReader Serialize(MatchSetup setup)
        {
            var writer = new PacketWriter();
            setup.Write(writer);
            return new PacketReader(writer.Buffer, 0, writer.Length);
        }
    }
}
