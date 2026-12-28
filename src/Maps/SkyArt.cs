using System;
using System.Collections.Generic;

namespace BoplMorePlayers.Maps
{
    // O céu do mapa de lava: fim de tarde vermelho, vulcões no horizonte e fumaça acesa por baixo. É desenhado nas medidas da cena,
    // com o horizonte embaixo, no mesmo lugar em que o jogo põe o dele.
    internal static class SkyArt
    {
        public const float Width = 139f;
        public const float Bottom = 2.25f;
        public const float Top = 48.35f;

        // Do horizonte para cima.
        private static readonly (float Height, Paint Color)[] gradient =
        {
            (2.25f, Paint.Hex(0xFFD070)), (4.5f, Paint.Hex(0xFFA548)), (9f, Paint.Hex(0xF4722F)), (16f, Paint.Hex(0xCB4129)),
            (24f, Paint.Hex(0x8C2A30)), (33f, Paint.Hex(0x541D35)), (48f, Paint.Hex(0x2A1430)),
        };

        private static readonly Paint haze = Paint.Hex(0xFFBE5C);
        private static readonly Paint farAir = Paint.Hex(0xD9582C);
        private static readonly Paint magmaHot = Paint.Hex(0xFFE88A);
        private static readonly Paint magma = Paint.Hex(0xFF9326);
        private static readonly Paint magmaDeep = Paint.Hex(0xD8380E);

        public static Picture Draw(float pixelsPerUnit, int seed)
        {
            int width = (int)Math.Round(Width * pixelsPerUnit);
            int height = (int)Math.Round((Top - Bottom) * pixelsPerUnit);
            float pixel = 1f / pixelsPerUnit;
            var big = new Volcano(-17.5f, 21f, 3.1f, 27f, 0.12f, seed);
            var small = new Volcano(41f, 14.5f, 1.8f, 17f, 0.42f, seed + 50);
            Cloud[] clouds = CloudsBehind(seed);
            Cloud plume = Plume(big.X, big.CraterHeight, seed + 300);
            Cloud smallPlume = Plume(small.X, small.CraterHeight, seed + 340, 0.5f);
            return Picture.Draw(width, height, (column, row) =>
            {
                float x = column * pixel - Width * 0.5f;
                float y = Bottom + row * pixel;
                float brush = Noise.Fractal(x * 0.22f, y * 0.7f, 3, seed + 400) - 0.5f;
                Paint color = Sky(x, y, brush, seed);
                foreach (Cloud cloud in clouds)
                {
                    color = cloud.Over(color, x, y, brush);
                }

                color = small.Glow(color, x, y);
                color = smallPlume.Over(color, x, y, brush);
                color = small.Over(color, x, y, pixel);
                color = big.Glow(color, x, y);
                color = plume.Over(color, x, y, brush);
                color = big.Over(color, x, y, pixel);
                color = Hills(color, x, y, pixel, seed);

                // Ar quente perto da lava. Primeiro avermelha os morros: do escuro direto para o amarelo, eles ficariam cor de terra.
                color = Paint.Mix(color, Paint.Hex(0xFF8436), Curve.Step(8.5f, 2.5f, y) * 0.65f);
                color = Paint.Mix(color, haze, Curve.Step(5.5f, 1.5f, y) * 0.95f);

                // Granulado de menos de um tom, para o degradê não aparecer em faixas.
                float grain = (Noise.Hash((int)column, (int)row, seed) - 0.5f) / 170f;
                return new Paint(color.R + grain, color.G + grain, color.B + grain);
            });
        }

        private static Paint Sky(float x, float y, float brush, int seed)
        {
            float height = y + brush * 3.2f;
            Paint color = gradient[gradient.Length - 1].Color;
            for (int i = 1; i < gradient.Length; i++)
            {
                if (height < gradient[i].Height)
                {
                    float from = gradient[i - 1].Height;
                    color = Paint.Mix(gradient[i - 1].Color, gradient[i].Color, (height - from) / (gradient[i].Height - from));
                    break;
                }
            }

            // Fiapos de nuvem compridos, em duas camadas.
            float bend = Noise.Fractal(x * 0.03f, y * 0.05f, 2, seed + 420) * 9f;
            float wisp = Noise.Fractal(x * 0.035f + bend * 0.1f, (y + bend) * 0.17f, 4, seed + 440);
            color = Paint.Mix(color, Paint.Hex(0xFF8A3E), Curve.Step(0.56f, 0.76f, wisp) * 0.34f * Curve.Step(40f, 14f, y));
            return Paint.Mix(color, Paint.Hex(0x33122B), Curve.Step(0.46f, 0.26f, wisp) * 0.4f * Curve.Step(8f, 24f, y));
        }

