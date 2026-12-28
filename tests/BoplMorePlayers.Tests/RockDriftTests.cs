using BoplFixedMath;
using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class RockDriftTests
    {
        private static readonly DriftPlan Plan = new DriftPlan(2000, -500, 300);

        [Fact]
        public void ItGoesAllTheWay_AndComesBack()
        {
            var drift = new RockDrift(Plan);
            Assert.Equal(Vec2.zero, drift.Offset);
            Run(drift, 300);
            Assert.Equal(Plan.Way, drift.Offset);
            Run(drift, 300);
            Assert.Equal(Vec2.zero, drift.Offset);
        }

        // Sem saltos, nem quando recomeça: quem está em cima acompanha a pedra.
        [Fact]
        public void ItMovesALittleAtATime()
        {
            var drift = new RockDrift(Plan);
            Vec2 last = drift.Offset;
            for (int i = 0; i < 1300; i++)
            {
                drift.Step(false);
                Assert.InRange((float)Vec2.Distance(drift.Offset, last), 0f, 0.12f);
                last = drift.Offset;
            }
        }

        [Fact]
        public void WithoutARound_ItStaysWhereItIs()
        {
            var drift = new RockDrift(Plan);
            for (int i = 0; i < 100; i++)
            {
                drift.Step(true);
            }

            Assert.Equal(Vec2.zero, drift.Offset);
        }

        private static void Run(RockDrift drift, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                drift.Step(false);
            }
        }
    }
}
