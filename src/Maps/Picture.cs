using System;
using System.Threading;
using System.Threading.Tasks;

namespace BoplMorePlayers.Maps
{
    // Cor com transparência, cada parte de 0 a 1.
    internal struct Paint
    {
        public float R;
        public float G;
        public float B;
        public float A;

        public Paint(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        // 0xRRGGBB, como em qualquer programa de desenho.
        public static Paint Hex(int rgb) => new Paint(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        public static Paint Mix(Paint from, Paint to, float amount)
        {
            amount = Curve.Clamp(amount);
            return new Paint(from.R + (to.R - from.R) * amount, from.G + (to.G - from.G) * amount, from.B + (to.B - from.B) * amount,
                from.A + (to.A - from.A) * amount);
        }

        public Paint Shade(float factor) => new Paint(R * factor, G * factor, B * factor, A);

        // Soma luz, para o que brilha.
        public Paint Glow(Paint light, float amount) => new Paint(R + light.R * amount, G + light.G * amount, B + light.B * amount, A);

        public Paint WithAlpha(float alpha) => new Paint(R, G, B, alpha);
    }

    internal static class Curve
    {
        public static float Clamp(float value) => value < 0f ? 0f : value > 1f ? 1f : value;

        // 0 antes de from, 1 depois de to, suave no meio. Com from maior que to, desce em vez de subir.
        public static float Step(float from, float to, float value)
        {
            float t = Clamp((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        public static float Mix(float from, float to, float amount) => from + (to - from) * amount;
    }

    // Desenho feito por código, no formato que a Unity lê: RGBA, da esquerda para a direita e de baixo para cima. Não usa nada da
    // Unity, para poder ser visto sem abrir o jogo e pintado fora da thread principal.
    internal sealed class Picture
    {
        public readonly int Width;
        public readonly int Height;
        public readonly byte[] Pixels;

        private Picture(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new byte[width * height * 4];
        }

        // Pede a cor de cada ponto, com x e y no meio do pixel. Usa metade dos núcleos, e com a prioridade mais baixa: o jogo está
        // rodando ao mesmo tempo.
        public static Picture Draw(int width, int height, Func<float, float, Paint> colorAt)
        {
            var picture = new Picture(width, height);
            var half = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
            Parallel.For(0, height, half, StepAside, (row, _, usual) =>
            {
                picture.DrawRow(row, colorAt);
                return usual;
            }, usual => Thread.CurrentThread.Priority = usual);

            return picture;
        }

        private void DrawRow(int row, Func<float, float, Paint> colorAt)
        {
            int index = row * Width * 4;
            for (int column = 0; column < Width; column++)
            {
                Paint color = colorAt(column + 0.5f, row + 0.5f);
                Pixels[index++] = ToByte(color.R);
                Pixels[index++] = ToByte(color.G);
                Pixels[index++] = ToByte(color.B);
                Pixels[index++] = ToByte(color.A);
            }
        }

        // As threads são emprestadas: cada uma volta à prioridade de antes quando termina.
        private static ThreadPriority StepAside()
        {
            ThreadPriority usual = Thread.CurrentThread.Priority;
            Thread.CurrentThread.Priority = ThreadPriority.Lowest;
            return usual;
        }

        private static byte ToByte(float value) => (byte)(Curve.Clamp(value) * 255f + 0.5f);
    }
}
