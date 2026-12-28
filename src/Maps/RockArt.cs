using System;

namespace BoplMorePlayers.Maps
{
    // Desenha uma plataforma de pedra vulcânica em corte: casca escura por fora e, por dentro, pedras com magma nas frestas.
    // As medidas são as da física (metade da largura, metade da altura e raio dos cantos), então o desenho bate com o chão.
    internal static class RockArt
    {
        // Sobra em volta da pedra, para o contorno não ser cortado.
        public const float Margin = 0.5f;

        private const float Outline = 0.13f;
        private const float StoneSize = 3.1f;

        private static readonly Paint ink = Paint.Hex(0x120A0E);
        private static readonly Paint crust = Paint.Hex(0x54464E);
        private static readonly Paint crustLight = Paint.Hex(0x9C8890);
        private static readonly Paint crustDark = Paint.Hex(0x33282F);
        private static readonly Paint[] stones =
        {
            Paint.Hex(0x4A3034), Paint.Hex(0x3C2B33), Paint.Hex(0x5C3A36), Paint.Hex(0x44303C), Paint.Hex(0x352830), Paint.Hex(0x513232),
        };

        private static readonly Paint magmaHot = Paint.Hex(0xFFD05A);
        private static readonly Paint magma = Paint.Hex(0xFF7414);
        private static readonly Paint magmaDeep = Paint.Hex(0xD6300E);

        public static Picture Draw(float halfWidth, float halfHeight, float radius, float pixelsPerUnit, int seed)
        {
            float reachX = halfWidth + radius + Margin;
            float reachY = halfHeight + radius + Margin;
            int width = (int)Math.Ceiling(reachX * 2f * pixelsPerUnit);
            int height = (int)Math.Ceiling(reachY * 2f * pixelsPerUnit);
            float pixel = 1f / pixelsPerUnit;
            var rock = new Rock(halfWidth, halfHeight, radius, seed);
            return Picture.Draw(width, height, (column, row) => rock.ColorAt(column * pixel - width * pixel * 0.5f, row * pixel - height * pixel * 0.5f, pixel));
        }

        private sealed class Rock
        {
            private readonly float halfWidth;
            private readonly float halfHeight;
            private readonly float radius;
            private readonly float perimeter;
            private readonly int seed;
            private readonly int chips;

            public Rock(float halfWidth, float halfHeight, float radius, int seed)
            {
                this.halfWidth = halfWidth;
                this.halfHeight = halfHeight;
                this.radius = radius;
                this.seed = seed;
                perimeter = 4f * (halfWidth + halfHeight) + 2f * (float)Math.PI * radius;
                chips = Math.Max(6, (int)Math.Round(perimeter / 1.3f));
            }

            public Paint ColorAt(float x, float y, float pixel)
            {
                float depth = Depth(x, y, out float along, out float normalY);
                float alpha = Curve.Clamp(depth / pixel + 0.5f);
                if (alpha <= 0f)
                {
                    return ink.WithAlpha(0f);
                }

                // Quanto mais fundo, mais quente: a casca já esfriou.
                float bend = Noise.Fractal(x * 0.55f + 40f, y * 0.55f, 2, seed) - 0.5f;
                float bendY = Noise.Fractal(x * 0.55f, y * 0.55f + 70f, 2, seed + 7) - 0.5f;
                float shell = ShellThickness(along, normalY);
                float inside = depth - shell;
                Paint color = inside < 0f ? Shell(x, y, depth, normalY, bend, bendY, pixel) : Core(x, y, inside, bend, bendY, pixel);

                // Contorno por fora e na beira de dentro da casca.
                color = Paint.Mix(color, ink, Curve.Step(0.075f + pixel, 0.075f - pixel * 0.5f, Math.Abs(inside)));
                color = Paint.Mix(color, ink, Curve.Step(Outline + pixel, Outline, depth));
                return color.WithAlpha(alpha);
            }

            private Paint Shell(float x, float y, float depth, float normalY, float bend, float bendY, float pixel)
            {
                Stone chip = Stone.At(x + bend * 1.2f, y + bendY * 1.2f, 1.45f, 0.18f, seed + 30);
                Paint color = Paint.Mix(crustDark, crust, 0.35f + 0.65f * chip.Luck);

                // Cada lasca clareia para cima e escurece para baixo, como se a luz viesse do céu.
                color = color.Shade(1f + Curve.Clamp(chip.Y * 0.35f + 0.1f) * 0.45f - Curve.Clamp(-chip.Y * 0.35f) * 0.3f);
                color = Paint.Mix(color, crustDark.Shade(0.6f), Curve.Step(0.075f, 0.02f, chip.Edge) * 0.8f);

                // Fio de luz logo abaixo do contorno, na parte virada para cima: é ele que mostra onde se pisa.
                float rim = Curve.Step(0.42f, 0.26f, depth) * Curve.Step(0.05f, 0.75f, normalY);
                color = Paint.Mix(color, crustLight, rim * 0.95f);
                float under = Curve.Step(0.5f, 0.15f, depth) * Curve.Step(-0.1f, -0.8f, normalY);
                return Paint.Mix(color, magmaDeep, under * 0.55f);
            }

