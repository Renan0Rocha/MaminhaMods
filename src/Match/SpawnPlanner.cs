using System.Collections.Generic;
using BoplFixedMath;

namespace BoplMorePlayers.Match
{
    // Plataforma do nível na posição final, depois da animação de entrada: retângulo de meias medidas HalfWidth x
    // HalfHeight com os cantos arredondados por Radius.
    internal readonly struct SpawnPlatform
    {
        public readonly Vec2 Center;
        public readonly Vec2 Right;
        public readonly Vec2 Up;
        public readonly Fix HalfWidth;
        public readonly Fix HalfHeight;
        public readonly Fix Radius;

        // Anda sozinha pelo cenário (em órbita ou por um caminho) desde os primeiros segundos.
        public readonly bool Drifts;

        public SpawnPlatform(Vec2 center, Vec2 right, Vec2 extents, Fix radius, bool drifts)
        {
            Center = center;
            Right = right;
            Up = Vec2.MulByI(right);
            HalfWidth = extents.x;
            HalfHeight = extents.y;
            Radius = radius;
            Drifts = drifts;
        }

        // Negativa dentro da plataforma.
        public Fix DistanceTo(Vec2 point)
        {
            Vec2 offset = point - Center;
            Fix x = Fix.Abs(Vec2.Dot(offset, Right)) - HalfWidth;
            Fix y = Fix.Abs(Vec2.Dot(offset, Up)) - HalfHeight;
            if (x <= Fix.Zero && y <= Fix.Zero)
            {
                return Fix.Max(x, y) - Radius;
            }

            return Vec2.Magnitude(new Vec2(Fix.Max(x, Fix.Zero), Fix.Max(y, Fix.Zero))) - Radius;
        }

        // Ponto mais alto do contorno na vertical de x, e o componente vertical da normal ali (1 = chão plano).
        public bool TryGetTop(Fix x, out Vec2 top, out Fix normalY)
        {
            top = new Vec2(x, Fix.MinValue);
            normalY = Fix.Zero;
            Vec2 width = Right * HalfWidth;
            Vec2 height = Up * HalfHeight;
            Vec2[] corners = { Center + width + height, Center - width + height, Center - width - height, Center + width - height };
            Vec2[] normals = { Up, -Right, -Up, Right };
            for (int i = 0; i < corners.Length; i++)
            {
                Fix offset = x - corners[i].x;
                if (Fix.Abs(offset) <= Radius && Radius > Fix.Zero)
                {
                    Fix rise = Fix.Sqrt(Radius * Radius - offset * offset);
                    Raise(corners[i].y + rise, rise / Radius, ref top, ref normalY);
                }

                // Lado reto entre este canto e o próximo, empurrado para fora pelo raio.
                Vec2 from = corners[i] + normals[i] * Radius;
                Vec2 to = corners[(i + 1) % corners.Length] + normals[i] * Radius;
                if (normals[i].y > Fix.Zero && from.x != to.x && x >= Fix.Min(from.x, to.x) && x <= Fix.Max(from.x, to.x))
                {
                    Raise(from.y + (to.y - from.y) * ((x - from.x) / (to.x - from.x)), normals[i].y, ref top, ref normalY);
                }
            }

            return normalY > Fix.Zero;
        }

        private static void Raise(Fix y, Fix candidateNormalY, ref Vec2 top, ref Fix normalY)
        {
            if (y > top.y)
            {
                top.y = y;
                normalY = candidateNormalY;
            }
        }
    }

