using BoplFixedMath;
using BoplMorePlayers.Maps;
using BoplMorePlayers.Match;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class LavaLayoutTests
    {
        private static readonly List<SpawnPlatform> Platforms = LavaLayout.Rocks
            .Select(rock => new SpawnPlatform(rock.Position, new Vec2(rock.Angle), new Vec2(rock.HalfWidth, rock.HalfHeight), rock.Radius, false))
            .ToList();

        [Fact]
        public void Rocks_AreTheSameOnBothSides()
        {
            foreach (LavaRock rock in LavaLayout.Rocks)
            {
                Assert.Contains(LavaLayout.Rocks, other =>
                    other.Position.x == -rock.Position.x && other.Position.y == rock.Position.y && other.Angle == -rock.Angle
                    && other.HalfWidth == rock.HalfWidth && other.HalfHeight == rock.HalfHeight && other.Radius == rock.Radius
                    && other.Mass == rock.Mass && other.MomentOfInertia == rock.MomentOfInertia && other.RotationSpeed == rock.RotationSpeed);
            }
        }

        [Theory]
        [InlineData(2)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(8)]
        public void Spawns_AreTheSameOnBothSides(int teams)
        {
            Vec2[] spawns = LavaLayout.Spawns.Take(teams).ToArray();

            Assert.All(spawns, spawn => Assert.Contains(new Vec2(-spawn.x, spawn.y), spawns));
        }

        [Theory]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        public void EachTeamHasItsOwnRock(int teams)
        {
            // SpawnPlanner não pode trocar nenhum destes pontos por um inventado.
            Vec2[] spawns = new SpawnPlanner(Platforms, LavaLayout.Spawns).Extend(teams);

            Assert.Equal(LavaLayout.Spawns.Take(teams), spawns);
            Assert.Equal(teams, spawns.Select(spawn => LandingOf(spawn).Center).Distinct().Count());
        }

        [Fact]
        public void Spawns_AreAShortDropFromFlatGround()
        {
            foreach (Vec2 spawn in LavaLayout.Spawns)
            {
                Assert.True(LandingOf(spawn).TryGetTop(spawn.x, out Vec2 top, out Fix normalY));
                Assert.InRange((float)(spawn.y - top.y), 2.4f, 2.7f);
                Assert.True((float)normalY > 0.98f, $"({spawn.x}, {spawn.y}) nasce sobre uma encosta.");
                Assert.InRange((float)Platforms.Min(platform => (float)platform.DistanceTo(spawn)), 1.5f, 2.7f);
            }
        }

        // A plataforma mais alta na vertical abaixo do ponto.
        private static SpawnPlatform LandingOf(Vec2 spawn)
        {
            return Platforms
                .Where(platform => platform.TryGetTop(spawn.x, out Vec2 top, out _) && top.y <= spawn.y)
                .OrderByDescending(platform => platform.TryGetTop(spawn.x, out Vec2 top, out _) ? (float)top.y : float.MinValue)
                .First();
        }
    }
}
