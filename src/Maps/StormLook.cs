using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O que se vê da tempestade: as nuvens no topo da tela, a carga que se junta nelas em cima de quem está na mira e o raio.
    // Só apresentação: tudo segue os passos da partida, sem consumir os sorteios dela.
    internal sealed class StormLook
    {
        private static readonly StormColors weak =
            new StormColors(new Color(0.72f, 0.98f, 1f), new Color(0f, 0.92f, 1f), new Color(0f, 0.47f, 1f));

        private static readonly StormColors deadly =
            new StormColors(new Color(1f, 0.8f, 0.78f), new Color(1f, 0.23f, 0.27f), new Color(0.6f, 0.03f, 0.16f));

        // Os quadros do raio do jogo em cada descarga: o da frente e o espelhado. Ele cai, se desfaz e volta pelo mesmo caminho.
        private static readonly int[,] weakFrames = { { 6, 3 }, { 7, 4 }, { 8, 0 }, { 9, 1 }, { 10, 2 }, { 11, 3 }, { 5, 4 }, { -1, 5 } };

        private static readonly int[,] deadlyFrames =
        {
            { 6, 0 }, { 7, 1 }, { 8, 6 }, { 0, 7 }, { 1, 8 }, { 2, 9 }, { 3, 10 }, { 4, 11 }, { 5, -1 },
        };

        // Só pedaços soltos do raio, enquanto ele ainda procura o caminho.
        private static readonly int[] looseFrames = { 3, 10, 4, 9, 11, 5 };

        private readonly StormBand band = new StormBand();
        private readonly StormBolts bolts = new StormBolts();
        private readonly StormCanvas light = new StormCanvas("effect", -3);
        private readonly StormCanvas marks = new StormCanvas("background", 4);
        private readonly StormSounds sounds = new StormSounds();
        private readonly List<Strike> strikes = new List<Strike>();
        private Transform root;
        private Camera view;
        private StormClock closest;
        private int time;
        private int targets;
        private bool thunder;
        private bool heavy;

        private readonly struct Strike
        {
            public readonly int Tick;
            public readonly float X;
            public readonly float End;
            public readonly bool Absorbed;
            public readonly bool Lethal;

            public Strike(int tick, float x, float end, bool absorbed, bool lethal)
            {
                Tick = tick;
                X = x;
                End = end;
                Absorbed = absorbed;
                Lethal = lethal;
            }
        }

        // Enquanto ainda houver um raio ou uma nuvem na tela.
        public bool IsActive => strikes.Count > 0 || band.Visible;

        // Um passo a cada cena que abre: o menu começa, e a escolha dos personagens termina. Se fosse na primeira rodada, ela daria uma
        // travada quando os personagens nascem, de até meio segundo em um PC ocupado.
        public static void Prepare()
        {
            StormBand.Prepare();
            StormSounds.Prepare();
        }

        public void Flash(int tick, Fix x, Fix end, bool absorbed, bool lethal)
        {
            strikes.Add(new Strike(tick, (float)x, (float)end, absorbed, lethal));
            thunder = true;
            heavy |= lethal;
        }

        public void Begin(Transform parent, int tick)
        {
            root = parent;
            time = tick;
            targets = 0;
            closest = null;
            light.Clear();
            marks.Clear();
            bolts.Begin(parent);
            if (view == null)
            {
                view = Camera.main;
            }

            if (view != null)
            {
                band.Begin(view, tick);
            }
        }

        public void Target(Fix aim, Fix height, bool invisible, StormClock clock)
        {
            if (closest == null || clock.TicksLeft < closest.TicksLeft || (clock.TicksLeft == closest.TicksLeft && clock.NextIsLethal))
            {
                closest = clock;
            }

            // Quem está invisível não é entregue pela tempestade: ela só dá uma ideia de onde ele está.
            float x = (float)aim;
            float y = (float)height;
            if (invisible)
            {
                x = clock.Locked ? x : Mathf.Round(x / 6f) * 6f;
                y = Mathf.Ceil(y / 5f) * 5f;
            }

            targets++;
            bool lethal = clock.NextIsLethal;
            Color color = (lethal ? deadly : weak).Bolt;
            float size = band.Scale * (lethal ? 0.85f : 0.65f);

            // A nuvem pesa em cima dele e se acende por dentro, cada vez mais.
            float charge = 1f - clock.TicksLeft / (4f * StormClock.Second);
            float sink = 1.6f * charge * charge;
            float flicker = Flicker(clock.Sparks ? 22 : 40);
            band.Gather(x, sink, Alpha(color, 0.2f + 0.4f * charge + (0.3f + 0.3f * charge) * flicker));
            Crawl(x, clock.Sparks ? 28 : 44, size, color);
            if (!clock.Sparks)
            {
                return;
            }

            // A carga se junta em uma bola embaixo da nuvem, bem em cima dele.
            var source = new Vector2(x, band.Edge - (0.4f + sink) * band.Scale);
            bolts.Flare(source, size * (1.3f + 0.5f * flicker), Alpha(color, 0.35f + 0.35f * charge * flicker));
            bolts.Orb(source, size, 2 * StormClock.Second - clock.TicksLeft, StormClock.Second - clock.TicksLeft, color);
            if (!clock.Locked)
            {
                return;
            }

            // A mira travou: a coluna de luz e os pedaços de raio mostram onde ele vai cair.
            float reach = Mathf.Clamp01((StormClock.Second - clock.TicksLeft) / 9f);
            var foot = new Vector2(x, Mathf.Lerp(source.y, y - 12f, reach));
            int turn = time / StormBolts.FrameTicks;
            light.Beam(source, foot, 4f, Alpha(color, 0.6f), Alpha(color, 0f));
            bolts.Bolt(source, foot, looseFrames[turn % looseFrames.Length], 0.75f, Alpha(color, 0.9f), turn % 2 == 0);
        }

        public void Cracks(StickyRoundedRectangle rock, int hits)
        {
            var shape = rock.rr;
            var extents = shape.CalcExtents();
            Vector2 center = (Vector2)shape.position;
            Vector2 up = (Vector2)shape.up * (float)(extents.y + shape.radius);
            Vector2 right = (Vector2)shape.right * (float)(extents.x + shape.radius);
            var ink = new Color(0.08f, 0.07f, 0.16f, 0.6f);
            for (int i = 0; i < hits; i++)
            {
                Vector2 middle = center + right * (i == 0 ? 0f : i == 1 ? 0.45f : -0.45f);
                Vector2 first = middle + up * 0.97f;
                Vector2 second = middle - right * 0.07f + up * 0.35f;
                Vector2 third = middle + right * 0.05f - up * 0.05f;
                marks.Stroke(first, second, 0.42f, ink, 0.75f);
                marks.Stroke(second, third, 0.32f, ink, 0.6f);
                marks.Stroke(third, middle - right * 0.03f - up * 0.6f, 0.2f, ink, 0f);
                marks.Stroke(second, second - right * 0.13f - up * 0.25f, 0.24f, ink, 0f);
            }
        }

        public void End(bool finished)
        {
            sounds.Update(root, closest, thunder, heavy, finished);
            if (thunder && view != null && view.transform.parent != null && view.transform.parent.TryGetComponent(out ShakableCamera camera))
            {
                camera.AddTrauma(heavy ? 0.27f : 0.14f);
            }

            thunder = heavy = false;
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                int age = time - strikes[i].Tick;
                if (age < (strikes[i].Lethal ? deadlyFrames : weakFrames).GetLength(0) * StormBolts.FrameTicks)
                {
                    Draw(strikes[i], age);
                }
                else
                {
                    strikes.RemoveAt(i);
                }
            }

            bolts.End();
            light.Show(root);
            marks.Show(root);
            band.Show(root);
        }

        public void Dispose()
        {
            bolts.Dispose();
            light.Dispose();
            marks.Dispose();
            band.Dispose();
        }

        private void Draw(Strike strike, int age)
        {
            StormColors colors = strike.Lethal ? deadly : weak;
            int[,] frames = strike.Lethal ? deadlyFrames : weakFrames;
            float size = strike.Lethal ? 1.35f : 1f;
            var hit = new Vector2(strike.X, strike.End);
            var source = new Vector2(strike.X, Mathf.Max(band.Edge - 0.4f * band.Scale, strike.End + 3f));

            // O clarão da queda e o da volta.
            int back = strike.Lethal ? 12 : 8;
            float power = Mathf.Exp(-age / 5f) + (age < back ? 0f : 0.7f * Mathf.Exp(-(age - back) / 6f));
            band.Flash(strike.X, Alpha(Color.Lerp(colors.Bolt, Color.white, power * 0.8f), power));
            light.Beam(source, hit, 7f * size, Alpha(colors.Bolt, 0.5f * power), Alpha(colors.Bolt, 0.5f * power));
            bolts.Flare(source, 1.6f * size, Alpha(colors.Bolt, power));

            // A bola solta a carga e se desfaz: é dela que o raio sai.
            bolts.Orb(source, 1.2f * size * Mathf.Clamp01(1.05f - age / 40f), 0, age, colors.Bolt);

            int step = age / StormBolts.FrameTicks;
            for (int i = 0; i < 2; i++)
            {
                if (frames[step, i] >= 0)
                {
                    bolts.Bolt(source, hit, frames[step, i], 1.2f * size, colors.Bolt, i == 1);
                }
            }

            if (!bolts.Found)
            {
                light.Stroke(source, hit, 1.1f * size * power, Color.white);
            }

            if (strike.Absorbed)
            {
                // O buraco negro engole a descarga: sobra um clarão que se fecha.
                bolts.Flare(hit, 1.4f * size * (1f - age / 24f), colors.Bolt);
                return;
            }

            bolts.Flare(hit, 1.5f * size, Alpha(colors.Bolt, power));
            bolts.Hit(hit, 0.85f * size, age, colors);
        }

        // De vez em quando, um raio curto corre pela beira de baixo da nuvem.
        private void Crawl(float x, int every, float size, Color color)
        {
            int turn = time / every;
            int frame = time % every / StormBolts.FrameTicks;
            if (frame >= 4)
            {
                return;
            }

            float half = 4f + 3f * Noise.Hash(turn, targets, 91);
            float slope = 1.2f * Noise.Hash(turn, targets, 92) - 0.6f;
            float aside = 12f * Noise.Hash(turn, targets, 93) - 6f;
            var center = new Vector2(x + aside * band.Scale, band.Edge + 0.5f * band.Scale);
            Vector2 reach = new Vector2(half, slope) * band.Scale;
            bolts.Bolt(center - reach, center + reach, 8 + frame, size, color, turn % 2 == 0);
        }

        // Um lampejo a cada tantos passos, em um momento sorteado: acende de uma vez e vai se apagando.
        private float Flicker(int every)
        {
            int turn = time / every;
            int age = time % every - (int)(0.5f * every * Noise.Hash(turn, targets, 94));
            return age < 0 ? 0f : Mathf.Exp(-6f * age / every);
        }

        private static Color Alpha(Color color, float alpha) => new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
    }
}