            private Paint Core(float x, float y, float inside, float bend, float bendY, float pixel)
            {
                Stone stone = Stone.At(x + bend * 1.8f, y + bendY * 1.8f, StoneSize, 0.22f, seed + 60);
                float heat = Curve.Step(-0.2f, 1.3f, inside);
                float gapWidth = 0.07f + 0.075f * heat;

                Paint color = stones[(int)(stone.Luck * stones.Length) % stones.Length];
                float grain = Noise.Fractal(x * 1.7f, y * 1.7f, 3, seed + 90);
                color = color.Shade(0.82f + 0.36f * Band(grain, 4));
                color = color.Shade(1f + Curve.Clamp(stone.Y * 0.4f) * 0.35f);

                // Luz do magma batendo na beira das pedras, e o contorno delas.
                float near = stone.Edge - gapWidth;
                color = Paint.Mix(color, magmaDeep, Curve.Step(0.75f, 0.05f, near) * 0.62f * heat);
                color = Paint.Mix(color, ink, Curve.Step(0.1f + pixel, 0.1f, near) * (1f - 0.35f * heat));

                float flow = Curve.Step(pixel, -pixel, near);
                float center = Curve.Step(gapWidth, gapWidth * 0.35f, stone.Edge);
                Paint lava = Paint.Mix(Paint.Mix(magmaDeep, magma, 0.35f + 0.65f * heat), magmaHot, center * heat);
                color = Paint.Mix(color, Paint.Mix(ink, lava, 0.15f + 0.85f * heat), flow);

                // Sombra que a casca faz sobre o miolo.
                return Paint.Mix(color, ink, Curve.Step(0.55f, 0f, inside) * 0.45f);
            }

            // Lascas de tamanhos diferentes; mais grossa em cima, onde a pedra pega mais ar, e mais fina embaixo.
            private float ShellThickness(float along, float normalY)
            {
                float position = along / perimeter * chips;
                int chip = Noise.Floor(position);
                float corner = 0.2f + 0.6f * Noise.Hash(Noise.Wrap(chip, chips), 5, seed);
                float t = position - chip;
                float from = ChipDepth(chip);
                float to = ChipDepth(chip + 1);
                float tip = ChipDepth(chip + 500) + 0.12f;
                float depth = t < corner ? Curve.Mix(from, tip, t / corner) : Curve.Mix(tip, to, (t - corner) / (1f - corner));
                float limit = Math.Min(radius * 0.62f, 2.6f);
                return Math.Min(depth * (1f + 0.28f * normalY) * Math.Min(1f, radius / 3.2f), limit);
            }

            private float ChipDepth(int chip) => 0.6f + 0.75f * Noise.Hash(Noise.Wrap(chip, chips) + (chip >= 500 ? 500 : 0), 9, seed);

            // Distância até a borda (positiva por dentro), posição ao longo do contorno e o quanto a borda dali olha para cima.
            private float Depth(float x, float y, out float along, out float normalY)
            {
                float coreX = Math.Max(-halfWidth, Math.Min(halfWidth, x));
                float coreY = Math.Max(-halfHeight, Math.Min(halfHeight, y));
                float outX = x - coreX;
                float outY = y - coreY;
                float length = (float)Math.Sqrt(outX * outX + outY * outY);
                if (length < 0.0001f)
                {
                    float toSide = halfWidth - Math.Abs(x);
                    float toTop = halfHeight - Math.Abs(y);
                    bool side = toSide < toTop;
                    normalY = side ? 0f : Math.Sign(y);
                    along = side ? (x > 0f ? 1f : 3f) * perimeter * 0.25f + y : (y > 0f ? 0f : 2f) * perimeter * 0.25f + x;
                    along = (along + perimeter) % perimeter;
                    return radius + Math.Min(toSide, toTop);
                }

                normalY = outY / length;
                float angle = (float)Math.Atan2(outX, outY);
                float quarter = (float)Math.PI * 0.5f;

                // A partir do meio do topo, no sentido do relógio.
                if (angle >= 0f && angle <= quarter)
                {
                    along = coreX + angle * radius + (halfHeight - coreY);
                }
                else if (angle > quarter)
                {
                    along = halfWidth + angle * radius + 2f * halfHeight + (halfWidth - coreX);
                }
                else if (angle < -quarter)
                {
                    along = 3f * halfWidth + 2f * halfHeight + (angle + 2f * (float)Math.PI) * radius + (coreY + halfHeight) - (halfWidth + coreX);
                }
                else
                {
                    along = 3f * halfWidth + 2f * halfHeight + (angle + 2f * (float)Math.PI) * radius + (coreY + halfHeight) + (coreX + halfWidth);
                }

                along = (along % perimeter + perimeter) % perimeter;
                return radius - length;
            }
        }

        private static float Band(float value, int steps) => (float)Math.Floor(Curve.Clamp(value) * steps) / (steps - 1);
    }
}
