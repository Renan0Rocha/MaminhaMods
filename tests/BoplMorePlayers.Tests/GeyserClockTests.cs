using BoplFixedMath;
using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class GeyserClockTests
    {
        [Fact]
        public void TheJetComesExactlyOneSecondAfterTheWarning()
        {
            var clock = new GeyserClock();
            StepUntil(clock, GeyserStage.Warning);

            int ticks = 0;
            while (!clock.Burns)
            {
                Assert.Equal(GeyserStage.Warning, clock.Stage);
                Assert.Equal(Fix.Zero, clock.Height);
                clock.Step(Lowest);
                ticks++;
            }

            // A simulação dá 60 passos por segundo.
            Assert.Equal(60, ticks);
        }

        [Fact]
        public void TheFirstWarningComesFiveSecondsAfterTheRoundStarts()
        {
            Assert.Equal(5 * 60, StepUntil(new GeyserClock(), GeyserStage.Warning));
        }

        [Theory]
        [InlineData(false, 4 * 60)]
        [InlineData(true, 8 * 60)]
        public void TheNextOneComesFourToEightSecondsAfterTheLast(bool longest, int expected)
        {
            var clock = new GeyserClock();
            StepUntil(clock, GeyserStage.Falling);
            Func<int, int, int> draw = longest ? Highest : Lowest;
            StepUntil(clock, GeyserStage.Quiet, draw);

            Assert.Equal(expected, StepUntil(clock, GeyserStage.Warning, draw));
        }

        [Fact]
        public void TheJetRisesStandsAndFalls()
        {
            var clock = new GeyserClock();
            StepUntil(clock, GeyserStage.Rising);
            var heights = new List<(GeyserStage Stage, float Height, float Width)>();
            while (clock.Burns)
            {
                heights.Add((clock.Stage, (float)clock.Height, (float)clock.Width));
                clock.Step(Lowest);
            }

            Assert.Equal(GeyserClock.RisingTicks + GeyserClock.StandingTicks + GeyserClock.FallingTicks, heights.Count);
            float[] rising = heights.Where(step => step.Stage == GeyserStage.Rising).Select(step => step.Height).ToArray();
            float[] falling = heights.Where(step => step.Stage == GeyserStage.Falling).Select(step => step.Height).ToArray();
            Assert.Equal(rising.OrderBy(height => height), rising);
            Assert.Equal(falling.OrderByDescending(height => height), falling);
            Assert.InRange(rising[0], 0.05f, 0.25f);
            Assert.Equal(1f, rising[^1], 3);
            Assert.All(heights.Where(step => step.Stage == GeyserStage.Standing), step => Assert.Equal(1f, step.Height, 3));
            Assert.InRange(falling[0], 0.95f, 1f);
            Assert.Equal(0f, falling[^1], 3);

            // Afina só enquanto cai.
            Assert.All(heights, step => Assert.InRange(step.Width, step.Stage == GeyserStage.Falling ? 0.66f : 1f, 1f));
            Assert.Equal(0f, (float)clock.Height);
        }

        [Fact]
        public void TheFirstPlaceIsAnywhereInReach()
        {
            int[] places = Enumerable.Range(-GeyserClock.Reach, GeyserClock.Reach * 2 + 1).ToArray();

            Assert.Equal(places, places.Select(place => Erupt(new GeyserClock(), place + GeyserClock.Reach).X));
        }

        // Cada lugar permitido sai com um sorteio, e só com um: a chance é igual para todos.
        [Fact]
        public void TheNextPlaceIsAnywhereAwayFromTheLast()
        {
            for (int last = -GeyserClock.Reach; last <= GeyserClock.Reach; last++)
            {
                int[] allowed = Enumerable.Range(-GeyserClock.Reach, GeyserClock.Reach * 2 + 1)
                    .Where(place => Math.Abs(place - last) >= GeyserClock.Apart).ToArray();
                var found = new List<int>();
                for (int pick = 0; pick < allowed.Length; pick++)
                {
                    GeyserClock clock = Erupt(new GeyserClock(), last + GeyserClock.Reach);
                    Assert.Equal(last, clock.X);
                    StepUntil(clock, GeyserStage.Quiet);
                    found.Add(Erupt(clock, pick).X);
                }

                Assert.Equal(allowed, found);
            }
        }

        [Fact]
        public void Rest_CancelsTheWarning()
        {
            var clock = new GeyserClock();
            StepUntil(clock, GeyserStage.Warning);
            clock.Step(Lowest);

            clock.Rest();

            Assert.Equal(GeyserStage.Quiet, clock.Stage);
            Assert.Equal(GeyserClock.FirstWaitTicks, StepUntil(clock, GeyserStage.Warning));
        }

        // Vai até o próximo aviso, com o lugar de número pick entre os permitidos.
        private static GeyserClock Erupt(GeyserClock clock, int pick)
        {
            StepUntil(clock, GeyserStage.Warning, (from, to) =>
            {
                Assert.InRange(from + pick, from, to - 1);
                return from + pick;
            });
            return clock;
        }

        // Quantos passos levou.
        private static int StepUntil(GeyserClock clock, GeyserStage stage, Func<int, int, int> draw = null)
        {
            int ticks = 0;
            while (clock.Stage != stage)
            {
                clock.Step(draw ?? Lowest);
                ticks++;
            }

            return ticks;
        }

        private static int Lowest(int from, int to) => from;

        private static int Highest(int from, int to) => to - 1;
    }
}
