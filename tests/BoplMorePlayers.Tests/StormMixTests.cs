using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    // As receitas dos sons da tempestade, com os mesmos sons de mentira das da lava.
    public class StormMixTests
    {
        public static IEnumerable<object[]> Sounds => StormSound.All.Select((sound, i) => new object[] { i, sound.Name });

        [Theory]
        [MemberData(nameof(Sounds))]
        public void OpensAndClosesInSilenceAndNeverClips(int index, string name)
        {
            SoundMix mix = StormSound.All[index].Mix(LavaMixTests.Fake);

            Assert.StartsWith("storm", name);
            foreach (float[] side in new[] { mix.Left, mix.Right })
            {
                Assert.True(side.All(float.IsFinite));
                Assert.InRange(side.Max(Math.Abs), 0.5f, 0.96f);
                Assert.Equal(0f, side[0]);
                Assert.Equal(0f, side[^1], 2);
            }
        }

        // As nuvens chegam, a carga começa e o raio cai: um som acaba quando o seguinte entra.
        [Fact]
        public void EachWarningLastsExactlyUntilTheNextStep()
        {
            var clock = new StormClock();
            int gathering = 0;
            int charging = 0;
            for (int time = 1; clock.Strikes == 0; time++)
            {
                clock.Step(time, true);
                gathering += clock.Cloud && !clock.Sparks ? 1 : 0;
                charging += clock.Sparks ? 1 : 0;
            }

            Assert.Equal(gathering, Ticks(StormSound.Gather));
            Assert.Equal(charging, Ticks(StormSound.Charge));
        }

        [Fact]
        public void TheRecipesUseExactlyTheSoundsThatAreRead()
        {
            var asked = new SortedSet<string>();
            foreach (StormSound sound in StormSound.All)
            {
                sound.Mix(name =>
                {
                    asked.Add(name);
                    return LavaMixTests.Fake(name);
                });
            }

            Assert.Equal(new SortedSet<string>(StormMix.Ingredients), asked);
        }

        private static int Ticks(StormSound sound) => sound.Mix(LavaMixTests.Fake).Left.Length * StormClock.Second / SoundMix.Rate;
    }
}
