using BoplMorePlayers.Central;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class GapMeterTests
    {
        private const double Frame = 1.0 / 60.0;

        [Fact]
        public void OnlyCountsWhatPeopleNotice()
        {
            // Faltas de um, dois, três e cinco quadros: as duas primeiras são a variação normal da internet.
            GapMeter gaps = Play(".x..xx..xxx..xxxxx.");

            Assert.Equal(2, gaps.Count);
            Assert.Equal(5 * Frame, gaps.Worst, 6);
            Assert.Equal(8 * Frame, gaps.Total, 6);
        }

        [Fact]
        public void CountsAGapThatHasNotEnded()
        {
            GapMeter gaps = Play("...xxxx");

            Assert.Equal(1, gaps.Count);
            Assert.Equal(4 * Frame, gaps.Total, 6);
        }

        // Cada letra é um quadro: "x" = nada chegou.
        private static GapMeter Play(string frames)
        {
            var gaps = new GapMeter();
            foreach (char frame in frames)
            {
                gaps.Add(Frame, frame == 'x');
            }

            return gaps;
        }
    }
}
