using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Só apresentação. Os traços variam com o passo da simulação, sem consumir os sorteios da partida.
    internal sealed class StormLook
    {
        private const int Lifetime = 58;
        private const float Lift = 5.6f;
        private static readonly Color Ink = new Color(.12f, .055f, .23f);
        private static readonly Color Cyan = new Color(.18f, .96f, 1f);
        private static readonly Color Pink = new Color(1f, .15f, .39f);
        private static readonly Color Gold = new Color(1f, .88f, .25f);
        private static readonly Color Violet = new Color(.36f, .17f, .94f);
        private readonly StormCanvas canvas = new StormCanvas();
        private readonly List<FlashInfo> flashes = new List<FlashInfo>();
        private readonly Vector2[] trunk = new Vector2[64];
        private Transform root;
        private Camera view;
        private int time;
        private readonly StormSounds sounds = new StormSounds();
        private StormClock closest;
        private bool heavy;
        private bool thunder;

        private struct FlashInfo
        {
            public int Tick;
            public float X;
            public float Height;
            public float End;
            public bool Absorbed;
            public bool Lethal;
        }

        public bool HasFlashes => flashes.Count > 0;

        public void Flash(int tick, Fix x, Fix height, Fix end, bool absorbed, bool lethal)
        {
            flashes.Add(new FlashInfo
            {
                Tick = tick, X = (float)x, Height = (float)height, End = (float)end,
                Absorbed = absorbed, Lethal = lethal
            });
            thunder = true;
            heavy |= lethal;
        }

        public void Begin(Transform parent, int tick)
        {
            root = parent;
            time = tick;
            canvas.Clear();
            closest = null;
        }

        public void End(bool finished)
        {
            sounds.Update(root, closest, thunder, heavy, finished);
            if (thunder && view != null && view.transform.parent != null &&
                view.transform.parent.TryGetComponent(out ShakableCamera camera))
                camera.AddTrauma(heavy ? .27f : .14f);
            thunder = heavy = false;
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var flash = flashes[i];
                int age = time - flash.Tick;
                if (age >= Lifetime) flashes.RemoveAt(i);
                else Bolt(flash, age);
            }
            canvas.Show(root);
        }

        private static Color Alpha(Color c, float opacity) => new Color(c.r, c.g, c.b, Mathf.Clamp01(opacity));
        private static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        private void Star(Vector2 center, float size, Color color)
        {
            Vector2 up = Vector2.up * size;
            Vector2 side = Vector2.right * (.65f * size);
            canvas.Stroke(center, center + up, size * .44f, color, 0);
            canvas.Stroke(center, center - up, size * .44f, color, 0);
            canvas.Stroke(center, center + side, size * .36f, color, 0);
            canvas.Stroke(center, center - side, size * .36f, color, 0);
        }

        public void Cloud(Fix aim, Fix height, bool invisible, StormClock clock)
        {
            if (closest == null || clock.TicksLeft < closest.TicksLeft ||
                (clock.TicksLeft == closest.TicksLeft && clock.NextIsLethal)) closest = clock;
            bool lethal = clock.NextIsLethal;
            Color charge = lethal ? Pink : Cyan;
            Color spark = lethal ? Color.white : Gold;
            float x = (float)aim;
            if (invisible && !clock.Locked) x = Mathf.Round(x / 6f) * 6f;
            float y = invisible ? Mathf.Ceil((float)height / 5f) * 5f : (float)height;
            float t = clock.TicksLeft / (float)StormClock.Second;
            float pulse = Mathf.Sin(t * (clock.Locked ? 23f : 9f));
            float width = (clock.Locked ? 9f : 8f) + .25f * pulse;
            float entry = Mathf.SmoothStep(0, 1, (4 - t) * 5f);
            // No teto, o aviso passa para baixo do personagem. A câmera nunca decide a colisão.
            if (view == null) view = Camera.main;
            float top = view == null ? (float)SceneBounds.Camera_YMax :
                view.ViewportToWorldPoint(new Vector3(.5f, 1, -view.transform.position.z)).y;
            float sideY = top - y < 7.1f ? -1f : 1f;
            float cloudY = Mathf.Min(y + sideY * (Lift + .14f * pulse), top - 2.65f);
            var center = new Vector2(x, cloudY);
            if (clock.Locked)
            {
                Vector2 focus = new Vector2(x, y);
                canvas.Stroke(focus - Vector2.up * 10, focus + Vector2.up * 3.2f, 2f, Alpha(charge, .45f), 1, true);
                for (int i = 0; i < 6; i++)
                {
                    Vector2 p = focus - Vector2.up * (1.9f + i * 1.55f + t * 1.55f);
                    canvas.Stroke(p, p - Vector2.up * .85f, .19f, Alpha(spark, 1 - i * .15f), .25f);
                }

                // As marcas convergem para a largura da descarga.
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector2 tip = focus + new Vector2(sign * (1f + t * t), 0);
                    for (int j = -1; j <= 1; j += 2)
                        Arc(tip, tip + new Vector2(sign * .85f, j * .88f), .24f, spark);
                }
            }
            canvas.Glow(center, width * 1.9f, width, Alpha(charge, .66f));
            canvas.Cloud(center, width * (.68f + .32f * entry), lethal);

            // Pequenas cargas convergem para as bordas da nuvem.
            for (int i = 0; i < 9; i++)
            {
                float phase = Mathf.Repeat(t * .9f + i * .37f, 1f);
                var dir = Direction(i * 2.4f + phase * .9f);
                dir.y *= .43f;
                var p = center + dir * (width * .45f + phase * 3f);
                float size = Mathf.Sin(phase * Mathf.PI) * (clock.Sparks ? .47f : .31f);
                canvas.Glow(p, size * 5, size * 5, charge);
                Star(p, size, Color.white);
            }

            if (clock.Sparks)
            {
                float light = Mathf.Pow(Mathf.Max(0, Mathf.Cos(t * 18f)), 5);
                canvas.Glow(center - Vector2.up * .75f, width, 4f, Alpha(charge, .55f * light));
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var origin = center + new Vector2(sign * 2.35f, -.75f);
                    var elbow = origin + new Vector2(sign * 1.15f, -1.35f + .26f * pulse);
                    var bend = elbow - Vector2.right * (sign * .78f);
                    var end = origin + new Vector2(sign * (1.6f + pulse * .4f), -2.6f);
                    canvas.Glow(elbow, 3.1f, 3.1f, charge);
                    Arc(origin, elbow, .28f, spark);
                    Arc(elbow, bend, .23f, spark);
                    Arc(bend, end, .18f, spark);
                    Star(center + new Vector2(sign * (4.6f + .3f * pulse), .5f + sign * pulse), .55f, spark);
                }
            }
        }

        private void Arc(Vector2 a, Vector2 b, float width, Color color)
        {
            canvas.Stroke(a, b, width * 2.1f, Ink, .76f);
            canvas.Stroke(a, b, width, color, .7f);
        }

        private void Bolt(FlashInfo f, int age)
        {
            int seed = f.Tick + Mathf.RoundToInt(f.X * 37);
            Color charge = f.Lethal ? Pink : Cyan;
            Color edge = f.Lethal ? new Color(.72f, .04f, .47f) : Violet;
            var hit = new Vector2(f.X, f.End);
            var source = new Vector2(f.X, Mathf.Max(f.Height + Lift, f.End + 5));
            float life = age / 29f;
            float power = 1f - Mathf.SmoothStep(0, 1, age / 19f);
            if (power > 0)
            {
                // A descarga principal se divide e volta pelo mesmo caminho. Só as pontas vibram.
                int count = Mathf.Clamp(Mathf.CeilToInt((source.y - hit.y) / 1.18f), 5, trunk.Length - 1);
                for (int i = 0; i <= count; i++)
                {
                    float s = i / (float)count;
                    float offset = i == 0 || i == count ? 0 :
                        (Noise.Hash(i, 0, seed) - .5f) * 1.45f + (Noise.Hash(i, age / 3, seed) - .5f) * .45f;
                    trunk[i] = Vector2.Lerp(source, hit, s) + Vector2.right * offset;
                }
                float width = (f.Lethal ? 1.26f : .94f) * Mathf.Sqrt(power);
                canvas.Stroke(source, hit, 6.5f * width, Alpha(charge, .65f), .76f, true);
                for (int i = 2; i < count - 2; i += 4)
                {
                    float sign = (i / 4) % 2 == 0 ? -1 : 1;
                    Vector2 a = trunk[i];
                    for (int j = 0; j < 5; j++)
                    {
                        float dx = .34f + Noise.Hash(i, j, seed) * 1.05f;
                        Vector2 b = a + new Vector2(sign * dx, .26f - Noise.Hash(j, i, seed) * 1.3f);
                        b.y = Mathf.Max(hit.y, b.y);
                        float w = width * (.46f - .07f * j);
                        canvas.Stroke(a, b, w * 2.1f, Alpha(edge, power), .65f);
                        canvas.Stroke(a, b, w, j < 2 ? Color.white : charge, .55f);
                        a = b;
                    }
                    Star(a, .39f * power, Color.white);
                }

                float opacity = Mathf.Min(1, power * 3);
                canvas.Ribbon(trunk, count, width * 1.55f, Alpha(edge, opacity));
                canvas.Ribbon(trunk, count, width * 1.1f, Alpha(charge, opacity));
                canvas.Ribbon(trunk, count, width * .53f, Alpha(Color.white, opacity));
                canvas.Glow(source, 12f * power, 7f * power, charge);
                Star(source, 2.3f * power, Color.white);
            }
            if (!f.Absorbed) Afterglow(hit, age, seed, charge);
            if (life < 1) Burst(hit, life, seed, f.Absorbed, charge, edge);
        }

        private void Afterglow(Vector2 hit, int age, int seed, Color charge)
        {
            float t = age / (float)Lifetime;
            if (age < 8)
            {
                canvas.Glow(hit, 25, 14, Alpha(Color.white, .48f * (1 - age / 8f)));
                return;
            }
            // Restos de carga perto do ponto de impacto, sem outra área de dano.
            for (int i = 0; i < 6; i++)
            {
                float drift = Noise.Hash(i, 52, seed) - .5f;
                float size = 2.5f + 3 * t;
                var p = hit + new Vector2(drift * (2 + 5 * t), t * (2 + i * .68f));
                canvas.Glow(p, size, size, Alpha(Ink, .37f * Mathf.Sin(t * Mathf.PI)));
            }
            if (age >= 38) return;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 a = hit;
                for (int j = 1; j <= 5; j++)
                {
                    var b = hit + new Vector2(sign * j * .66f, Noise.Hash(sign * j, age / 4, seed) * .72f);
                    canvas.Stroke(a, b, .34f, Alpha(charge, 1 - t), .7f);
                    canvas.Stroke(a, b, .15f, Alpha(Color.white, 1 - t), .6f);
                    a = b;
                }
            }
        }

        private void Burst(Vector2 hit, float life, int seed, bool absorbed, Color charge, Color edge)
        {
            float fade = 1 - life;
            float travel = absorbed ? fade * fade : 1 - fade * fade;
            float r = 1 + 5f * travel;
            canvas.Glow(hit, 16f * fade, 9f * fade, Alpha(charge, fade));
            canvas.Glow(hit, 7f * fade, 5f * fade, Alpha(Color.white, fade));
            for (int i = 0; i < 32; i++)
            {
                Vector2 p = Direction(i * Mathf.PI / 16f);
                Vector2 q = Direction((i + 1) * Mathf.PI / 16f);
                p.y *= .24f;
                q.y *= .24f;
                canvas.Stroke(hit + p * r, hit + q * r, .38f * fade, Alpha(charge, fade));
            }
            for (int i = 0; i < 17; i++)
            {
                float speed = .5f + .6f * Noise.Hash(i, 77, seed);
                var direction = Direction(.12f + i * .18f);
                var tip = hit + direction * ((1 + 6.5f * travel) * speed);
                if (!absorbed) tip.y -= 3.4f * life * life;
                float size = speed * fade;
                var tail = tip - direction * (2.7f * size);
                canvas.Stroke(tail, tip, .54f * size, edge, 0);
                canvas.Stroke(tail, tip, .3f * size, i % 2 == 0 ? Color.white : charge, 0);
                if (i % 3 == 0) Star(tip, size * .64f, Color.white);
            }
            Star(hit, fade * fade * 3.8f, Color.white);
        }

        public void Cracks(StickyRoundedRectangle rock, int hits)
        {
            var rr = rock.rr;
            var e = rr.CalcExtents();
            Vector2 center = (Vector2)rr.position;
            Vector2 up = (Vector2)rr.up * (float)(e.y + rr.radius);
            Vector2 right = (Vector2)rr.right * (float)(e.x + rr.radius);
            for (int i = 0; i < hits; i++)
            {
                var p = center + right * (i == 0 ? 0f : i == 1 ? .45f : -.45f);
                Vector2 a = p + up * .93f;
                Vector2 b = p - right * .1f + up * .08f;
                Vector2 c = p + right * .08f;
                Color spark = hits > 1 ? Pink : Cyan;
                Arc(a, b, .17f, spark);
                Arc(b, c, .14f, spark);
                Arc(c, p - up * .78f, .12f, spark);
                canvas.Stroke(b, b - right * .15f - up * .32f, .2f, Ink, 0);
            }
        }

        public void Dispose()
        {
            sounds.Dispose();
            canvas.Dispose();
        }
    }
}
