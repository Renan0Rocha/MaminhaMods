using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Os sinais do que cada mapa tem de diferente: rachaduras, setas das esteiras e catapultas, a marca da chuva, as correntes da
    // balança. Só lê o que LavaMover e LavaHazards já decidiram e refaz tudo a cada quadro.
    internal sealed class LavaSigns : MonoBehaviour
    {
        private static readonly Color ink = new Color(0.07f, 0.04f, 0.055f);
        private static readonly Color hot = new Color(1f, 0.82f, 0.35f);
        private static readonly Color warm = new Color(1f, 0.46f, 0.08f);
        private static readonly Color danger = new Color(1f, 0.16f, 0.1f);
        private static readonly Color chain = new Color(0.36f, 0.27f, 0.29f);

        private readonly System.Random random = new System.Random();
        private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();

        private Material material;
        private Texture2D texture;
        private Sprite circle;
        private Sprite pixel;
        private int used;

        private LavaMap map;
        private StickyRoundedRectangle[] grounds;
        private LavaMover[] movers;
        private float[] travels;

        private LavaRain rain;
        private bool[] fell;
        private LavaSpray drops;

        // A camada das pedras, e o lugar delas nela.
        private int layer;
        private int order;
        private float time;
        private bool frozen;

        public static void Create(Transform parent, Transform level, StickyRoundedRectangle[] grounds, LavaMap map, Material material, Texture drop)
        {
            LavaSigns signs = new GameObject("sinais da lava").AddComponent<LavaSigns>();
            signs.transform.SetParent(parent, false);
            signs.transform.position = Vector3.zero;
            signs.material = material;
            signs.map = map;
            signs.grounds = grounds;
            signs.movers = level.GetComponentsInChildren<LavaMover>();
            signs.travels = new float[signs.movers.Length];
            SpriteRenderer rock = grounds[0].GetComponent<SpriteRenderer>();
            signs.layer = rock.sortingLayerID;
            signs.order = rock.sortingOrder;
            signs.rain = level.GetComponentInChildren<LavaRain>();
            if (signs.rain != null)
            {
                signs.fell = new bool[signs.rain.Balls.Length];
                signs.drops = new LavaSpray(signs.transform, "respingos da chuva", new Material(material) { mainTexture = drop }, 9, 58f, 0.045f,
                    AnimationCurve.EaseInOut(0f, 1f, 1f, 0.45f));
            }
        }

        private void Awake()
        {
            const int Size = 64;
            texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            for (int column = 0; column < Size; column++)
            {
                for (int row = 0; row < Size; row++)
                {
                    float away = new Vector2(column - Size * 0.5f + 0.5f, row - Size * 0.5f + 0.5f).magnitude;
                    texture.SetPixel(column, row, new Color(1f, 1f, 1f, Mathf.Clamp01(Size * 0.5f - 0.5f - away)));
                }
            }

            texture.Apply();
            circle = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
            pixel = Sprite.Create(texture, new Rect(28f, 28f, 8f, 8f), new Vector2(0.5f, 0.5f), 8f);
        }

        private void LateUpdate()
        {
            bool stopped = GameTime.IsTimeStopped();
            if (stopped != frozen)
            {
                frozen = stopped;
                drops?.Hold(frozen);
            }

            float seconds = frozen ? 0f : Time.deltaTime;
            time += seconds;
            used = 0;
            for (int i = 0; i < movers.Length; i++)
            {
                LavaMover mover = movers[i];
                if (mover == null || mover.Rock == null || mover.Rock.IsDestroyed)
                {
                    continue;
                }

                if (mover.Swell != null)
                {
                    Resize(mover);
                }

                if (mover.Crumble != null)
                {
                    ShowCracks(mover);
                }

                if (mover.Belt != null)
                {
                    travels[i] += (float)mover.Belt.Speed * seconds;
                    ShowBelt(mover, travels[i]);
                }

                if (mover.Launch != null)
                {
                    ShowLaunch(mover);
                }

                if (mover.Spin != null && mover.Spin.Warns)
                {
                    ShowSpin(mover);
                }
            }

            if (map.Pans != null)
            {
                foreach (int pan in map.Pans)
                {
                    ShowChain(pan);
                }
            }

            if (rain != null)
            {
                ShowRain();
            }

            for (int i = used; i < pool.Count; i++)
            {
                pool[i].enabled = false;
            }
        }

        private void OnDestroy()
        {
            Destroy(circle);
            Destroy(pixel);
            Destroy(texture);
        }

        // O desenho é cortado em pontas e meio, e só o meio estica.
        private static void Resize(LavaMover mover)
        {
            LavaRock shape = mover.Shape;
            float around = ((float)shape.Radius + RockArt.Margin) * 2f;
            mover.Rock.GetComponent<SpriteRenderer>().size =
                new Vector2((float)mover.Swell.HalfWidth * 2f + around, (float)shape.HalfHeight * 2f + around);
        }

        // Rachaduras que descem do topo, uma a cada tantas unidades, conforme o tempo em que já a pisaram.
        private void ShowCracks(LavaMover mover)
        {
            RockCrumble crumble = mover.Crumble;
            if (crumble.Stage == CrumbleStage.Returning)
            {
                ShowReturn(mover);
            }

            float worn = (float)crumble.Worn / RockCrumble.Lasts;
            if (worn <= 0f || crumble.Stage >= CrumbleStage.Gone)
            {
                return;
            }

            Transform rock = mover.Rock.transform;
            float half = (float)(mover.Shape.HalfWidth + mover.Shape.Radius);
            float thick = (float)(mover.Shape.HalfHeight + mover.Shape.Radius);
            int count = Mathf.Max(3, Mathf.RoundToInt(half / 2f));
            for (int i = 0; i < count; i++)
            {
                float x = half * 0.86f * ((i + 0.5f) / count * 2f - 1f);

                // Umas chegam antes das outras.
                float grown = Mathf.Clamp01(worn * (1.15f + 0.35f * Mathf.Sin(i * 2.6f)));
                float side = i % 2 == 0 ? 0.42f : -0.42f;
                Vector2 from = new Vector2(x, thick);
                for (int step = 1; step <= 4; step++)
                {
                    float part = Mathf.Clamp01(grown * 4f - step + 1f);
                    if (part <= 0f)
                    {
                        break;
                    }

                    Vector2 full = new Vector2(x + (step % 2 == 0 ? -side : side), thick * (1f - step * 0.5f));
                    Vector2 to = Vector2.Lerp(from, full, part);
                    Vector2 a = rock.TransformPoint(from);
                    Vector2 b = rock.TransformPoint(to);
                    Line(a, b, 0.34f, ink, layer, order + 2);
                    Line(a, b, 0.13f, Color.Lerp(warm, hot, worn), layer, order + 3);
                    from = full;
                }
            }
        }

        // Um contorno tracejado no lugar em que ela vai ficar.
        private void ShowReturn(LavaMover mover)
        {
            if (Mathf.Repeat(time * 6f, 1f) > 0.6f)
            {
                return;
            }

            Vector2 center = new Vector2((float)mover.Home.x, (float)(mover.Home.y + mover.Crumble.Depth));
            float straight = (float)mover.Shape.HalfWidth;
            float radius = (float)(mover.Shape.Radius + mover.Shape.HalfHeight);
            for (float x = -straight; x < straight; x += 1.6f)
            {
                float end = Mathf.Min(x + 0.9f, straight);
                Line(center + new Vector2(x, radius), center + new Vector2(end, radius), 0.22f, hot, layer, order + 3);
                Line(center + new Vector2(x, -radius), center + new Vector2(end, -radius), 0.22f, hot, layer, order + 3);
            }

            for (int i = 0; i < 5; i++)
            {
                float angle = (i * 0.25f - 0.5f) * Mathf.PI;
                var point = new Vector2(Mathf.Cos(angle) * radius + straight, Mathf.Sin(angle) * radius);
                Dot(center + point, 0.35f, 0.35f, hot, layer, order + 3);
                Dot(center + new Vector2(-point.x, point.y), 0.35f, 0.35f, hot, layer, order + 3);
            }
        }

        // Setas que correm com a superfície. Piscam antes de inverter.
        private void ShowBelt(LavaMover mover, float travel)
        {
            const float Apart = 2.6f;
            if (mover.Belt.Warns && Mathf.Repeat(time * 5f, 1f) > 0.5f)
            {
                return;
            }

            float half = (float)mover.Shape.HalfWidth;
            float top = (float)(mover.Shape.HalfHeight + mover.Shape.Radius) - 1.15f;
            float way = mover.Belt.GoesRight ? 1f : -1f;
            for (float x = -half + Mathf.Repeat(travel, Apart); x < half; x += Apart)
            {
                Color color = mover.Belt.Warns ? danger : hot;
                color.a = Mathf.Clamp01((half - Mathf.Abs(x)) * 1.2f);
                Chevron(mover.Rock.transform, new Vector2(x, top), new Vector2(way, 0f), 0.7f, color);
            }
        }

        // Três setas para cima: apagadas enquanto ela não está armada, e acendem de baixo para cima com quem fica nela.
        private void ShowLaunch(LavaMover mover)
        {
            RockLaunch launch = mover.Launch;
            float load = (float)launch.Load;
            for (int i = 0; i < 3; i++)
            {
                Color color = !launch.Armed ? new Color(0.4f, 0.3f, 0.32f) : load * 3f > i ? Color.Lerp(hot, danger, load) : new Color(0.86f, 0.5f, 0.2f);
                Chevron(mover.Rock.transform, new Vector2(0f, -1.3f + i * 1.15f), Vector2.up, 0.85f, color);
            }
        }

        // Duas setas curvas em volta do meio, para o lado em que ela vai girar.
        private void ShowSpin(LavaMover mover)
        {
            if (Mathf.Repeat(time * 5f, 1f) > 0.6f)
            {
                return;
            }

            const float Radius = 5.5f;
            Vector2 center = mover.Rock.transform.position;
            float way = mover.Spin.Clockwise ? -1f : 1f;
            for (int side = 0; side < 2; side++)
            {
                float start = side * Mathf.PI + way * 0.45f;
                Vector2 last = center + Around(start) * Radius;
                for (int step = 1; step <= 8; step++)
                {
                    Vector2 next = center + Around(start + way * step * 0.22f) * Radius;
                    Line(last, next, 0.45f, hot, layer, order + 3);
                    last = next;
                }

                float end = start + way * 8f * 0.22f;
                Vector2 ahead = Around(end + way * Mathf.PI * 0.5f);
                Vector2 across = Around(end);
                Line(last + ahead * 0.5f, last - ahead * 0.9f + across * 1.1f, 0.45f, hot, layer, order + 3);
                Line(last + ahead * 0.5f, last - ahead * 0.9f - across * 1.1f, 0.45f, hot, layer, order + 3);
            }
        }

        // O prato pende de uma corrente que sobe para fora da tela, por trás das outras pedras.
        private void ShowChain(int pan)
        {
            StickyRoundedRectangle rock = grounds[pan];
            if (rock == null || rock.IsDestroyed || !rock.gameObject.activeInHierarchy)
            {
                return;
            }

            float half = (float)map.Rocks[pan].HalfWidth * 0.85f;
            Vector2 knot = (Vector2)rock.transform.position + new Vector2(0f, 8f);
            Rope(rock.transform.TransformPoint(new Vector3(-half, 0f)), knot);
            Rope(rock.transform.TransformPoint(new Vector3(half, 0f)), knot);
            Rope(knot, new Vector2(knot.x, 60f));
            Dot(knot, 1.1f, 1.1f, ink, layer, order - 2);
            Dot(knot, 0.8f, 0.8f, chain, layer, order - 1);
        }

        private void ShowRain()
        {
            int front = SortingLayer.NameToID("explosion");
            for (int i = 0; i < rain.Balls.Length; i++)
            {
                LavaRain.Ball ball = rain.Balls[i];
                var place = new Vector2((float)ball.X, (float)ball.Y);
                float radius = (float)LavaRain.Radius;
                float ground = (float)ball.Ground;
                if (ball.Falls)
                {
                    // A marca no chão aperta conforme a bola chega.
                    float left = Mathf.Clamp01((place.y - ground - radius) / 44f);
                    float width = radius * (1f + 0.9f * left);
                    for (int step = 0; step < 20; step++)
                    {
                        Vector2 a = Around(step * Mathf.PI * 0.1f);
                        Vector2 b = Around((step + 0.62f) * Mathf.PI * 0.1f);
                        var flat = new Vector2(width, width * 0.3f);
                        Line(new Vector2(place.x, ground) + a * flat, new Vector2(place.x, ground) + b * flat, 0.45f, danger, front, 8);
                    }

                    for (int step = 5; step > 0; step--)
                    {
                        float size = radius * 2f * (1f - step * 0.15f);
                        var tail = new Color(1f, 0.36f, 0.06f, 0.5f - step * 0.07f);
                        Dot(place + new Vector2(Mathf.Sin(time * 23f + step) * 0.15f * step, step * 1.3f), size, size * 1.2f, tail, front, 10);
                    }

                    Dot(place, radius * 2.12f, radius * 2.12f, new Color(0.7f, 0.13f, 0.03f), front, 11);
                    Dot(place, radius * 1.8f, radius * 1.8f, warm, front, 12);
                    Dot(place + new Vector2(0f, -0.35f), radius * 1.15f, radius * 1.15f, hot, front, 13);
                }
                else if (fell[i])
                {
                    for (int drop = 0; drop < 22; drop++)
                    {
                        float side = Between(-1.2f, 1.2f);
                        drops.Throw(new Vector2(place.x + side * radius * 0.7f, ground + 0.4f), new Vector2(Mathf.Sin(side), Mathf.Cos(side)) * Between(8f, 24f),
                            Between(0.4f, 1.3f), Between(0.35f, 0.7f), Color.white);
                    }
                }

                fell[i] = ball.Falls;
            }
        }

        private void Rope(Vector2 a, Vector2 b)
        {
            Line(a, b, 0.6f, ink, layer, order - 3);
            Line(a, b, 0.3f, chain, layer, order - 2);
        }

        // A ponta de uma seta, com contorno. As medidas são as da pedra, que pode estar girada.
        private void Chevron(Transform rock, Vector2 tip, Vector2 ahead, float size, Color color)
        {
            var across = new Vector2(-ahead.y, ahead.x);
            Vector2 point = rock.TransformPoint(tip + ahead * size * 0.5f);
            Vector2 left = rock.TransformPoint(tip + (across - ahead * 0.5f) * size);
            Vector2 right = rock.TransformPoint(tip - (across + ahead * 0.5f) * size);
            Color edge = ink;
            edge.a = color.a;
            Line(left, point, 0.52f, edge, layer, order + 2);
            Line(right, point, 0.52f, edge, layer, order + 2);
            Line(left, point, 0.28f, color, layer, order + 3);
            Line(right, point, 0.28f, color, layer, order + 3);
        }

        private void Line(Vector2 a, Vector2 b, float width, Color color, int layer, int order)
        {
            Vector2 way = b - a;
            Draw(pixel, (a + b) * 0.5f, new Vector2(way.magnitude + width * 0.5f, width), Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg, color, layer, order);
        }

        private void Dot(Vector2 place, float width, float height, Color color, int layer, int order) =>
            Draw(circle, place, new Vector2(width, height), 0f, color, layer, order);

        private void Draw(Sprite sprite, Vector2 place, Vector2 size, float angle, Color color, int layer, int order)
        {
            if (used == pool.Count)
            {
                var node = new GameObject("sinal");
                node.transform.SetParent(transform, false);
                SpriteRenderer added = node.AddComponent<SpriteRenderer>();
                added.sharedMaterial = material;
                pool.Add(added);
            }

            SpriteRenderer part = pool[used++];
            part.enabled = true;
            part.sprite = sprite;
            part.color = color;
            part.sortingLayerID = layer;
            part.sortingOrder = order;
            part.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, 0f, angle));
            part.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        private static Vector2 Around(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        private float Between(float from, float to) => from + (to - from) * (float)random.NextDouble();
    }
}