        // Montanhas baixas ao longe, cada fileira mais escura que a de trás.
        private static Paint Hills(Paint color, float x, float y, float pixel, int seed)
        {
            for (int row = 0; row < 2; row++)
            {
                float scale = row == 0 ? 0.13f : 0.2f;
                float ridge = 1f - Math.Abs(Noise.Fractal(x * scale + row * 31f, 0.5f, 4, seed + 500 + row) * 2f - 1f);
                float top = Bottom + (row == 0 ? 0.6f + ridge * 4.2f : -0.7f + ridge * 2.9f);
                float cover = Curve.Clamp((top - y) / pixel + 0.5f);
                if (cover > 0f)
                {
                    Paint rock = Paint.Mix(Paint.Hex(row == 0 ? 0xA83C26 : 0x6E2422), Paint.Hex(0x3A1622), Curve.Step(0f, 3f, y - Bottom) * 0.35f);
                    float facet = Noise.Smooth(x * 1.1f + (top - y) * 0.9f, y * 0.3f, seed + 520 + row);
                    color = Paint.Mix(color, rock.Shade(facet > 0.52f ? 1.12f : 0.95f), cover);
                }
            }

            return color;
        }

        private static Cloud[] CloudsBehind(int seed)
        {
            // x, base, meia largura, altura, quanto o ar a encobre
            return new[]
            {
                new Cloud(-55f, 2f, 21f, 17f, 0.32f, seed + 100),
                new Cloud(60f, 2f, 22f, 19f, 0.36f, seed + 120),
                new Cloud(17f, 1f, 14f, 8.5f, 0.5f, seed + 140),
                new Cloud(-37f, 30f, 7f, 5f, 0f, seed + 160),
                new Cloud(23f, 27f, 8.5f, 6f, 0f, seed + 180),
            };
        }

        private static Cloud Plume(float x, float crater, int seed, float size = 1f)
        {
            var puffs = new List<Puff>();
            const int Count = 60;
            for (int i = 0; i < Count; i++)
            {
                float t = i / (Count - 1f);
                float rise = t * 24f * size;
                float lean = t * t * 19f * size;
                float spread = (1.4f + t * 6.4f) * size;
                float side = Noise.Hash(i, 1, seed) * 2f - 1f;
                puffs.Add(new Puff(
                    x + lean + side * spread * 0.8f,
                    crater - 0.8f + rise + (Noise.Hash(i, 2, seed) - 0.5f) * spread,
                    (1.2f + t * 3.4f) * size * (0.65f + 0.6f * Noise.Hash(i, 3, seed)) * (1f - 0.3f * Math.Abs(side)),
                    Curve.Step(0.6f, 0f, t)));
            }

            // As mais altas ficam atrás: a fumaça nova sai na frente.
            puffs.Reverse();
            return new Cloud(puffs, 0f, seed);
        }

        private readonly struct Puff
        {
            public readonly float X;
            public readonly float Y;
            public readonly float Radius;

            // Quanto a lava a ilumina, de 0 a 1.
            public readonly float Heat;

            public Puff(float x, float y, float radius, float heat)
            {
                X = x;
                Y = y;
                Radius = radius;
                Heat = heat;
            }
        }

        // Nuvem de fumaça feita de bolas sobrepostas, da de trás para a da frente. A luz vem da lava, por baixo.
        private sealed class Cloud
        {
            private static readonly Paint top = Paint.Hex(0x3B1A30);
            private static readonly Paint body = Paint.Hex(0x6E2A35);
            private static readonly Paint belly = Paint.Hex(0xE8662C);
            private static readonly Paint fire = Paint.Hex(0xFFB04A);

            private readonly List<Puff> puffs;
            private readonly float veil;
            private readonly int seed;
            private float left = float.MaxValue;
            private float right = float.MinValue;
            private float bottom = float.MaxValue;
            private float ceiling = float.MinValue;

