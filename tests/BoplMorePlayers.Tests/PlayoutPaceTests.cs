using BoplMorePlayers.Central;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class PlayoutPaceTests
    {
        [Fact]
        public void KeepsThePaceWhenFramesArriveJustInTime()
        {
            var pace = new PlayoutPace();

            Assert.All(Enumerable.Range(0, 5000), _ => Assert.Equal(0, pace.Advance(available: 1, due: 1)));
        }

        [Fact]
        public void SpeedsUpAfterAHiccupUntilTheQueueIsShortAgain()
        {
            var pace = new PlayoutPace();
            int available = 8;
            int steps = 0;
            while (available > 4 && steps < 200)
            {
                available -= pace.Advance(available, due: 1);
                steps++;
            }

            // 8 quadros para ter certeza e depois um a mais por quadro da tela.
            Assert.InRange(steps, 8, 25);
        }

        [Fact]
        public void HurriesMoreWhenVeryFarBehind()
        {
            var pace = new PlayoutPace();
            int available = 600;
            int steps = 0;
            while (available > 10)
            {
                available -= pace.Advance(available, due: 1);
                steps++;
            }

            Assert.InRange(steps, 60, 200);
        }

        [Fact]
        public void TheLastSpareFrameTakesLongerEachTimeItIsMissed()
        {
            var pace = new PlayoutPace();
            var waits = new List<int>();
            for (int round = 0; round < 3; round++)
            {
                int steps = 1;
                while (pace.Advance(available: 2, due: 1) == 0)
                {
                    steps++;
                }

                waits.Add(steps);
                pace.Advance(available: 0, due: 1);
            }

            Assert.InRange(waits[0], 200, 300);
            Assert.True(waits[1] > waits[0] * 1.5, string.Join(", ", waits));
            Assert.True(waits[2] > waits[1] * 1.5, string.Join(", ", waits));
        }

        [Fact]
        public void WhatWasLearnedInARoundIsUsedInTheNext()
        {
            var pace = new PlayoutPace();
            pace.BeginRound();
            Assert.Equal(2, pace.StartingWait);

            // Uma internet que varia muito: de vez em quando não sobra nada, mas em geral sobram 4.
            for (int step = 0; step < 600; step++)
            {
                pace.Advance(step % 5 == 0 ? 1 : 5, due: 1);
            }

            pace.BeginRound();
            Assert.InRange(pace.StartingWait, 4, 6);
        }
    }
}
