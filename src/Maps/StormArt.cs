using System;
using System.Collections.Generic;
using System.Linq;

namespace BoplMorePlayers.Maps
{
    // Os desenhos da tempestade. A faixa de nuvens segue as do céu do jogo: poucas bolas grandes, sem contorno, claras em cima e mais
    // escuras embaixo, com a tinta falhando na beira. Ela se repete para os lados sem emenda.
    internal static class StormArt
    {
        // Em unidades do jogo. A tela tem 60 de altura e 107 de largura.
        public const float Width = 102.4f;
        public const float Height = 12.8f;

        // Quantos pontos de ruído cabem na largura: tem de ser inteiro, para o fim emendar no começo.
        private const int Period = 64;

        private static readonly Paint light = Paint.Hex(0x8DA0C4);
        private static readonly Paint middle = Paint.Hex(0x7185AD);
        private static readonly Paint dark = Paint.Hex(0x53668F);

        // Um clarão redondo e uma faixa macia, para os efeitos feitos de traços.
        public static Picture Beam()
        {
            return Picture.Draw(256, 128, (x, y) =>
            {
                float across = Math.Abs(y - 64f);
                if (x >= 128f)
                {
                    return new Paint(1f, 1f, 1f, Curve.Step(62f, 45f, across));
                }

                float distance = (float)Math.Sqrt((x - 64f) * (x - 64f) + across * across);
                return new Paint(1f, 1f, 1f, (float)Math.Pow(Curve.Clamp(1f - distance / 63f), 2.4));
            });
        }

        public static Picture Clouds(float pixelsPerUnit, int seed)
        {
            Ball[] balls = Heap(seed);
            return Draw(pixelsPerUnit, (x, y) => At(balls, x, y, seed).Color);
        }

        // Por onde passa a luz de um raio dentro da nuvem: ela vaza pela beira das bolas, onde a nuvem é fina.
        public static Picture Glow(float pixelsPerUnit, int seed)
        {
            Ball[] balls = Heap(seed);
            return Draw(pixelsPerUnit, (x, y) => new Paint(1f, 1f, 1f, At(balls, x, y, seed).Thin));
        }

        private static Picture Draw(float pixelsPerUnit, Func<float, float, Paint> colorAt)
        {
            float pixel = 1f / pixelsPerUnit;
            return Picture.Draw((int)Math.Round(Width * pixelsPerUnit), (int)Math.Round(Height * pixelsPerUnit), (x, y) => colorAt(x * pixel, y * pixel));
        }

        private readonly struct Ball
        {
            public readonly float X;
            public readonly float Y;
            public readonly float Radius;
            public readonly int Seed;

            public Ball(float x, float y, float radius, int seed)
            {
                X = x;
                Y = y;
                Radius = radius;
                Seed = seed;
            }

            // A mais perto entre a bola e as cópias dela dos dois lados.
            public float From(float x)
            {
                float across = x - X;
                return across - Width * (float)Math.Round(across / Width);
            }
        }

        // De trás para a frente: uma fila lá em cima, que enche a nuvem, e na frente dela a que faz o contorno de baixo.
        private static Ball[] Heap(int seed)
        {
            var heap = new List<Ball>();
            Row(6.6f, 0.8f, 4.2f, 0.8f, seed);
            Row(4.5f, 1.4f, 3.3f, 1.1f, seed + 1);
            return heap.ToArray();

            // Cada bola encosta na vizinha: a distância segue o tamanho das duas, e a fila se ajeita até fechar a largura.
            void Row(float bottom, float sway, float radius, float change, int luck)
            {
                const float Apart = 0.68f;
                var sizes = new List<float>();
                float length = 0f;
                while (length < Width)
                {
                    float size = radius + (Noise.Hash(sizes.Count, 2, luck) * 2f - 1f) * change;
                    sizes.Add(size);
                    length += size * Apart * 2f;
                }

                var row = new List<Ball>();
                float x = 0f;
                for (int i = 0; i < sizes.Count; i++)
                {
                    float half = sizes[i] * Apart * Width / length;
                    row.Add(new Ball(x + half, bottom + (Noise.Hash(i, 3, luck) * 2f - 1f) * sway + sizes[i], sizes[i], luck * 100 + i));
                    x += half * 2f;
                }

                heap.AddRange(row.OrderBy(ball => ball.Radius + Noise.Hash(ball.Seed, 4, luck)));
            }
        }

        private static (Paint Color, float Thin) At(Ball[] balls, float x, float y, int seed)
        {
            const float Cell = Period / Width;
            float rough = Noise.Fractal(x * Cell * 2f, y * Cell * 2f, 4, seed, Period * 2) - 0.5f;
            float brush = Noise.Fractal(x * Cell * 0.5f, y * Cell * 1.5f, 3, seed + 7, Period / 2) - 0.5f;

            // Lá em cima é tudo nuvem.
            Paint color = middle.WithAlpha(Curve.Step(6.3f, 7f, y + rough * 2f));
            float thin = color.A * 0.25f;
            foreach (Ball ball in balls)
            {
                float across = ball.From(x);
                float up = y - ball.Y;
                float reach = ball.Radius * 1.12f + 0.7f;
                if (across * across + up * up > reach * reach)
                {
                    continue;
                }

                // Uma pincelada rala e torta por baixo, que sobra de um lado da bola.
                float turn = Noise.Hash(ball.Seed, 5, seed) * 6.2832f;
                float aside = across - (float)Math.Cos(turn) * 0.3f;
                float above = up - (float)Math.Sin(turn) * 0.3f;
                float loose = ball.Radius * 1.05f + rough * 1.1f - (float)Math.Sqrt(aside * aside + above * above);
                float depth = ball.Radius + rough * 0.5f - (float)Math.Sqrt(across * across + up * up);
                float body = Curve.Step(-0.08f, 0.14f, depth);
                float cover = Math.Max(body, Curve.Step(-0.04f, 0.1f, loose) * 0.42f);
                if (cover <= 0f)
                {
                    continue;
                }

                float lift = up / ball.Radius + brush * 0.8f + rough * 0.2f;
                Paint shade = Paint.Mix(middle, light, Curve.Step(-0.15f, 0.7f, lift));
                shade = Paint.Mix(shade, dark, Curve.Step(0f, -0.95f, lift));
                color = Over(color, shade, cover);
                float edge = Curve.Step(ball.Radius * 0.75f, 0f, depth) * (0.65f - 0.35f * up / ball.Radius);
                thin = Curve.Mix(thin, edge, body);
            }

            return (color, thin * color.A);
        }

        // Tinta sobre tinta, também onde ainda não há nenhuma.
        private static Paint Over(Paint under, Paint paint, float cover)
        {
            float alpha = cover + under.A * (1f - cover);
            float share = cover / alpha;
            return new Paint(Curve.Mix(under.R, paint.R, share), Curve.Mix(under.G, paint.G, share), Curve.Mix(under.B, paint.B, share), alpha);
        }
    }
}
