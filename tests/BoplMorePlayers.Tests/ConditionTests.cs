using System.Globalization;
using BoplFixedMath;
using BoplMorePlayers.Maps;
using Xunit;
using Xunit.Abstractions;

namespace BoplMorePlayers.Tests
{
    public class ConditionTests
    {
        private static readonly Fix water = Constants.WATER_HEIGHT;

        private readonly ITestOutputHelper output;

        public ConditionTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        // As sementes são o relógio do PC, em milissegundos: rodadas seguidas têm sementes parecidas.
        [Theory]
        [InlineData(1u)]
        [InlineData(16u)]
        [InlineData(1000u)]
        [InlineData(45000u)]
        public void Conditions_AreRareInTheAskedMeasure(uint apart)
        {
            const int Rounds = 90000;
            var counts = Enumerable.Range(0, Rounds).Select(i => ConditionDraw.From(987654u + (uint)i * apart, true)).GroupBy(condition => condition)
                .ToDictionary(group => group.Key, group => group.Count() * 1000.0 / Rounds);

            Assert.InRange(counts[MapCondition.LowGravity], 76, 84);
            Assert.InRange(counts[MapCondition.Meteors], 47, 53);
            Assert.InRange(counts[MapCondition.Flood], 18, 22);
        }

        [Fact]
        public void TheSameSeed_GivesTheSameCondition()
        {
            Assert.All(Enumerable.Range(0, 500), seed => Assert.Equal(ConditionDraw.From((uint)seed, true), ConditionDraw.From((uint)seed, true)));
        }

        // Sem água, só a cheia deixa de sair: as outras continuam nas mesmas sementes.
        [Fact]
        public void InSpace_ThereIsNoFlood()
        {
            foreach (uint seed in Enumerable.Range(0, 20000))
            {
                MapCondition usual = ConditionDraw.From(seed, true);
                Assert.Equal(usual == MapCondition.Flood ? MapCondition.None : usual, ConditionDraw.From(seed, false));
            }
        }

        // Nos mapas do jogo com água, sobra lugar seco para todos, longe da água.
        [Fact]
        public void Flood_AlwaysLeavesDryGround()
        {
            int floods = 0;
            int still = 0;
            var heights = new List<float>();
            foreach ((string name, List<Shelf> shelves) in LevelsWithWater())
            {
                foreach (int drawn in new[] { 0, 1234, 2500, 5000, 7777, FloodPlan.Draws - 1 })
                {
                    Fix level = FloodPlan.Level(shelves, water, drawn);
                    Shelf[] seen = shelves.Where(shelf => shelf.Top > water).ToArray();
                    Shelf[] dry = seen.Where(shelf => shelf.Top > level).ToArray();
                    float width = dry.Sum(shelf => (float)shelf.Width);
                    Assert.True(dry.Length > 0 && (dry.Length == seen.Length || width >= 14f), $"{name}: sobram {width:F1} de chão seco.");
                    Assert.True(dry.All(shelf => (float)(shelf.Top - level) >= 2.4f) || level == water, $"{name}: chão seco perto demais da água.");
                    Assert.InRange((float)(level - water), 0f, 24f);
                    floods += dry.Length < seen.Length ? 1 : 0;
                    still += (float)(level - water) < 1f ? 1 : 0;
                    heights.Add((float)(level - water));
                }
            }

            heights.Sort();
            output.WriteLine($"{heights.Count} subidas: {floods} perdem plataformas, {still} quase não mudam; sobe {heights[0]:F1} a {heights[^1]:F1}, mediana {heights[heights.Count / 2]:F1}");
            Assert.True(floods > heights.Count / 2, $"Só {floods} de {heights.Count} subidas engolem alguma plataforma.");
        }

        [Fact]
        public void Flood_DoesNotDependOnTheOrderOfThePlatforms()
        {
            foreach ((string _, List<Shelf> shelves) in LevelsWithWater())
            {
                Assert.Equal(FloodPlan.Level(shelves, water, 4321), FloodPlan.Level(Enumerable.Reverse(shelves), water, 4321));
            }
        }

        // No mesmo mapa, uma subida pode ser bem mais alta que a outra.
        [Fact]
        public void Flood_ChangesHeightFromOneRiseToTheNext()
        {
            float[] spans = LevelsWithWater().Select(level =>
            {
                float[] rises = Enumerable.Range(0, 100).Select(i => (float)(FloodPlan.Level(level.Shelves, water, i * 100) - water)).ToArray();
                return rises.Max() - rises.Min();
            }).OrderBy(span => span).ToArray();
            output.WriteLine($"diferença entre a mais alta e a mais baixa: {spans[0]:F1} a {spans[^1]:F1}, mediana {spans[spans.Length / 2]:F1}");
            Assert.True(spans[spans.Length / 2] > 4f);
        }

        [Fact]
        public void Flood_WithoutPlatforms_StaysDown()
        {
            Assert.Equal(water, FloodPlan.Level(Array.Empty<Shelf>(), water, 5000));
        }

        private static IEnumerable<(string Name, List<Shelf> Shelves)> LevelsWithWater()
        {
            var levels = new Dictionary<string, (string Name, List<Shelf> Shelves)>();
            foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Dados", "niveis-2.5.1.tsv")))
            {
                string[] fields = line.Split('\t');
                if (fields[0] == "NIVEL" && fields[3] != "space")
                {
                    levels[fields[1]] = ($"{fields[2]} ({fields[1]})", new List<Shelf>());
                }
                else if (fields[0] == "CHAO" && levels.TryGetValue(fields[1], out var level))
                {
                    double[] n = fields.Skip(2).Take(6).Select(text => double.Parse(text, CultureInfo.InvariantCulture)).ToArray();
                    double across = Math.Abs(Math.Cos(n[2]) * n[3]) + Math.Abs(Math.Sin(n[2]) * n[4]) + n[5];
                    double up = Math.Abs(Math.Sin(n[2]) * n[3]) + Math.Abs(Math.Cos(n[2]) * n[4]) + n[5];
                    level.Shelves.Add(new Shelf((Fix)(n[1] + up), (Fix)(2 * across)));
                }
            }

            Assert.Equal(102, levels.Count);
            return levels.Values;
        }
    }
}