    // Escolhe pontos de nascimento além dos 4 que cada nível traz. O jogo é um lockstep determinístico: todas as
    // máquinas precisam chegar aos mesmos pontos, então aqui só entram Fix e ordens fixas (nada de float nem Random).
    internal sealed class SpawnPlanner
    {
        // Medidas tiradas dos 496 pontos originais (124 níveis): a queda até o chão tem mediana de 2,6, eles ficam a
        // pelo menos ~1,5 de qualquer plataforma e dentro destes limites do cenário.
        private static readonly Fix DropHeight = Ratio(13, 5);
        private static readonly Fix ClearanceAtSpawn = Ratio(3, 2);
        private static readonly Fix ClearanceOnTheWay = Fix.One;
        private static readonly Fix MaxAbsX = (Fix)46L;
        private static readonly Fix MinY = (Fix)(-7L);
        private static readonly Fix MaxY = (Fix)34L;

        // Só superfícies viradas para cima, com inclinação de até ~50 graus.
        private static readonly Fix GentleNormalY = Ratio(16, 25);
        private static readonly Fix SampleSpacing = Ratio(3, 2);

        // Níveis com só 1 ou 2 plataformas úteis (e 19, TLevel7, TLevel12): encostas de até ~70 graus e uma segunda camada mais
        // alta, como os próprios níveis fazem com o 3º e o 4º pontos.
        private static readonly Fix SteepNormalY = Ratio(17, 50);
        private static readonly Fix SecondLayerHeight = (Fix)6L;

        // Abaixo disto, dois jogadores nascem praticamente juntos. Também vale para os pontos originais: alguns níveis
        // têm dois quase no mesmo lugar e, com mais de 4 times, o segundo é trocado.
        private static readonly Fix ComfortableDistance = (Fix)4L;
        private static readonly Fix MinTeammateDistance = Ratio(11, 5);
        private static readonly Fix TeamReach = (Fix)8L;

        private readonly IReadOnlyList<SpawnPlatform> platforms;
        private readonly Vec2[] original;
        private readonly List<Vec2> candidates = new List<Vec2>();
        private readonly List<Vec2> tightCandidates = new List<Vec2>();

        public SpawnPlanner(IReadOnlyList<SpawnPlatform> platforms, Vec2[] originalSpawns)
        {
            this.platforms = platforms;
            original = originalSpawns;

            // Uma plataforma que anda pode sair de baixo do jogador ou mergulhar com ele antes que dê para reagir. Só
            // servem as que o próprio nível já usa, porque ali o caminho foi pensado para isso.
            var landings = new HashSet<int>();
            foreach (Vec2 spawn in originalSpawns)
            {
                landings.Add(FindLanding(spawn));
            }

            for (int i = 0; i < platforms.Count; i++)
            {
                if (platforms[i].Drifts && !landings.Contains(i))
                {
                    continue;
                }

                AddCandidatesAbove(platforms[i], candidates, DropHeight, GentleNormalY);
                AddCandidatesAbove(platforms[i], tightCandidates, DropHeight, SteepNormalY);
                AddCandidatesAbove(platforms[i], tightCandidates, SecondLayerHeight, SteepNormalY);
            }
        }

        // Os pontos originais continuam nos primeiros índices; os novos entram o mais longe possível de todos os outros.
        public Vec2[] Extend(int count)
        {
            var spawns = new Vec2[count];
            var chosen = new List<Vec2>(count);
            var missing = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if (i < original.Length && SquaredDistanceToNearest(original[i], chosen) >= ComfortableDistance * ComfortableDistance)
                {
                    spawns[i] = original[i];
                    chosen.Add(original[i]);
                }
                else
                {
                    missing.Add(i);
                }
            }

            foreach (int index in missing)
            {
                Vec2 spawn = original[index % original.Length];
                Fix distance = -Fix.One;
                FindFarther(candidates, chosen, ref spawn, ref distance);
                if (distance < ComfortableDistance * ComfortableDistance)
                {
                    FindFarther(tightCandidates, chosen, ref spawn, ref distance);
                }

                spawns[index] = spawn;
                chosen.Add(spawn);
            }

            return spawns;
        }