            public Cloud(List<Puff> puffs, float veil, int seed)
            {
                this.puffs = puffs;
                this.veil = veil;
                this.seed = seed;
                foreach (Puff puff in puffs)
                {
                    left = Math.Min(left, puff.X - puff.Radius - 1f);
                    right = Math.Max(right, puff.X + puff.Radius + 1f);
                    bottom = Math.Min(bottom, puff.Y - puff.Radius - 1f);
                    ceiling = Math.Max(ceiling, puff.Y + puff.Radius + 1f);
                }
            }

            public Cloud(float x, float baseline, float halfWidth, float height, float veil, int seed)
                : this(Heap(x, baseline, halfWidth, height, seed), veil, seed)
            {
            }

            // Bolas grandes no meio e no alto primeiro, menores para as pontas e para baixo por cima delas.
            private static List<Puff> Heap(float x, float baseline, float halfWidth, float height, int seed)
            {
                var heap = new List<Puff>();
                const int Count = 34;
                for (int i = 0; i < Count; i++)
                {
                    float t = i / (Count - 1f);
                    float side = (Noise.Hash(i, 1, seed) * 2f - 1f) * (0.4f + 0.45f * t);
                    float roof = height * (1f - (float)Math.Pow(Math.Abs(side), 1.5) * 0.85f);
                    float level = roof * (1f - t) * (0.75f + 0.25f * Noise.Hash(i, 2, seed));
                    float radius = Math.Min(halfWidth, height) * (0.44f - 0.2f * t) * (0.8f + 0.4f * Noise.Hash(i, 3, seed));
                    heap.Add(new Puff(x + side * halfWidth, baseline + Math.Max(level - radius, radius * 0.35f), radius, 0.45f * t));
                }

                return heap;
            }

            public Paint Over(Paint color, float x, float y, float brush)
            {
                if (x < left || x > right || y < bottom || y > ceiling)
                {
                    return color;
                }

                Paint behind = color;
                float cover = 0f;
                float rough = Noise.Fractal(x * 0.55f, y * 0.55f, 4, seed) - 0.5f;

                // A nuvem inteira também é clara embaixo e escura em cima: sem isso, cada bola parece solta das outras.
                float whole = (y - bottom) / (ceiling - bottom) * 2f - 1f;
                foreach (Puff puff in puffs)
                {
                    float dx = x - puff.X;
                    float dy = y - puff.Y;
                    float reach = puff.Radius + rough * Math.Min(puff.Radius * 0.7f, 1.7f);
                    float soft = 0.12f + puff.Radius * 0.14f;
                    if (dx * dx + dy * dy > (reach + soft) * (reach + soft))
                    {
                        continue;
                    }

                    float depth = reach - (float)Math.Sqrt(dx * dx + dy * dy);
                    float edge = Curve.Step(-soft, soft, depth);
                    float lift = dy / puff.Radius * 0.75f + whole * 0.45f + rough * 1.1f + brush * 0.5f;
                    Paint shade = Paint.Mix(body, top, Curve.Step(-0.15f, 0.8f, lift));
                    shade = Paint.Mix(shade, belly, Curve.Step(-0.1f, -0.9f, lift) * 0.85f);
                    shade = Paint.Mix(shade, fire, puff.Heat * Curve.Step(0.6f, -0.9f, lift));
                    color = Paint.Mix(color, shade, edge);
                    cover = Math.Max(cover, edge);
                }

                return Paint.Mix(color, behind, veil * cover);
            }
        }

        private sealed class Volcano
        {
            private const float Steepness = 1.75f;

            public readonly float X;
            public readonly float CraterHeight;

            private readonly float craterHalf;
            private readonly float footHalf;
            private readonly float veil;
            private readonly int seed;

            public Volcano(float x, float craterHeight, float craterHalf, float footHalf, float veil, int seed)
            {
                X = x;
                CraterHeight = craterHeight;
                this.craterHalf = craterHalf;
                this.footHalf = footHalf;
                this.veil = veil;
                this.seed = seed;
            }

            // Clarão da cratera no céu.
            public Paint Glow(Paint color, float x, float y)
            {
                float dx = x - X;
                float dy = (y - CraterHeight) * 0.85f;
                float distance = (float)Math.Sqrt(dx * dx + dy * dy) / craterHalf;
                return color.Glow(magma, 0.62f * (float)Math.Exp(-distance * 0.55f));
            }

