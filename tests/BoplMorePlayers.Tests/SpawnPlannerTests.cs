using System.Globalization;
using BoplFixedMath;
using BoplMorePlayers.Match;
using Xunit;
using Xunit.Abstractions;

namespace BoplMorePlayers.Tests
{
    // Dados/niveis-2.5.1.tsv: plataformas e pontos de nascimento dos 124 níveis do jogo, lidos com o jogo rodando
    // (tests/LocalMultiplayer, modo "mapas").
    public class SpawnPlannerTests
    {
        private const float PlayerRadius = 0.76f;

        private readonly ITestOutputHelper output;

        public SpawnPlannerTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        public static IEnumerable<object[]> TeamCounts() => new[] { new object[] { 5 }, new object[] { 6 }, new object[] { 7 }, new object[] { 8 } };

        [Theory]
        [MemberData(nameof(TeamCounts))]
        public void Extend_NeverStacksPlayersOrSpawnsInsidePlatforms(int teams)
        {
            var nearest = new List<(float Distance, string Level)>();
            foreach (Level level in Level.All)
            {
                Vec2[] spawns = new SpawnPlanner(level.Platforms, level.Spawns).Extend(teams);

                Assert.Equal(teams, spawns.Length);
                foreach (Vec2 spawn in spawns)
                {
                    float clearance = level.Platforms.Min(platform => (float)platform.DistanceTo(spawn));
                    bool isOriginal = level.Spawns.Contains(spawn);
                    Assert.True(isOriginal || clearance >= PlayerRadius * 1.3f, $"{level.Name}: ponto ({spawn.x}, {spawn.y}) a {clearance:F2} de uma plataforma.");
                    Assert.InRange((float)spawn.y, -8.5f, 36f);
                    Assert.InRange((float)spawn.x, -49f, 49f);
                }

                // Alguns níveis já nascem apertados (no "e 19", os 4 originais ficam a 1,5 um do outro): o limite é não
                // ficar pior do que o próprio jogo.
                float distance = MinDistance(spawns);
                float limit = Math.Min(PlayerRadius * 3f, MinDistance(level.Spawns));
                Assert.True(distance >= limit, $"{level.Name}: jogadores nascem a {distance:F2} um do outro (limite {limit:F2}).");
                nearest.Add((distance, level.Name));
            }

            nearest.Sort();
            output.WriteLine($"{teams} times, distância mínima entre nascimentos: menor {nearest[0].Distance:F1}, mediana {nearest[nearest.Count / 2].Distance:F1}");
            output.WriteLine("Mais apertados: " + string.Join(", ", nearest.Take(12).Select(entry => $"{entry.Level}={entry.Distance:F1}")));
        }

        [Fact]
        public void Extend_KeepsOriginalSpawnsFirst()
        {
            var replaced = new List<string>();
            foreach (Level level in Level.All)
            {
                Vec2[] spawns = new SpawnPlanner(level.Platforms, level.Spawns).Extend(8);
                for (int i = 0; i < level.Spawns.Length; i++)
                {
                    bool tooClose = level.Spawns.Take(i).Any(other => (float)Vec2.Distance(level.Spawns[i], other) < 4f);
                    if (tooClose)
                    {
                        replaced.Add($"{level.Name}#{i}");
                        continue;
                    }

                    Assert.Equal(level.Spawns[i], spawns[i]);
                }
            }

            output.WriteLine($"{replaced.Count} de {Level.All.Count * 4} pontos originais trocados por nascerem colados em outro: {string.Join(", ", replaced)}");
            Assert.InRange(replaced.Count, 1, 25);
        }

        [Fact]
        public void Extend_UsesDriftingPlatformsOnlyWhereTheLevelAlreadyDoes()
        {
            foreach (Level level in Level.All.Where(level => level.Platforms.Any(platform => platform.Drifts)))
            {
                List<SpawnPlatform> usedByLevel = level.Spawns.Select(spawn => Landing(level, spawn)).ToList();
                foreach (Vec2 spawn in new SpawnPlanner(level.Platforms, level.Spawns).Extend(8))
                {
                    SpawnPlatform landing = Landing(level, spawn);
                    Assert.True(!landing.Drifts || usedByLevel.Any(platform => platform.Center.Equals(landing.Center)),
                        $"{level.Name}: ponto ({spawn.x}, {spawn.y}) sobre uma plataforma que anda.");
                }
            }
        }