        // Índice da primeira plataforma na vertical abaixo do ponto, ou -1.
        private int FindLanding(Vec2 spawn)
        {
            int landing = -1;
            Fix highest = Fix.MinValue;
            for (int i = 0; i < platforms.Count; i++)
            {
                if (platforms[i].TryGetTop(spawn.x, out Vec2 top, out _) && top.y <= spawn.y && top.y > highest)
                {
                    landing = i;
                    highest = top.y;
                }
            }

            return landing;
        }

        // Ponto livre mais perto de um companheiro de time.
        public Vec2 Near(Vec2 anchor, IReadOnlyList<Vec2> occupied)
        {
            Vec2 best = anchor;
            Fix bestDistance = Fix.MaxValue;
            FindNearer(candidates, anchor, occupied, ref best, ref bestDistance);
            if (bestDistance > TeamReach * TeamReach)
            {
                FindNearer(tightCandidates, anchor, occupied, ref best, ref bestDistance);
            }

            return best;
        }

        private static void FindNearer(List<Vec2> options, Vec2 anchor, IReadOnlyList<Vec2> occupied, ref Vec2 best, ref Fix bestDistance)
        {
            foreach (Vec2 option in options)
            {
                Fix distance = Vec2.SqrMagnitude(option - anchor);
                if (distance < bestDistance && SquaredDistanceToNearest(option, occupied) >= MinTeammateDistance * MinTeammateDistance)
                {
                    best = option;
                    bestDistance = distance;
                }
            }
        }

        private static void FindFarther(List<Vec2> options, List<Vec2> chosen, ref Vec2 best, ref Fix bestDistance)
        {
            foreach (Vec2 option in options)
            {
                Fix distance = SquaredDistanceToNearest(option, chosen);
                if (distance > bestDistance)
                {
                    best = option;
                    bestDistance = distance;
                }
            }
        }

        // Percorre o contorno de cima da plataforma em passos iguais de x, a partir do centro.
        private void AddCandidatesAbove(SpawnPlatform platform, List<Vec2> target, Fix height, Fix minNormalY)
        {
            Fix reach = Fix.Abs(platform.Right.x) * platform.HalfWidth + Fix.Abs(platform.Up.x) * platform.HalfHeight + platform.Radius;
            int steps = (int)(long)Fix.Floor(reach / SampleSpacing);
            for (int i = -steps; i <= steps; i++)
            {
                if (platform.TryGetTop(platform.Center.x + SampleSpacing * (Fix)(long)i, out Vec2 surface, out Fix normalY)
                    && normalY >= minNormalY
                    && IsUsable(surface + Vec2.up * height, surface))
                {
                    target.Add(surface + Vec2.up * height);
                }
            }
        }

        private bool IsUsable(Vec2 spawn, Vec2 surface)
        {
            if (Fix.Abs(spawn.x) > MaxAbsX || spawn.y < MinY || spawn.y > MaxY)
            {
                return false;
            }

            Vec2 halfway = (spawn + surface) * Ratio(1, 2);
            foreach (SpawnPlatform platform in platforms)
            {
                // A plataforma de destino, claro, fica no caminho; dela só interessa não nascer colado numa encosta.
                bool isLanding = platform.DistanceTo(surface) < Ratio(1, 10);
                if (platform.DistanceTo(spawn) < (isLanding ? ClearanceOnTheWay : ClearanceAtSpawn)
                    || (!isLanding && platform.DistanceTo(halfway) < ClearanceOnTheWay))
                {
                    return false;
                }
            }

            return true;
        }

        private static Fix SquaredDistanceToNearest(Vec2 point, IReadOnlyList<Vec2> others)
        {
            Fix nearest = Fix.MaxValue;
            for (int i = 0; i < others.Count; i++)
            {
                nearest = Fix.Min(nearest, Vec2.SqrMagnitude(point - others[i]));
            }

            return nearest;
        }

        private static Fix Ratio(long numerator, long denominator) => (Fix)numerator / (Fix)denominator;
    }
}