            public Paint Over(Paint color, float x, float y, float pixel)
            {
                float rough = Noise.Fractal(x * 0.45f, y * 0.45f, 3, seed) - 0.5f;
                float half = HalfWidthAt(y) + rough * 1.1f;
                float across = x - X;
                float lip = CraterHeight - 1.15f + 1.15f * Curve.Clamp(across * across / (craterHalf * craterHalf)) + rough * 0.6f;
                float inside = Math.Min(half - Math.Abs(across), (lip - y) * 0.8f);
                float cover = Curve.Clamp(inside / pixel + 0.5f);
                if (cover <= 0f)
                {
                    return color;
                }

                float down = CraterHeight - y;
                float slope = across / Math.Max(half, 0.5f);

                // Sulcos que descem da cratera, em três tons chapados; o lado direito fica na sombra.
                float gully = Noise.Smooth(slope * 5.5f + rough * 1.3f, down * 0.11f, seed + 3) * 0.65f
                              + Noise.Smooth(slope * 12f + rough, down * 0.2f, seed + 4) * 0.35f;
                float tone = gully - slope * 0.22f + rough * 0.15f;
                Paint rock = Paint.Mix(Paint.Hex(0x3A1826), Paint.Hex(0x5A2630), Curve.Step(0.42f, 0.46f, tone));
                rock = Paint.Mix(rock, Paint.Hex(0x7E3634), Curve.Step(0.6f, 0.64f, tone));

                // A lava do pé ilumina a base.
                rock = Paint.Mix(rock, Paint.Hex(0xC24A28), Curve.Step(CraterHeight - Bottom, (CraterHeight - Bottom) * 0.45f, y - Bottom) * 0.1f
                                                            + Curve.Step(6f, 0f, y - Bottom) * 0.45f);

                // Beira da cratera em brasa.
                rock = Paint.Mix(rock, magma, Curve.Step(1.5f, 0.1f, lip - y) * Curve.Step(craterHalf * 1.35f, craterHalf * 0.8f, Math.Abs(across)) * 0.85f);

                float glow = 0f;
                for (int i = 0; i < 4; i++)
                {
                    float start = (i - 1.5f) * 0.42f;
                    float length = (CraterHeight - Bottom) * (0.62f + 0.45f * Noise.Hash(i, 5, seed));
                    float wander = (Noise.Smooth(down * 0.33f, i * 7f, seed + 6) - 0.5f) * 0.34f * Curve.Step(0f, 6f, down)
                                   + (Noise.Smooth(down * 1.1f, i * 7f, seed + 7) - 0.5f) * 0.07f;
                    float distance = Math.Abs(slope - start * (0.75f + down * 0.012f) - wander) * half;
                    float width = (0.2f + 0.5f * Noise.Hash(i, 8, seed) + down * 0.022f) * craterHalf / 3.1f * Curve.Step(length, length * 0.72f, down);
                    float near = distance - width;
                    glow = Math.Max(glow, Curve.Step(length * 1.1f, length * 0.6f, down) * (float)Math.Exp(-Math.Max(near, 0f) * 1.5f));
                    if (width > 0.02f && near < pixel)
                    {
                        Paint stream = Paint.Mix(magmaHot, magma, Curve.Step(width * 0.25f, width * 0.75f, distance));
                        stream = Paint.Mix(stream, magmaDeep, Curve.Step(width * 0.72f, width, distance));
                        rock = Paint.Mix(rock, stream, Curve.Clamp(-near / pixel + 0.5f));
                    }
                    else
                    {
                        rock = Paint.Mix(rock, magmaDeep, 0.6f * Curve.Step(length * 1.1f, length * 0.6f, down) * (float)Math.Exp(-Math.Max(near, 0f) * 2.2f));
                    }
                }

                return Paint.Mix(color, Paint.Mix(rock, farAir, veil), cover);
            }

            private float HalfWidthAt(float y)
            {
                float rise = Curve.Clamp((y - Bottom) / (CraterHeight - Bottom));
                return craterHalf + (footHalf - craterHalf) * (1f - (float)Math.Pow(rise, 1f / Steepness));
            }
        }
    }
}
