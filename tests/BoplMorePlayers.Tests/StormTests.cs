using BoplMorePlayers.Maps;
using BoplFixedMath;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class StormTests
    {
        [Theory]
        [InlineData("Rumble", 2000)]
        [InlineData("Charge", 2000)]
        [InlineData("Snap", 1320)]
        [InlineData("Crash", 3400)]
        public void EmbeddedCuesHaveTheExpectedLengthAndHeadroom(string name, int milliseconds)
        {
            float[] samples = StormSamples.Read(name);
            Assert.Equal(milliseconds * StormSamples.Rate / 1000, samples.Length);
            Assert.InRange(samples.Max(Math.Abs), .5f, .99f);
            Assert.InRange(samples.Average(x => x * x), .001f, .12f);
            Assert.Equal(0f, samples[0]);
            Assert.Equal(0f, samples[^1]);
        }

        [Theory]
        [InlineData(0, 900, 1200)]
        [InlineData(3600, 4200, 4320)]
        public void FirstBoltPushesThenTheNextWarningIsLethal(int start, int first, int second)
        {
            var clock = new StormClock();
            var rock = new StormDamage();
            for (int t = start + 1; t <= second; ++t)
            {
                bool fired = clock.Step(t, true);
                Assert.Equal(t == first || t == second, fired);
                if (t == first - 60 || t == second - 60)
                {
                    Assert.True(clock.Cloud && clock.Locked);
                    Assert.Equal(t == second - 60, clock.NextIsLethal);
                }
                if (!fired) continue;
                Assert.Equal(t == second, StormClock.IsLethal(clock.Strikes));
                Assert.False(rock.Hit(t, 3));
            }
            Assert.True(StormClock.IsLethal(3));
        }

        [Fact]
        public void ThreeSecondsOfSafetyResetTheLethalWarning()
        {
            var clock = new StormClock();
            for (int t = 1; t <= 1079; t++) clock.Step(t, t <= 900);
            Assert.True(clock.NextIsLethal);
            clock.Step(1080, false);
            Assert.False(clock.NextIsLethal);
            for (int t = 1081; t <= 1680; t++) Assert.Equal(t == 1680, clock.Step(t, true));
            Assert.False(StormClock.IsLethal(clock.Strikes));
        }

        [Fact]
        public void UpperQuarterUsesWaterAndMapTop()
        {
            Assert.Equal((Fix)27L, StormRules.Limit((Fix)40L, (Fix)(-12L)));
        }

        [Fact]
        public void CoverAndDodgingProtectOtherPlayers()
        {
            var x = (Fix)3L;
            var floor = (Fix)4L;
            Assert.True(StormRules.Touches(new Vec2(x, (Fix)6L), x, floor));
            Assert.False(StormRules.Touches(new Vec2(x, (Fix)3L), x, floor));
            Assert.False(StormRules.Touches(new Vec2((Fix)5L, (Fix)6L), x, floor));
        }

        [Fact]
        public void BlackHoleMustBeNearAndAboveCover()
        {
            var center = new Vec2((Fix)3L, (Fix)6L);
            Assert.True(StormRules.Absorbs(center, Fix.One, Fix.Zero, Fix.Zero));
            Assert.False(StormRules.Absorbs(center, Fix.One, Fix.Zero, (Fix)7L));
            Assert.False(StormRules.Absorbs(center, Fix.One, (Fix)9L, Fix.Zero));
            Assert.False(StormRules.Absorbs(center, -Fix.One, Fix.Zero, Fix.Zero));
        }

        [Theory]
        [InlineData(1, 2)]
        [InlineData(2, 3)]
        [InlineData(3, 4)]
        public void ResizingChangesResistance(int size, int hits)
        {
            Assert.Equal(hits, StormRules.Resistance((Fix)(long)size, (Fix)2L));
        }

        [Fact]
        public void OpeningAndAcceleration()
        {
            var clock = new StormClock();
            var strikes = new List<int>();
            for (int t = 1; t <= 64 * 60; ++t)
            {
                if (clock.Step(t, true)) strikes.Add(t);
                if (t <= 11 * 60) Assert.Equal(t == 11 * 60, clock.Cloud);
                if (t == 13 * 60) Assert.True(clock.Warn);
                if (t == 14 * 60) Assert.True(clock.Locked);
            }
            Assert.Equal(new[] { 15,20,25,30,35,40,45,50,55,60,62,64 }.Select(s => s * 60), strikes);
        }

        [Fact]
        public void LastSecondDodgeLeavesTheBoltBehind()
        {
            var clock = new StormClock();
            for (int t = 301; t < 900; t++) Assert.False(clock.Step(t, t <= 840));
            Assert.True(clock.Step(900, false));
            for (int t = 901; t < 1020; t++) clock.Step(t, false);
            Assert.Equal(1, clock.Strikes);
            clock.Step(1020, false);
            Assert.Equal(0, clock.Strikes);
            Assert.False(clock.Cloud);
        }

        [Fact]
        public void BriefDescentPausesExposure()
        {
            var clock = new StormClock();
            for (int t = 301; t < 1079; t++) Assert.False(clock.Step(t, t < 720 || t >= 899));
            Assert.True(clock.Step(1079, true));
        }

        [Fact]
        public void LateArrivalStillGetsTenSeconds()
        {
            var clock = new StormClock();
            for (int t = 3601; t <= 4320; t++)
                Assert.Equal(t == 4200 || t == 4320, clock.Step(t, true));
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void DamageStaysWithTheRock(int resistance)
        {
            var rock = new StormDamage();
            for (int i = 1; i <= resistance; ++i)
                Assert.Equal(i == resistance, rock.Hit(i * 300, resistance));
            Assert.False(rock.Healed(resistance * 300 + 899));
            Assert.False(rock.Hit(resistance * 300 + 900, resistance));
            Assert.Equal(1, rock.Hits);
        }
    }
}
