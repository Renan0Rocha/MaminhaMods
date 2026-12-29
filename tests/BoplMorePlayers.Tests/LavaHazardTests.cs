using BoplFixedMath;
using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class LavaHazardTests
    {
        [Fact]
        public void Clock_GoesThroughEachStageInItsTime()
        {
            var clock = new HazardClock(first: 480, warning: 60, rising: 240, standing: 240, falling: 240, wait: 480);
            Assert.Equal(480, TicksIn(clock, GeyserStage.Quiet));
            for (int round = 0; round < 2; round++)
            {
                Assert.Equal(60, TicksIn(clock, GeyserStage.Warning));
                Assert.Equal(240, TicksIn(clock, GeyserStage.Rising));
                Assert.Equal(Fix.One, clock.Level);
                Assert.Equal(240, TicksIn(clock, GeyserStage.Standing));
                Assert.Equal(240, TicksIn(clock, GeyserStage.Falling));
                Assert.Equal(Fix.Zero, clock.Level);
                Assert.Equal(480, TicksIn(clock, GeyserStage.Quiet));
            }
        }

        [Fact]
        public void Clock_DoesNotRiseOverTheWinner()
        {
            var clock = new HazardClock(10, 10, 100, 10, 10, 10);
            for (int i = 0; i < 50; i++)
            {
                clock.Step(false);
            }

            Fix level = clock.Level;
            Assert.InRange((float)level, 0.05f, 0.95f);
            for (int i = 0; i < 500; i++)
            {
                clock.Step(true);
            }

            Assert.Equal(level, clock.Level);
        }

        [Fact]
        public void Rain_SixBallsHalfASecondApart_EveryNineSeconds()
        {
            var clock = RainClock.Embers();
            var ticks = new List<int>();
            for (int tick = 1; tick <= 1300; tick++)
            {
                if (clock.Step(false, (from, to) => to - 1, out int x))
                {
                    Assert.Equal(GeyserClock.Reach, x);
                    ticks.Add(tick);
                }
            }

            Assert.Equal(new[] { 0, 540 }.SelectMany(start => Enumerable.Range(0, 6).Select(i => 360 + start + i * 30)), ticks);
        }

        // Só há 3 bolas: uma tem de acabar antes de a quarta sair.
        [Fact]
        public void Rain_ThreeBallsAreEnough()
        {
            Assert.All(new[] { RainClock.Embers(), RainClock.Meteors() }, clock => Assert.True(3 * clock.ApartTicks > clock.FallTicks + 5));
        }

        // Um par por segundo, das pontas para o meio, e a volta nos vãos.
        [Fact]
        public void Curtain_ComesInPairs()
        {
            GeyserClock[] clocks = GeyserRoute.Curtain().Select(route => new GeyserClock(route)).ToArray();
            var jets = new List<(int Tick, int X)>();
            for (int tick = 1; tick <= 1800; tick++)
            {
                foreach (GeyserClock clock in clocks)
                {
                    GeyserStage before = clock.Stage;
                    clock.Step((_, _) => throw new InvalidOperationException("Não há sorteio na cortina."));
                    if (clock.Stage == GeyserStage.Warning && before != GeyserStage.Warning)
                    {
                        jets.Add((tick, clock.X));
                    }
                }
            }

            int[][] waves = jets.GroupBy(jet => jet.Tick).Select(wave => wave.Select(jet => jet.X).OrderBy(x => x).ToArray()).Take(8).ToArray();
            Assert.Equal(new[] { new[] { -42, 42 }, new[] { -30, 30 }, new[] { -18, 18 }, new[] { -6, 6 }, new[] { 0 }, new[] { -12, 12 }, new[] { -24, 24 }, new[] { -36, 36 } }, waves);
            int[] starts = jets.Select(jet => jet.Tick).Distinct().Take(9).ToArray();
            Assert.Equal(360, starts[0]);
            Assert.Equal(new[] { 60, 60, 60 }, starts.Skip(1).Take(3).Select((tick, i) => tick - starts[i]));
            Assert.Equal(new[] { 60, 60, 60 }, starts.Skip(5).Take(3).Select((tick, i) => tick - starts[i + 4]));
            Assert.Equal(starts[4] - starts[3], starts[8] - starts[7]);
        }

        private static int TicksIn(HazardClock clock, GeyserStage stage)
        {
            int ticks = 0;
            while (clock.Stage == stage)
            {
                clock.Step(false);
                ticks++;
            }

            return ticks;
        }
    }
}
