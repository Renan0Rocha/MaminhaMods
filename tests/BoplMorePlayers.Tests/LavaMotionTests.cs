using BoplFixedMath;
using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    // As contas das pedras que se mexem dos mapas 130 em diante.
    public class LavaMotionTests
    {
        [Fact]
        public void Orbit_ComesBackToTheStart_AndNeverJumps()
        {
            var orbit = new RockOrbit(new OrbitPlan(1200, 330, clockwise: true, ticks: 960));
            Vec2 last = Vec2.zero;
            for (int i = 0; i < 960; i++)
            {
                orbit.Step(false);
                Assert.InRange((float)Vec2.Distance(orbit.Offset, last), 0f, 0.1f);
                last = orbit.Offset;
            }

            Assert.Equal(Vec2.zero, orbit.Offset);
        }

        [Fact]
        public void Orbit_WaitsForTheRound()
        {
            var orbit = new RockOrbit(new OrbitPlan(1200, 90, clockwise: false, ticks: 960));
            orbit.Step(true);
            Assert.Equal(Vec2.zero, orbit.Offset);
        }

        // Pisar um pouco, sair e voltar soma.
        [Fact]
        public void Crumble_FallsAfterThreeSecondsInAll_AndComesBackSixLater()
        {
            var rock = new RockCrumble(1000);
            Repeat(179, () => rock.Step(true, false));
            Repeat(500, () => rock.Step(false, false));
            Assert.Equal(CrumbleStage.Solid, rock.Stage);
            Assert.Equal(179, rock.Worn);

            rock.Step(true, false);
            Assert.Equal(CrumbleStage.Falling, rock.Stage);
            Repeat(RockCrumble.FallingTicks, () => rock.Step(false, false));
            Assert.Equal((Fix)10L, rock.Depth);
            Repeat(360 - RockCrumble.FallingTicks - 1, () => rock.Step(false, false));
            Assert.Equal(CrumbleStage.Returning, rock.Stage);
            rock.Step(false, false);
            Assert.Equal(CrumbleStage.Solid, rock.Stage);
            Assert.Equal(0, rock.Worn);
            Assert.Equal(Fix.Zero, rock.Depth);
        }

        [Fact]
        public void Crumble_HoldsTheWinner()
        {
            var rock = new RockCrumble(1000);
            Repeat(1000, () => rock.Step(true, true));
            Assert.Equal(CrumbleStage.Solid, rock.Stage);
        }

        [Fact]
        public void Swell_GoesFromOneSizeToTheOther_AndWarnsOnlyBeforeShrinking()
        {
            var grows = new RockSwell(new SwellPlan(100, 550));
            Repeat(239, () =>
            {
                grows.Step(false);
                Assert.False(grows.WarnsShrink);
            });
            Repeat(181, () => grows.Step(false));
            Assert.Equal(LavaLayout.Hundredths(550), grows.HalfWidth);
            Repeat(180, () => grows.Step(false));
            Assert.True(grows.WarnsShrink);

            var shrinks = new RockSwell(new SwellPlan(700, 100));
            Repeat(179, () => shrinks.Step(false));
            Assert.False(shrinks.WarnsShrink);
            shrinks.Step(false);
            Assert.True(shrinks.WarnsShrink);
            Repeat(60, () => shrinks.Step(false));
            Assert.False(shrinks.WarnsShrink);
            Repeat(600, () => shrinks.Step(false));
            Assert.Equal(LavaLayout.Hundredths(700), shrinks.HalfWidth);
        }

        [Fact]
        public void Swell_NeverJumps()
        {
            var rock = new RockSwell(new SwellPlan(650, 150));
            Fix last = rock.HalfWidth;
            Repeat(1700, () =>
            {
                rock.Step(false);
                Assert.InRange((float)Fix.Abs(rock.HalfWidth - last), 0f, 0.06f);
                last = rock.HalfWidth;
            });
        }

        [Fact]
        public void Belt_TurnsEveryEightSeconds_AfterASecondOfWarning()
        {
            var belt = new RockBelt(startsRight: true);
            Repeat(419, () => belt.Step(false));
            Assert.False(belt.Warns);
            belt.Step(false);
            Assert.True(belt.Warns);
            Assert.True(belt.Speed > Fix.Zero);
            Repeat(60, () => belt.Step(false));
            Assert.False(belt.Warns);
            Assert.True(belt.Speed < Fix.Zero);
            Repeat(480, () => belt.Step(false));
            Assert.True(belt.GoesRight);
        }

        [Fact]
        public void Launch_NeedsASecondInARow()
        {
            var rock = new RockLaunch();
            Repeat(RockLaunch.CalmTicks, () => Assert.False(rock.Step(true, false)));
            Assert.True(rock.Armed);
            Repeat(59, () => Assert.False(rock.Step(true, false)));
            Assert.False(rock.Step(false, false));
            Assert.Equal(Fix.Zero, rock.Offset);
            Repeat(59, () => Assert.False(rock.Step(true, false)));
            Assert.True(rock.Step(true, false));
            Assert.Equal((Fix)9L, rock.Offset);
            Assert.False(rock.Armed);
            Repeat(RockLaunch.HighTicks + RockLaunch.ReturnTicks, () => rock.Step(true, false));
            Assert.Equal(Fix.Zero, rock.Offset);
            Repeat(RockLaunch.ArmTicks, () => Assert.False(rock.Step(true, false)));
            Assert.True(rock.Armed);
        }

        [Theory]
        [InlineData(0.6f, 60f)]
        [InlineData(1.5f, 40f)]
        [InlineData(2.6f, 90f)]
        public void Launch_SpeedReachesTheHeight(float gravity, float fastest)
        {
            Fix speed = RockLaunch.SpeedFor(RockLaunch.Height, (Fix)gravity, (Fix)fastest);
            Assert.Equal((float)RockLaunch.Height, (float)RockLaunch.Climb(speed, (Fix)gravity, (Fix)fastest), 0);
        }

        [Fact]
        public void Spin_MakesAFullTurn_AndThenTheOtherWay()
        {
            var spin = new RockSpin();
            Fix turned = Fix.Zero;
            Repeat(RockSpin.FirstWaitTicks, () => turned += spin.Step(false));
            Assert.True(spin.Warns);
            Assert.Equal(Fix.Zero, turned);
            Repeat(RockSpin.WarningTicks + RockSpin.TurnTicks, () =>
            {
                Fix step = spin.Step(false);
                Assert.InRange((float)step, 0f, 0.0125f);
                turned += step;
            });
            Assert.Equal((float)Fix.PiTimes2, (float)turned, 4);
            Assert.True(spin.Clockwise);
            Repeat(RockSpin.WarningTicks + RockSpin.TurnTicks, () => turned += spin.Step(false));
            Assert.Equal(0f, (float)turned, 4);
        }

        [Fact]
        public void Balance_TheHeavierPanGoesDown_AndTheOtherUp()
        {
            var pans = new PanBalance();
            Repeat(300, () => pans.Step(2, 1, false));
            Assert.Equal(-PanBalance.PerPerson, pans.Left);
            Assert.Equal(PanBalance.PerPerson, pans.Right);
            Repeat(300, () => pans.Step(1, 1, false));
            Assert.Equal(Fix.Zero, pans.Left);
            Assert.Equal(Fix.Zero, pans.Right);
        }

        [Fact]
        public void Balance_WithThreeMore_ItWarnsDivesAndComesBack()
        {
            var pans = new PanBalance();
            pans.Step(0, 3, false);
            Assert.True(pans.Shakes(false));
            Assert.False(pans.Shakes(true));
            Repeat(PanBalance.WarningTicks, () => pans.Step(0, 3, false));
            Assert.Equal(BalanceStage.Sinking, pans.Stage);
            Repeat(130, () => pans.Step(0, 0, false));
            Assert.Equal(-PanBalance.Deepest, pans.Right);
            Repeat(400, () => pans.Step(0, 0, false));
            Assert.Equal(BalanceStage.Even, pans.Stage);
            Assert.Equal(Fix.Zero, pans.Right);
        }

        [Fact]
        public void Balance_JumpingOffInTimeCancelsTheDive()
        {
            var pans = new PanBalance();
            Repeat(40, () => pans.Step(4, 0, false));
            pans.Step(3, 1, false);
            Assert.Equal(BalanceStage.Even, pans.Stage);
        }

        [Fact]
        public void DiveOnce_StaysUnder()
        {
            var plan = new DivePlan(firstWait: 600, sinking: 180, deepest: 1050);
            var dive = new RockDive(plan);
            Repeat(5000, () => dive.Step(false));
            Assert.Equal(DiveStage.Under, dive.Stage);
            Assert.Equal(plan.Deepest, dive.Depth);
        }

        private static void Repeat(int times, Action step)
        {
            for (int i = 0; i < times; i++)
            {
                step();
            }
        }
    }
}
