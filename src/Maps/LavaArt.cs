using System;

namespace BoplMorePlayers.Maps
{
    // As duas camadas do mar de lava, vistas de cima: a lava derretida e a crosta rachada que boia nela. Emendam em todos os lados,
    // para o jogo repetir o desenho até o horizonte (LavaSea).
    internal static class LavaArt
    {
        // Quantas placas de crosta cabem em cada lado do desenho.
        public const int Plates = 10;

        // Medidas do brilho das pedras, em unidades da cena: a linha da lava fica ShoreDepth acima da beira de baixo do desenho.
        public const float ShoreDetail = 32f;
        public const float ShoreWidth = 16f;
        public const float ShoreHeight = 3.75f;
        public const float ShoreDepth = 1f;
        public const float ShoreEnd = 1.25f;

        private const int Size = 1024;

        private static readonly Paint white = Paint.Hex(0xFFF3B0);
        private static readonly Paint yellow = Paint.Hex(0xFFC93E);
        private static readonly Paint orange = Paint.Hex(0xFF8418);
        private static readonly Paint red = Paint.Hex(0xE2440C);

        public static Picture DrawMolten(int seed)
        {
            return Picture.Draw(Size, Size, (column, row) =>
            {
                float x = column / Size * Plates;
                float y = row / Size * Plates;

                // Fios de lava mais quente, entortados por outro ruído para parecerem correnteza.
                float bendX = Noise.Fractal(x * 0.8f, y * 0.8f, 3, seed, 8) - 0.5f;
                float bendY = Noise.Fractal(x * 0.8f, y * 0.8f, 3, seed + 20, 8) - 0.5f;
                float flow = Noise.Fractal(x + bendX * 2.2f, y + bendY * 2.2f, 4, seed + 40, Plates);
                float thread = 1f - Math.Abs(flow * 2f - 1f);
                Paint color = Paint.Mix(red, orange, Curve.Step(0.45f, 0.75f, thread));
                color = Paint.Mix(color, yellow, Curve.Step(0.72f, 0.92f, thread));
                return Paint.Mix(color, white, Curve.Step(0.92f, 1f, thread) * 0.8f);
            });
        }

        public static Picture DrawCrust(int seed)
        {
            return Picture.Draw(Size, Size, (column, row) =>
            {
                float x = column / Size * Plates;
                float y = row / Size * Plates;
                float bendX = Noise.Fractal(x * 1.6f, y * 1.6f, 3, seed, 16) - 0.5f;
                float bendY = Noise.Fractal(x * 1.6f, y * 1.6f, 3, seed + 20, 16) - 0.5f;
                Stone plate = Stone.At(x + bendX * 0.55f, y + bendY * 0.55f, 1f, 0.2f, seed + 40, Plates);

                // Onde a lava está mais quente, as placas encolhem e algumas já derreteram.
                float heat = Noise.Smooth(x * 0.5f, y * 0.5f, seed + 60, Plates / 2);
                float gap = 0.035f + 0.13f * Curve.Step(0.35f, 0.9f, heat) + (plate.Luck > 0.86f ? 0.3f : 0f);
                float inside = plate.Edge - gap;

                float grain = Noise.Fractal(x * 3.2f + bendX, y * 3.2f + bendY, 4, seed + 80, 32);
                Paint color = Paint.Mix(Paint.Hex(0x2A1116), Paint.Hex(0x4E2320), Curve.Step(0.3f, 0.7f, grain));
                color = color.Shade(0.8f + 0.45f * plate.Luck);

                // Fendas finas que ainda brilham no meio da placa.
                float vein = Math.Abs(Noise.Fractal(x * 1.6f + bendX * 1.4f, y * 1.6f + bendY * 1.4f, 3, seed + 100, 16) * 2f - 1f);
                color = Paint.Mix(color, red, Curve.Step(0.075f, 0.01f, vein) * 0.75f * heat);

                // A beira está em brasa.
                color = Paint.Mix(color, Paint.Hex(0x8E2410), Curve.Step(0.16f, 0.02f, inside) * 0.85f);
                color = Paint.Mix(color, red, Curve.Step(0.055f, 0f, inside) * 0.9f);
                return color.WithAlpha(Curve.Step(-0.012f, 0.014f, inside));
            });
        }

        // O brilho no pé de uma pedra que encosta na lava, visto de lado: um fio quase branco na linha da lava e o clarão que sobe pela
        // pedra. O meio emenda, para servir em qualquer largura; as pontas somem.
        public static Picture DrawShore(int seed)
        {
            const float Middle = ShoreWidth - ShoreEnd * 2f;
            return Picture.Draw((int)(ShoreWidth * ShoreDetail), (int)(ShoreHeight * ShoreDetail), (column, row) =>
            {
                float x = column / ShoreDetail;
                float y = row / ShoreDetail - ShoreDepth;
                float along = (x - ShoreEnd) / Middle;
                float end = Curve.Step(0f, ShoreEnd, Math.Min(x, ShoreWidth - x));
                float tongue = Noise.Fractal(along * 10f, y * 0.3f, 3, seed, 10);

                float light = y > 0f ? (float)Math.Exp(-y / (0.35f + 1.1f * tongue)) : (float)Math.Exp(y / 0.4f);
                light *= Curve.Step(ShoreHeight - ShoreDepth, 1f, y) * Curve.Step(-ShoreDepth, -0.3f, y);
                Paint color = Paint.Mix(red, orange, Curve.Step(0.1f, 0.6f, light)).WithAlpha(light * 0.8f * end);

                float wave = (Noise.Fractal(along * 14f, 3.5f, 3, seed + 30, 14) - 0.5f) * 0.3f;
                float half = (0.07f + 0.2f * Noise.Fractal(along * 18f, 7.5f, 2, seed + 60, 18)) * end;
                float thread = Curve.Step(half + 0.09f, half * 0.4f, Math.Abs(y - wave));
                return Paint.Mix(color, Paint.Mix(yellow, white, thread), thread * end);
            });
        }

        // Uma fagulha: um ponto claro com um halo.
        public static Picture DrawSpark()
        {
            const int SparkSize = 32;
            return Picture.Draw(SparkSize, SparkSize, (column, row) =>
            {
                float dx = column * 2f / SparkSize - 1f;
                float dy = row * 2f / SparkSize - 1f;
                float distance = (float)Math.Sqrt(dx * dx + dy * dy);
                float light = Curve.Step(0.42f, 0.2f, distance) + 0.45f * Curve.Step(1f, 0f, distance);
                return new Paint(1f, 1f, 1f, light);
            });
        }

        // Um tufo de vapor: macio até a beira, sem o miolo aceso da fagulha.
        public static Picture DrawPuff()
        {
            const int PuffSize = 64;
            return Picture.Draw(PuffSize, PuffSize, (column, row) =>
            {
                float dx = column * 2f / PuffSize - 1f;
                float dy = row * 2f / PuffSize - 1f;
                float light = Curve.Step(1f, 0.1f, (float)Math.Sqrt(dx * dx + dy * dy));
                return new Paint(1f, 1f, 1f, light);
            });
        }
    }
}
