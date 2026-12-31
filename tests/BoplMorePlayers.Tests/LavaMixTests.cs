using BoplMorePlayers.Maps;
using Xunit;

namespace BoplMorePlayers.Tests
{
    // As receitas dos sons da lava, com sons de mentira no lugar dos do jogo.
    public class LavaMixTests
    {
        public static IEnumerable<object[]> Sounds => LavaSound.All.Select((sound, i) => new object[] { i, sound.Name });

        [Theory]
        [MemberData(nameof(Sounds))]
        public void OpensAndClosesInSilenceAndNeverClips(int index, string name)
        {
            SoundMix mix = LavaSound.All[index].Mix(Fake);

            Assert.StartsWith("lava", name);
            foreach (float[] side in new[] { mix.Left, mix.Right })
            {
                Assert.True(side.All(float.IsFinite));
                Assert.InRange(side.Max(Math.Abs), 0.5f, 0.96f);
                Assert.Equal(0f, side[0]);
                Assert.Equal(0f, side[^1], 2);
            }
        }

        [Fact]
        public void TheWarningEndsExactlyWhenTheJetComes()
        {
            // A simulação dá 60 passos por segundo.
            Assert.Equal(GeyserClock.WarningTicks * SoundMix.Rate / 60, LavaSound.Warning.Mix(Fake).Left.Length);
        }

        // Um nome a mais seria lido à toa; um a menos deixaria o mapa sem os sons.
        [Fact]
        public void TheRecipesUseExactlyTheSoundsThatAreRead()
        {
            var asked = new SortedSet<string>();
            foreach (LavaSound sound in LavaSound.All)
            {
                sound.Mix(name =>
                {
                    asked.Add(name);
                    return Fake(name);
                });
            }

            Assert.Equal(new SortedSet<string>(LavaMix.Ingredients), asked);
        }

        [Theory]
        [InlineData(1f, 440)]
        [InlineData(0.5f, 220)]
        [InlineData(2f, 880)]
        public void PlayedSlowerASoundGetsLower(float speed, int expected)
        {
            SoundMix piece = Tone(440f).Play(speed, 1f);

            Assert.Equal(SoundMix.Rate, piece.Left.Length);
            Assert.InRange(Turns(piece.Left), expected - 1, expected + 1);
            Assert.Equal(piece.Left, piece.Right);
        }

        [Fact]
        public void PastTheEndOfTheRecordingThereIsSilence()
        {
            SoundMix piece = Tone(440f).Play(1f, 1f, 2.5f);

            Assert.InRange(Loudness(piece.Left.Take(SoundMix.Rate / 2)), 0.69f, 0.72f);
            Assert.Equal(0f, Loudness(piece.Left.Skip(SoundMix.Rate / 2 + 2)));
        }

        [Theory]
        [InlineData(100f, true)]
        [InlineData(4000f, false)]
        public void EachFilterKeepsItsSide(float frequency, bool low)
        {
            float lowPassed = Loudness(Tone(frequency).Play(1f, 1f).LowPass(800f).Left);
            float highPassed = Loudness(Tone(frequency).Play(1f, 1f).HighPass(800f).Left);

            Assert.InRange(low ? lowPassed : highPassed, 0.68f, 0.73f);
            Assert.InRange(low ? highPassed : lowPassed, 0f, 0.03f);
        }

        internal static Recording Fake(string name) => Tone(80f + 40f * name.Length);

        // 3 segundos de uma nota só, em um lado só e com metade das amostras: a leitura precisa acertar os dois.
        private static Recording Tone(float frequency)
        {
            const int Rate = SoundMix.Rate / 2;
            return new Recording(Enumerable.Range(0, Rate * 3).Select(i => (float)Math.Sin(i * 2.0 * Math.PI * frequency / Rate)).ToArray(), 1, Rate);
        }

        // Quantas vezes a onda sobe pelo zero.
        private static int Turns(float[] side) => Enumerable.Range(1, side.Length - 1).Count(i => side[i - 1] < 0f && side[i] >= 0f);

        private static float Loudness(IEnumerable<float> side) => (float)Math.Sqrt(side.Average(value => value * value));
    }
}
