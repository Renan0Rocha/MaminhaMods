using BoplFixedMath;
using BoplMorePlayers.Maps;
using BoplMorePlayers.Match;
using Xunit;

namespace BoplMorePlayers.Tests
{
    public class LavaLayoutTests
    {
        public static TheoryData<string> Names => new TheoryData<string>(LavaLayout.Maps.Select(map => map.Name));

        public static TheoryData<string, int> NamesAndTeams(params int[] teams)
        {
            var data = new TheoryData<string, int>();
            foreach (LavaMap map in LavaLayout.Maps)
            {
                foreach (int count in teams)
                {
                    data.Add(map.Name, count);
                }
            }

            return data;
        }

        [Fact]
        public void EachMapHasItsOwnName_AndTheNumberFitsInAByte()
        {
            Assert.Equal(LavaLayout.Maps.Length, LavaLayout.Maps.Select(map => map.Name).Distinct().Count());
            Assert.InRange(124 + LavaLayout.Maps.Length, 125, 256);
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void EachPlatformOfTheScene_HasItsRock(string name)
        {
            Assert.Equal(LavaLayout.ScenePlatforms.Length, Map(name).Rocks.Length);
            Assert.Equal(8, Map(name).Spawns.Length);
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void Rocks_AreTheSameOnBothSides(string name)
        {
            LavaRock[] rocks = Map(name).Rocks;
            foreach (LavaRock rock in rocks)
            {
                Assert.Contains(rocks, other =>
                    other.Position.x == -rock.Position.x && other.Position.y == rock.Position.y && other.Angle == -rock.Angle
                    && other.HalfWidth == rock.HalfWidth && other.HalfHeight == rock.HalfHeight && other.Radius == rock.Radius
                    && other.Mass == rock.Mass && other.MomentOfInertia == rock.MomentOfInertia && other.RotationSpeed == rock.RotationSpeed);
            }
        }

        // Entre duas pedras cabe um jogador, e nenhuma é esconderijo do gêiser.
        [Theory]
        [MemberData(nameof(Names))]
        public void Rocks_LeaveRoomToPass_AndTheGeyserReachesThemAll(string name)
        {
            List<SpawnPlatform> platforms = Platforms(name);
            float jetTop = -11.3f + (float)LavaGeyser.FullHeight;
            for (int i = 0; i < platforms.Count; i++)
            {
                LavaRock rock = Map(name).Rocks[i];
                Assert.True((float)(rock.Position.y + rock.HalfHeight + rock.Radius) + 3f < jetTop, $"A pedra {i} passa do gêiser.");
                foreach (Vec2 point in Outline(rock))
                {
                    Assert.All(platforms.Where((_, j) => j != i), other => Assert.True((float)other.DistanceTo(point) > 2.5f, $"A pedra {i} está colada em outra."));
                }
            }
        }

        [Theory]
        [MemberData(nameof(NamesAndTeams), new[] { 2, 4, 5, 6, 8 })]
        public void Spawns_AreTheSameOnBothSides(string name, int teams)
        {
            Vec2[] spawns = Map(name).Spawns.Take(teams).ToArray();

            Assert.All(spawns, spawn => Assert.Contains(new Vec2(-spawn.x, spawn.y), spawns));
        }

        [Theory]
        [MemberData(nameof(NamesAndTeams), new[] { 5, 6, 7, 8 })]
        public void EachTeamHasItsOwnRock(string name, int teams)
        {
            // SpawnPlanner não pode trocar nenhum destes pontos por um inventado.
            List<SpawnPlatform> platforms = Platforms(name);
            Vec2[] spawns = new SpawnPlanner(platforms, Map(name).Spawns).Extend(teams);

            Assert.Equal(Map(name).Spawns.Take(teams), spawns);
            Assert.Equal(teams, spawns.Select(spawn => LandingOf(platforms, spawn).Center).Distinct().Count());
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void Spawns_AreAShortDropFromFlatGround(string name)
        {
            List<SpawnPlatform> platforms = Platforms(name);
            foreach (Vec2 spawn in Map(name).Spawns)
            {
                Assert.True(LandingOf(platforms, spawn).TryGetTop(spawn.x, out Vec2 top, out Fix normalY));
                Assert.InRange((float)(spawn.y - top.y), 2.4f, 2.7f);
                Assert.True((float)normalY > 0.98f, $"({spawn.x}, {spawn.y}) nasce sobre uma encosta.");
                Assert.InRange((float)platforms.Min(platform => (float)platform.DistanceTo(spawn)), 1.5f, 2.7f);
            }
        }

        // Cada pedra tem o próprio ritmo, então qualquer lugar de uma pode coincidir com qualquer lugar da outra.
        [Theory]
        [MemberData(nameof(Names))]
        public void MovingRocks_NeverTouchAnother(string name)
        {
            LavaMap map = Map(name);
            List<SpawnPlatform> platforms = Platforms(name, true);
            foreach (LavaMotion motion in map.Motions.Concat((map.Pans ?? new int[0]).Select(pan => new LavaMotion(pan))))
            {
                foreach (double angle in Angles(motion))
                {
                    Vec2[] outline = Outline(map.Rocks[motion.Rock], angle, (float)map.WidestOf(motion.Rock)).ToArray();
                    for (int other = 0; other < platforms.Count; other++)
                    {
                        if (other == motion.Rock || OnTheSameWheel(map, motion, other))
                        {
                            continue;
                        }

                        float nearest = (
                            from mine in Offsets(map, motion.Rock)
                            from theirs in Offsets(map, other)
                            from point in outline
                            select (float)platforms[other].DistanceTo(point + mine - theirs)).Min();
                        Assert.True(nearest > 2.5f, $"A pedra {motion.Rock} chega a {nearest} da pedra {other}.");
                    }
                }
            }
        }

        // As cabines da mesma roda andam no mesmo passo.
        [Fact]
        public void CabinsOfAWheel_StayApart()
        {
            LavaMap map = Map("Rodas-gigantes");
            RockOrbit[] orbits = map.Motions.Select(motion => new RockOrbit(motion.Orbit)).ToArray();
            for (int tick = 0; tick < 960; tick++)
            {
                Vec2[] places = map.Motions.Select((motion, i) => map.Rocks[motion.Rock].Position + orbits[i].Offset).ToArray();
                for (int i = 0; i < places.Length; i++)
                {
                    for (int j = 0; j < i; j++)
                    {
                        // Cada uma tem 8 de largura e 5 de altura.
                        Vec2 apart = places[i] - places[j];
                        Assert.True(Math.Abs((float)apart.x) > 10.5f || Math.Abs((float)apart.y) > 7.5f, $"Juntas no passo {tick}.");
                    }
                }

                Assert.All(orbits, orbit => orbit.Step(false));
            }
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void FallingRocks_GoAllTheWayUnder(string name)
        {
            LavaMap map = Map(name);
            foreach (LavaMotion motion in map.Motions.Where(motion => motion.Crumbles > 0))
            {
                Assert.All(Outline(map.Rocks[motion.Rock]), point => Assert.True((float)(point.y - LavaLayout.Hundredths(motion.Crumbles)) < -12f));
            }

            foreach (int pan in map.Pans ?? new int[0])
            {
                Assert.All(Outline(map.Rocks[pan]), point => Assert.True((float)(point.y - PanBalance.Deepest) < -12f));
            }
        }

        // Acima da marca ficam pedras para os 8 times.
        [Fact]
        public void TheTide_LeavesTheUpperRocksDry()
        {
            LavaMap map = Map("Maré");
            float level = -11.3f + (float)LavaTide.Height;
            float[] tops = map.Rocks.Select(rock => (float)(rock.Position.y + rock.HalfHeight + rock.Radius) - level).ToArray();
            Assert.Equal(6, tops.Count(top => top > 2f));
            Assert.Equal(2, tops.Count(top => top < 0f));
        }

        [Fact]
        public void EachHazardHasItsMap()
        {
            LavaHazard[] all = Enum.GetValues(typeof(LavaHazard)).Cast<LavaHazard>().Where(hazard => hazard != LavaHazard.None).ToArray();
            Assert.Equal(all, LavaLayout.Maps.Select(map => map.Hazard).Where(hazard => hazard != LavaHazard.None).OrderBy(hazard => hazard));
            Assert.Equal(26, LavaLayout.Maps.Length);
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void DivingRocks_GoAllTheWayUnder(string name)
        {
            foreach (LavaMotion motion in Map(name).Motions.Where(motion => motion.Dive != null))
            {
                Assert.All(Outline(Map(name).Rocks[motion.Rock]), point =>
                    Assert.True((float)(point.y - motion.Dive.Deepest) < -12f, $"A pedra {motion.Rock} não afunda toda."));
            }
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void MovingRocks_MoveTheSameOnBothSides(string name)
        {
            LavaMap map = Map(name);
            foreach (LavaMotion motion in map.Motions)
            {
                Vec2 place = map.Rocks[motion.Rock].Position;
                LavaMotion mirror = Assert.Single(map.Motions, other => map.Rocks[other.Rock].Position == new Vec2(-place.x, place.y));
                Assert.Same(motion.Dive, mirror.Dive);
                Assert.Equal(motion.Leans, mirror.Leans);
                Assert.Equal(motion.Launches, mirror.Launches);
                Assert.Equal(motion.Spins, mirror.Spins);
                Assert.Equal(motion.Crumbles, mirror.Crumbles);
                Assert.Equal(motion.Swell?.First, mirror.Swell?.First);
                Assert.Equal(motion.Swell?.Second, mirror.Swell?.Second);
                Assert.Equal(motion.Belt == BeltWay.Still ? BeltWay.Still : motion.Belt == BeltWay.Left ? BeltWay.Right : BeltWay.Left, mirror.Belt);
                Assert.Equal(motion.Orbit?.Ticks, mirror.Orbit?.Ticks);
                if (motion.Orbit != null)
                {
                    Assert.NotEqual(motion.Orbit.Clockwise, mirror.Orbit.Clockwise);
                    Assert.Equal(Math.Cos((float)motion.Orbit.Start), -Math.Cos((float)mirror.Orbit.Start), 3);
                    Assert.Equal(Math.Sin((float)motion.Orbit.Start), Math.Sin((float)mirror.Orbit.Start), 3);
                }

                Assert.Equal(motion.Drift?.Ticks, mirror.Drift?.Ticks);
                if (motion.Drift != null)
                {
                    Assert.Equal(new Vec2(-motion.Drift.Way.x, motion.Drift.Way.y), mirror.Drift.Way);
                }
            }
        }

        // O chão nunca some inteiro: quando o meio treme, os lados já voltaram, e o contrário também.
        [Fact]
        public void TheCraterFloor_AlwaysHasASafePart()
        {
            RockDive[] parts = Map("Cratera").Motions.Select(motion => new RockDive(motion.Dive)).ToArray();
            for (int i = 0; i < 7200; i++)
            {
                Assert.All(parts, part => part.Step(false));
                Assert.Contains(parts, part => part.Stage == DiveStage.Up);
            }
        }

        private static LavaMap Map(string name) => LavaLayout.Maps.Single(map => map.Name == name);

        private static List<SpawnPlatform> Platforms(string name) => Platforms(name, false);

        // widest: com as que incham no maior tamanho.
        private static List<SpawnPlatform> Platforms(string name, bool widest) => Map(name).Rocks
            .Select((rock, i) => new SpawnPlatform(rock.Position, new Vec2(rock.Angle), new Vec2(widest ? Map(name).WidestOf(i) : rock.HalfWidth, rock.HalfHeight), rock.Radius, false))
            .ToList();

        private static double[] Angles(LavaMotion motion) =>
            motion.Leans ? new[] { -(double)(float)RockTilt.Most, 0, (float)RockTilt.Most }
            : motion.Spins ? Enumerable.Range(0, 36).Select(step => step * Math.PI / 36).ToArray()
            : new[] { 0.0 };

        private static bool OnTheSameWheel(LavaMap map, LavaMotion motion, int other)
        {
            LavaMotion their = map.Motions.SingleOrDefault(their => their.Rock == other);
            return motion.Orbit != null && their?.Orbit != null && motion.Orbit.Clockwise == their.Orbit.Clockwise;
        }

        // Por onde a pedra passa, a partir de onde nasce.
        private static Vec2[] Offsets(LavaMap map, int rock)
        {
            LavaMotion motion = map.Motions.SingleOrDefault(motion => motion.Rock == rock);
            if (motion?.Orbit != null)
            {
                var orbit = new RockOrbit(motion.Orbit);
                return Enumerable.Range(0, 32).Select(_ =>
                {
                    for (int i = 0; i < motion.Orbit.Ticks / 32; i++)
                    {
                        orbit.Step(false);
                    }

                    return orbit.Offset;
                }).ToArray();
            }

            if (motion?.Launches == true)
            {
                return new[] { -1, 0, 3, 6, 9 }.Select(height => new Vec2(Fix.Zero, (Fix)(long)height)).ToArray();
            }

            if (map.Pans?.Contains(rock) == true)
            {
                return Enumerable.Range(-15, 24).Select(height => new Vec2(Fix.Zero, (Fix)(long)height)).ToArray();
            }

            Vec2 way = motion?.Drift?.Way ?? new Vec2(Fix.Zero, -(motion?.Dive?.Deepest ?? Fix.Zero));
            return way == Vec2.zero ? new[] { way } : Enumerable.Range(0, 9).Select(step => way * ((Fix)(long)step / (Fix)8L)).ToArray();
        }

        // Pontos da borda da pedra, em volta de cada canto.
        private static IEnumerable<Vec2> Outline(LavaRock rock, double lean = 0, float? halfWidth = null)
        {
            for (int i = 0; i < 32; i++)
            {
                double angle = (i + 0.5) * Math.PI / 16;
                double x = Math.Sign(Math.Cos(angle)) * (halfWidth ?? (float)rock.HalfWidth) + Math.Cos(angle) * (float)rock.Radius;
                double y = Math.Sign(Math.Sin(angle)) * (float)rock.HalfHeight + Math.Sin(angle) * (float)rock.Radius;
                double turn = (float)rock.Angle + lean;
                yield return rock.Position + new Vec2((Fix)(x * Math.Cos(turn) - y * Math.Sin(turn)), (Fix)(x * Math.Sin(turn) + y * Math.Cos(turn)));
            }
        }

        // A plataforma mais alta na vertical abaixo do ponto.
        private static SpawnPlatform LandingOf(List<SpawnPlatform> platforms, Vec2 spawn)
        {
            return platforms
                .Where(platform => platform.TryGetTop(spawn.x, out Vec2 top, out _) && top.y <= spawn.y)
                .OrderByDescending(platform => platform.TryGetTop(spawn.x, out Vec2 top, out _) ? (float)top.y : float.MinValue)
                .First();
        }
    }
}
