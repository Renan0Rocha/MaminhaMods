using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class ConditionMixTests
    {
        private static readonly Dictionary<string, Func<SoundMix>> recipes = new()
        {
            ["gravidade"] = ConditionMix.Gravity,
            ["queda"] = ConditionMix.MeteorFall,
            ["batida"] = ConditionMix.MeteorHit,
            ["água"] = () => ConditionMix.FloodRise(Flood.RisingTicks / 60f),
        };

        public static IEnumerable<object[]> Names => recipes.Keys.Select(name => new object[] { name });

        [Theory]
        [MemberData(nameof(Names))]
        public void OpensAndClosesInSilenceAndNeverClips(string name)
        {
            SoundMix mix = recipes[name]();
            foreach (float[] side in new[] { mix.Left, mix.Right })
            {
                Assert.True(side.All(float.IsFinite));
                Assert.InRange(side.Max(Math.Abs), 0.4f, 0.96f);
                Assert.Equal(0f, side[0]);
                Assert.Equal(0f, side[^1], 2);
            }
        }

        // O assobio dura a queda inteira, e quase tudo dele está no fim: antes, parecia que o som vinha adiantado.
        [Fact]
        public void TheMeteorIsLoudestWhenItHits()
        {
            SoundMix mix = ConditionMix.MeteorFall();
            Assert.Equal(RainClock.Meteors().FallTicks * SoundMix.Rate / 60, mix.Left.Length);
            int third = mix.Left.Length / 3;
            Assert.True(Loudness(mix.Left.Take(third)) * 5f < Loudness(mix.Left.Skip(2 * third)));
        }

        [Fact]
        public void TheWaterGetsLouderAsItRises()
        {
            float[] side = ConditionMix.FloodRise(5f).Left;
            Assert.True(Loudness(side.Take(SoundMix.Rate / 2)) * 1.8f < Loudness(side.Skip(3 * SoundMix.Rate).Take(SoundMix.Rate)));
        }

        private static float Loudness(IEnumerable<float> side) => (float)Math.Sqrt(side.Average(value => value * value));
    }
}
