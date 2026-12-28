using BoplFixedMath;
using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class RockDiveTests
    {
        private static readonly DivePlan Plan = new DivePlan(firstWait: 480, wait: 420, sinking: 150, under: 60, rising: 150, deepest: 1550);
        private static readonly int Dive = DivePlan.WarningTicks + Plan.SinkingTicks + Plan.UnderTicks + Plan.RisingTicks;

        [Fact]
        public void ItWarnsForASecond_ThenDivesAndComesBack()
        {
            var dive = new RockDive(Plan);
            Run(dive, Plan.FirstWaitTicks);
            Assert.Equal(DiveStage.Warning, dive.Stage);
            Run(dive, 59);
            Assert.Equal(Fix.Zero, dive.Depth);
            Run(dive, 1 + Plan.SinkingTicks);
            Assert.Equal(DiveStage.Under, dive.Stage);
            Assert.Equal(Plan.Deepest, dive.Depth);
            Run(dive, Plan.UnderTicks + Plan.RisingTicks);
            Assert.Equal(DiveStage.Up, dive.Stage);
            Assert.Equal(Fix.Zero, dive.Depth);
            Run(dive, Plan.WaitTicks);
            Assert.Equal(DiveStage.Warning, dive.Stage);
        }

        // Sem saltos: quem está em cima acompanha a pedra.
        [Fact]
        public void ItMovesALittleAtATime()
        {
            var dive = new RockDive(Plan);
            Fix last = dive.Depth;
            for (int i = 0; i < 2 * (Plan.FirstWaitTicks + Dive); i++)
            {
                dive.Step(false);
                Assert.InRange((float)Fix.Abs(dive.Depth - last), 0f, 0.2f);
                last = dive.Depth;
            }
        }

        [Fact]
        public void BeforeTheRound_ItWaitsFromTheStart()
        {
            var dive = new RockDive(Plan);
            Run(dive, 1000, noRound: true);
            Run(dive, Plan.FirstWaitTicks - 1);
            Assert.Equal(DiveStage.Up, dive.Stage);
        }

        [Fact]
        public void WhenTheRoundEnds_ItDoesNotTakeTheWinnerDown()
        {
            var dive = new RockDive(Plan);
            Run(dive, Plan.FirstWaitTicks + DivePlan.WarningTicks + 40);
            Fix depth = dive.Depth;
            Run(dive, 500, noRound: true);
            Assert.True(depth > Fix.Zero);
            Assert.Equal(depth, dive.Depth);
        }

        private static void Run(RockDive dive, int ticks, bool noRound = false)
        {
            for (int i = 0; i < ticks; i++)
            {
                dive.Step(noRound);
            }
        }
    }
}