        [Fact]
        public void Extend_IsDeterministic()
        {
            foreach (Level level in Level.All)
            {
                Assert.Equal(
                    new SpawnPlanner(level.Platforms, level.Spawns).Extend(8),
                    new SpawnPlanner(level.Platforms, level.Spawns).Extend(8));
            }
        }

        [Fact]
        public void Near_KeepsTeamTogetherWithoutStacking()
        {
            var farthest = new List<(float Distance, string Level)>();
            foreach (Level level in Level.All)
            {
                var planner = new SpawnPlanner(level.Platforms, level.Spawns);
                var occupied = new List<Vec2>(planner.Extend(4));
                for (int member = 1; member < 4; member++)
                {
                    Vec2 teammate = planner.Near(occupied[0], occupied);
                    Assert.True(MinDistance(occupied.Append(teammate).ToArray()) >= 2f || teammate.Equals(occupied[0]), $"{level.Name}: companheiros empilhados.");
                    occupied.Add(teammate);
                }

                farthest.Add((occupied.Skip(4).Max(position => (float)Vec2.Distance(position, occupied[0])), level.Name));
            }

            farthest.Sort();
            farthest.Reverse();
            output.WriteLine("Time de 4 mais espalhado: " + string.Join(", ", farthest.Take(8).Select(entry => $"{entry.Level}={entry.Distance:F1}")));
        }

        [Fact]
        public void TryGetTop_FindsUpperOutline()
        {
            foreach (Level level in Level.All)
            {
                foreach (SpawnPlatform platform in level.Platforms)
                {
                    float reach = Math.Abs((float)platform.Right.x) * (float)platform.HalfWidth + (float)platform.Radius;
                    for (float x = -reach + 0.05f; x < reach - 0.05f; x += 0.7f)
                    {
                        Assert.True(platform.TryGetTop(platform.Center.x + (Fix)x, out Vec2 top, out Fix normalY));
                        Assert.InRange((float)platform.DistanceTo(top), -0.02f, 0.02f);
                        Assert.InRange((float)platform.DistanceTo(top + Vec2.up * (Fix)0.5f), 0f, 0.55f);
                        Assert.InRange((float)normalY, 0f, 1.001f);
                    }
                }
            }
        }

        private static SpawnPlatform Landing(Level level, Vec2 spawn)
        {
            return level.Platforms
                .Where(platform => platform.TryGetTop(spawn.x, out Vec2 top, out _) && top.y <= spawn.y)
                .MaxBy(platform => platform.TryGetTop(spawn.x, out Vec2 top, out _) ? (float)top.y : float.MinValue);
        }

        private static float MinDistance(Vec2[] points)
        {
            float min = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                for (int j = i + 1; j < points.Length; j++)
                {
                    min = Math.Min(min, (float)Vec2.Distance(points[i], points[j]));
                }
            }

            return min;
        }

        private sealed class Level
        {
            public static readonly IReadOnlyList<Level> All = Load();

            public string Name { get; private init; } = "";
            public List<SpawnPlatform> Platforms { get; } = new List<SpawnPlatform>();
            public Vec2[] Spawns { get; private set; } = Array.Empty<Vec2>();

            private static List<Level> Load()
            {
                var levels = new SortedDictionary<int, Level>();
                foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Dados", "niveis-2.5.1.tsv")))
                {
                    string[] fields = line.Split('\t');
                    int index = int.Parse(fields[1], CultureInfo.InvariantCulture);
                    switch (fields[0])
                    {
                        case "NIVEL":
                            levels[index] = new Level { Name = fields[2] };
                            break;
                        case "CHAO":
                            levels[index].Platforms.Add(new SpawnPlatform(new Vec2(F(fields[2]), F(fields[3])), new Vec2(F(fields[4])),
                                new Vec2(F(fields[5]), F(fields[6])), F(fields[7]), fields[8] == "anda"));
                            break;
                        case "SPAWN":
                            levels[index].Spawns = levels[index].Spawns.Append(new Vec2(F(fields[2]), F(fields[3]))).ToArray();
                            break;
                    }
                }

                Assert.Equal(124, levels.Count);
                return levels.Values.ToList();
            }

            private static Fix F(string text) => (Fix)double.Parse(text, CultureInfo.InvariantCulture);
        }
    }
}
