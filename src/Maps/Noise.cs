using System;

namespace BoplMorePlayers.Maps
{
    // Acaso que se repete: o mesmo ponto e a mesma semente dão sempre o mesmo valor, de 0 a 1.
    internal static class Noise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint hash = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                hash ^= hash >> 16;
                hash *= 2246822519u;
                hash ^= hash >> 13;
                return (hash & 0xFFFFFF) / 16777216f;
            }
        }

        // Muda devagar de um ponto para o vizinho. Com period, o desenho recomeça a cada tantas unidades, para os lados e para cima, e
        // emenda sem costura.
        public static float Smooth(float x, float y, int seed, int period = 0)
        {
            int cellX = Floor(x);
            int cellY = Floor(y);
            float fx = Ease(x - cellX);
            float fy = Ease(y - cellY);
            int left = Wrap(cellX, period);
            int right = Wrap(cellX + 1, period);
            int bottomRow = Wrap(cellY, period);
            int topRow = Wrap(cellY + 1, period);
            float bottom = Curve.Mix(Hash(left, bottomRow, seed), Hash(right, bottomRow, seed), fx);
            float top = Curve.Mix(Hash(left, topRow, seed), Hash(right, topRow, seed), fx);
            return Curve.Mix(bottom, top, fy);
        }

        // Várias camadas de Smooth, cada uma com o dobro do detalhe e metade da força.
        public static float Fractal(float x, float y, int layers, int seed, int period = 0)
        {
            float total = 0f;
            float weight = 1f;
            float sum = 0f;
            for (int i = 0; i < layers; i++)
            {
                total += Smooth(x, y, seed + i * 101, period) * weight;
                sum += weight;
                weight *= 0.5f;
                x *= 2f;
                y *= 2f;
                period *= 2;
            }

            return total / sum;
        }

        public static int Floor(float value) => (int)Math.Floor(value);

        public static int Wrap(int value, int period) => period == 0 ? value : (value % period + period) % period;

        private static float Ease(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    // Pedras irregulares encaixadas umas nas outras (diagrama de Voronoi).
    internal readonly struct Stone
    {
        // Distância até o meio da fresta mais próxima; 0 = na fresta.
        public readonly float Edge;

        // Do centro da pedra até o ponto.
        public readonly float X;
        public readonly float Y;

        // Sorteio desta pedra, de 0 a 1.
        public readonly float Luck;

        private Stone(float edge, float x, float y, float luck)
        {
            Edge = edge;
            X = x;
            Y = y;
            Luck = luck;
        }

        // size: tamanho médio das pedras. roundness: quanto os cantos são gastos. As medidas voltam na mesma unidade de x e y.
        public static Stone At(float x, float y, float size, float roundness, int seed, int period = 0)
        {
            x /= size;
            y /= size;
            int cellX = Noise.Floor(x);
            int cellY = Noise.Floor(y);
            float fx = x - cellX;
            float fy = y - cellY;

            float nearest = float.MaxValue;
            int nearestX = 0;
            int nearestY = 0;
            float towardX = 0f;
            float towardY = 0f;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    float px = i + Center(cellX + i, cellY + j, seed, period) - fx;
                    float py = j + Center(cellX + i, cellY + j, seed + 1, period) - fy;
                    float distance = px * px + py * py;
                    if (distance < nearest)
                    {
                        nearest = distance;
                        nearestX = i;
                        nearestY = j;
                        towardX = px;
                        towardY = py;
                    }
                }
            }

            float edge = 8f;
            for (int j = nearestY - 2; j <= nearestY + 2; j++)
            {
                for (int i = nearestX - 2; i <= nearestX + 2; i++)
                {
                    float px = i + Center(cellX + i, cellY + j, seed, period) - fx;
                    float py = j + Center(cellX + i, cellY + j, seed + 1, period) - fy;
                    float dx = px - towardX;
                    float dy = py - towardY;
                    float length = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (length < 0.0001f)
                    {
                        continue;
                    }

                    float border = ((towardX + px) * dx + (towardY + py) * dy) * 0.5f / length;
                    edge = SoftMin(edge, border, roundness);
                }
            }

            float luck = Noise.Hash(Noise.Wrap(cellX + nearestX, period), Noise.Wrap(cellY + nearestY, period), seed + 2);
            return new Stone(Math.Max(edge, 0f) * size, -towardX * size, -towardY * size, luck);
        }

        // O centro de cada pedra fica longe da beira do quadrado dela, para nenhuma sair fina demais.
        private static float Center(int cellX, int cellY, int seed, int period)
        {
            return 0.12f + 0.76f * Noise.Hash(Noise.Wrap(cellX, period), Noise.Wrap(cellY, period), seed);
        }

        private static float SoftMin(float a, float b, float softness)
        {
            float h = Math.Max(softness - Math.Abs(a - b), 0f) / softness;
            return Math.Min(a, b) - h * h * softness * 0.25f;
        }
    }
}
