using System;
using UnityEngine;

namespace BoplMorePlayers.Guard
{
    internal static class ShieldArt
    {
        internal static Sprite Icon(Sprite reference) => Draw(true, 256f * reference.pixelsPerUnit / reference.rect.width);
        internal static readonly Sprite Arc = Draw(false);
        internal static readonly AudioClip Open = Effect("Abrir", .25f, 0);
        internal static readonly AudioClip Clang = Effect("Defender", .42f, 1);
        internal static readonly AudioClip Close = Effect("Recolher", .18f, 2);

        // Texturas em coordenadas de -1 a 1. O arco aponta para +X.
        private static Sprite Draw(bool icon, float pixelsPerUnit = 128)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n * n];
            Color32 ink = new Color32(12, 33, 74, 255);
            Color32 blue = new Color32(41, 146, 255, 255);
            Color32 ice = new Color32(188, 250, 255, 255);
            Color32 gold = new Color32(255, 191, 47, 255);
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = (i + .5f) / 128 - 1, y = (j + .5f) / 128 - 1;
                float u = Mathf.Abs(x);
                Color32 color;
                if (icon)
                {
                    float edge = Mathf.Min(.93f - y - .32f * u, .79f - u, y + .96f - .48f * u - 1.4f * u * u);
                    if (edge < 0) continue;
                    color = edge < .085f ? ink : edge < .18f ? gold : edge < .24f ? ink : x < 0 ? blue : ice;
                    float star = u * 1.25f + Mathf.Abs(y - .05f);
                    if (star < .42f) color = star > .31f ? ink : Color.white;
                }
                else
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float angle = Mathf.Abs(Mathf.Atan2(y, x));
                    if (angle > Mathf.PI / 3 || r > .985f || r < .57f) continue;
                    float edge = Mathf.Min(.985f - r, r - .775f, 1.0472f - angle);
                    color = r < .775f ? new Color32(96, 226, 255, (byte)(650 * (r - .57f))) :
                        edge < .025f ? ink : edge < .055f ? ice : r > .89f ? Color.white : blue;
                    if (angle > .88f && edge > .025f) color = Color.white;
                    float jewel = Mathf.Abs(x - .835f) + Mathf.Abs(y) * .7f;
                    if (jewel < .145f) color = jewel > .113f ? ink : jewel > .066f ? Color.white : gold;
                }
                pixels[j * n + i] = color;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), pixelsPerUnit);
        }

        // Ruído filtrado, um deslize curto e a ressonância metálica do impacto.
        private static AudioClip Effect(string name, float seconds, int kind)
        {
            var data = ShieldSamples.Render(seconds, kind);
            var clip = AudioClip.Create(name, data.Length, 1, ShieldSamples.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    internal static class ShieldSamples
    {
        internal const int Rate = 24000;
        internal static float[] Render(float seconds, int kind)
        {
            var data = new float[(int)(Rate * seconds)];
            var rng = new System.Random(217);
            double noise = 0;
            for (int i = 0; i < data.Length; i++)
            {
                double t = (double)i / Rate, p = t / seconds;
                noise += .45 * (rng.NextDouble() * 2 - 1 - noise);
                double wave = kind == 1
                    ? .35 * Math.Sin(2 * Math.PI * 615 * t) + .22 * Math.Sin(2 * Math.PI * 1447 * t)
                      + .14 * Math.Sin(2 * Math.PI * 2556 * t) + noise * Math.Exp(-90 * t)
                    : .44 * Math.Sin(2 * Math.PI * t * (kind == 0 ? 215 + 255 * p : 470 - 190 * p)) + .56 * noise;
                data[i] = (float)(wave * Math.Min(1, 1200 * t) * Math.Pow(1 - p, kind == 1 ? 4 : 2) * .74);
            }
            return data;
        }
    }
}
