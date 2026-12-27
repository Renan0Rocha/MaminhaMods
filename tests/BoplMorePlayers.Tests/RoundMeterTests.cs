using BoplMorePlayers.Diagnostics;
using BoplMorePlayers.Network;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class RoundMeterTests
    {
        private const double Frame = 1.0 / 60.0;

        [Fact]
        public void ASmoothRoundHasNoStalls()
        {
            RoundMeter meter = Play("..........");

            Assert.Equal(10, meter.Frames);
            Assert.Equal(10 * Frame, meter.Seconds, 6);
            Assert.Equal(0, meter.Stalls);
            Assert.Equal(0, meter.StalledSeconds);
        }

        [Fact]
        public void FramesInARowAreOneStall()
        {
            // Três paradas: de um quadro, de cinco e de dois.
            RoundMeter meter = Play("..x..xxxxx..xx.");

            Assert.Equal(3, meter.Stalls);
            Assert.Equal(8 * Frame, meter.StalledSeconds, 6);
            Assert.Equal(5 * Frame, meter.WorstStall, 6);
        }

        [Fact]
        public void OnlyTheLongStallsCountAsNoticeable()
        {
            // Dois quadros (33 ms) não contam; quatro (67 ms) contam uma vez só.
            RoundMeter meter = Play(".xx..xxxx.");

            Assert.Equal(2, meter.Stalls);
            Assert.Equal(1, meter.LongStalls);
        }

        [Fact]
        public void TheDelayIsTheAverageOfTheRound()
        {
            var meter = new RoundMeter();
            meter.Add(Frame, false, 4);
            meter.Add(Frame, false, 8);

            Assert.Equal(6 * Frame, meter.DelaySeconds, 6);
        }

        [Fact]
        public void TravelsToTheOtherPlayers()
        {
            RoundMeter sent = Play("..x..xxxxx..xx.");
            sent.RoundTrip = 0.123;
            var writer = new PacketWriter();
            sent.Write(writer);

            RoundMeter received = RoundMeter.Read(new PacketReader(writer.Buffer, 0, writer.Length));

            Assert.Equal(sent.ToString(), received.ToString());
        }

        [Fact]
        public void AnEmptyRoundCanBeWritten()
        {
            Assert.Contains("parou 0 vezes", new RoundMeter().ToString());
        }

        // Cada letra é um quadro da tela: "x" = parada.
        private static RoundMeter Play(string frames)
        {
            var meter = new RoundMeter();
            foreach (char frame in frames)
            {
                meter.Add(Frame, frame == 'x', 5);
            }

            return meter;
        }
    }
}
