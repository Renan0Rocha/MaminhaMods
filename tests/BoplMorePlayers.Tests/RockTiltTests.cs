using BoplFixedMath;
using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class RockTiltTests
    {
        [Fact]
        public void Empty_ItStaysStraight()
        {
            Assert.Equal(Fix.Zero, After(100, Fix.Zero).Angle);
        }

        // Ângulo negativo abaixa o lado direito.
        [Theory]
        [InlineData(1, -0.2f)]
        [InlineData(-1, 0.2f)]
        [InlineData(2, -0.35f)]
        [InlineData(-8, 0.35f)]
        public void ItLeansToTheSideWithMorePeople_UpToALimit(int load, float angle)
        {
            Assert.Equal(angle, (float)After(200, (Fix)(long)load).Angle, 3);
        }

        [Fact]
        public void ItLeansSlowly_AndTheChangesAddUpToTheAngle()
        {
            var tilt = new RockTilt();
            Fix sum = Fix.Zero;
            for (int i = 0; i < 300; i++)
            {
                Fix change = tilt.Step(i < 150 ? (Fix)2L : (Fix)(-1L));
                Assert.True(Fix.Abs(change) <= RockTilt.PerTick);
                sum += change;
            }

            Assert.Equal(tilt.Angle, sum);
        }

        [Fact]
        public void WhenPeopleLeave_ItGoesBackStraight()
        {
            RockTilt tilt = After(100, (Fix)2L);
            for (int i = 0; i < 100; i++)
            {
                tilt.Step(Fix.Zero);
            }

            Assert.Equal(Fix.Zero, tilt.Angle);
        }

        [Fact]
        public void PastTheEnd_APersonWeighsAsOnTheEnd()
        {
            Assert.Equal(Fix.One, RockTilt.Place((Fix)20L, (Fix)17L));
            Assert.Equal(-Fix.One, RockTilt.Place((Fix)(-20L), (Fix)17L));
        }

        private static RockTilt After(int ticks, Fix load)
        {
            var tilt = new RockTilt();
            for (int i = 0; i < ticks; i++)
            {
                tilt.Step(load);
            }

            return tilt;
        }
    }
}
