using System;
using System.Threading.Tasks;

namespace BoplMorePlayers.Maps
{
    // Uma textura para toda a tempestade. Duas nuvens ilustradas e uma faixa de luz para os arcos e as partículas.
    internal static class StormArt
    {
        private static readonly Paint Ink = Paint.Hex(0x160e36);
        private static readonly Paint Warm = Paint.Hex(0xffdd52);
        private static readonly Paint White = Paint.Hex(0xfffee7);

        private static readonly (int x, int y, int radius)[] Puffs =
        {
            (-89, -12, 24), (-62, 1, 34), (-32, 13, 29), (3, 13, 42),
            (46, 5, 32), (72, -3, 26), (93, -17, 18),
            (-53, -17, 27), (51, -18, 26), (0, -8, 42)
        };

        public static Task<Picture> Draw() => Task.Run(() => Picture.Draw(256, 384, (x, y) =>
        {
            if (y >= 128) return Cloud(x - 128, y >= 256 ? y - 320 : y - 192, y >= 256);
            // À esquerda, halo radial. À direita, faixa horizontal com o miolo opaco.
            float r = x < 128 ? Length(x - 64, y - 64) : Math.Abs(y - 64);
            float alpha = x < 128 ? (float)Math.Pow(Curve.Clamp(1 - r / 63), 2.4) : Curve.Step(62, 45, r);
            return new Paint(1, 1, 1, alpha);
        }));

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        private static Paint Cloud(float x, float y, bool lethal)
        {
            float edge = -100, lip = 0;
            foreach (var puff in Puffs)
            {
                float d = puff.radius - Length(x - puff.x, y - puff.y);
                if (d > edge) edge = d;
                if (d > 0 && y > puff.y && d < 7) lip = Math.Max(lip, Curve.Step(7, 1, d));
            }
            // Une os gomos laterais ao bojo sem deixar fendas embaixo.
            edge = Math.Max(edge, 31 - Length(Math.Abs(x) * .38f, y + 9));
            if (edge < -4) return Ink.WithAlpha(0);
            if (edge < 0) return Ink.WithAlpha(Curve.Step(-4, -2, edge));

            Paint rim = Paint.Hex(lethal ? 0xff6075 : 0x74efff);
            Paint body = Paint.Hex(lethal ? 0x892658 : 0x454da5);
            Paint baseColor = Paint.Hex(lethal ? 0x390e44 : 0x231649);
            Paint color = Paint.Mix(baseColor, body, Curve.Step(-16, 37, y));
            color = Paint.Mix(color, rim, .33f * lip + .33f * Curve.Step(26, 52, y));
            if (edge < 5)
                color = Paint.Mix(color, rim, Curve.Step(5, 2, edge) * (y < -12 ? .95f : .55f));

            float u = Math.Abs(x);
            // Borda acesa por baixo, iluminada pela descarga.
            float wave = Math.Min(Length(u - 52, y + 1) - 25, Length(u - 3, y - 4) - 39);
            if (wave > 0 && y < -16 && edge > 5)
                color = Paint.Mix(color, rim, .45f * Curve.Step(0, 12, wave));
            color = color.Glow(rim, .23f * Curve.Step(7, 0, Length(u - 68, y + 3) - 9) * Curve.Step(3, 8, Length(u - 68, y + 3)));

            if (lethal)
            {
                // Caveira com olhos inclinados e dentes recortados, legível mesmo sem distinguir as cores.
                float skull = Math.Max(28 - Length(x, (y - 4) * 1.06f), Math.Min(17 - u, 12 - Math.Abs(y + 17)));
                if (y < -18 && Math.Abs(u - 6) < 2) skull = -1;
                if (skull >= -3 && y < 32)
                {
                    if (skull < 0 || (Length(u - 11, y - 2) < 9 && y < .63f * u - 1) ||
                        (y < -7 && y > -14 && u < (-y - 6) * .72f)) return Ink;
                    return y < -15 ? Paint.Hex(0xffbf87) : White;
                }
            }
            else
            {
                float eye = Math.Min(19 - Length(u - 23, y - 5), .61f * u - 13 - y);
                if (eye > -3) return eye < 0 ? Ink : eye < 4 ? Warm : White;
                if (y < -16 && y > -26 && Math.Abs(y + 23 - u * .45f) < 2) return Ink;
            }
            return color;
        }
    }
}
