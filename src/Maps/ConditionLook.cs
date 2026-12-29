using System.Linq;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Mostra a condição da rodada: um aviso pouco antes de ela começar, e o desenho durante. Só lê o que MapConditions decidiu.
    internal static class ConditionLook
    {
        public static void Create(GameSessionHandler session, MapCondition condition)
        {
            Transform level = session.Level.transform.root;
            var node = new GameObject("aparência da condição");
            node.transform.SetParent(level, false);
            node.transform.position = Vector3.zero;
            switch (condition)
            {
                case MapCondition.LowGravity:
                    node.AddComponent<GravityLook>();
                    LowGravity gravity = level.GetComponentInChildren<LowGravity>();
                    DangerSign.Create(node.transform, () => gravity.Warns);
                    break;
                case MapCondition.Meteors:
                    MeteorRain rain = level.GetComponentInChildren<MeteorRain>();
                    node.AddComponent<MeteorLook>().Watch(rain);
                    DangerSign.Create(node.transform, () => rain.Warns);
                    break;
                case MapCondition.Flood:
                    Flood flood = level.GetComponentInChildren<Flood>();
                    node.AddComponent<FloodLook>().Watch(flood, session);
                    DangerSign.Create(node.transform, () => flood.Clock.Stage == GeyserStage.Warning);
                    break;
            }
        }

        internal static void Shake(float amount)
        {
            Camera view = Camera.main;
            if (view != null && view.transform.parent != null && view.transform.parent.TryGetComponent(out ShakableCamera camera))
            {
                camera.AddTrauma(amount);
            }
        }
    }

    // Poeira que sobe devagar.
    internal sealed class GravityLook : MonoBehaviour
    {
        private const int Motes = 46;
        private const float Height = 80f;

        private readonly StormCanvas canvas = new StormCanvas();
        private ConditionSounds sounds;
        private bool announced;
        private float time;

        private void Awake() => sounds = ConditionSounds.Create(gameObject, ConditionMix.Gravity);

        private void LateUpdate()
        {
            if (!LowGravity.On)
            {
                return;
            }

            if (!announced)
            {
                announced = true;
                sounds.Play(0, 0.34f);
            }

            if (!GameTime.IsTimeStopped())
            {
                time += Time.deltaTime;
            }

            canvas.Clear();
            for (int i = 0; i < Motes; i++)
            {
                float speed = 1.6f + 3.4f * Noise.Hash(i, 1, 7);
                float rise = Mathf.Repeat(Noise.Hash(i, 2, 7) * Height + time * speed, Height);
                float x = (Noise.Hash(i, 3, 7) - 0.5f) * 150f + Mathf.Sin(time * 0.6f + i) * 1.4f;
                float size = 0.7f + 1.1f * Noise.Hash(i, 4, 7);
                float light = Mathf.Sin(rise / Height * Mathf.PI) * Mathf.Clamp01(time);
                var place = new Vector2(x, rise - 24f);

                // Roxo forte: aparece no céu claro da grama e no escuro da neve e do espaço.
                canvas.Stroke(place, place + Vector2.down * (2f + speed), size * 0.9f, new Color(0.5f, 0.28f, 1f, light * 0.55f), 0.1f, true);
                canvas.Glow(place, size * 3.6f, size * 3.6f, new Color(0.5f, 0.28f, 1f, light));
                canvas.Glow(place, size * 1.5f, size * 1.5f, new Color(1f, 0.95f, 1f, light));
            }

            canvas.Show(transform);
        }

        private void OnDestroy() => canvas.Dispose();
    }

    // Os meteoros, o rastro de fogo e a marca de onde cada um vai bater.
    internal sealed class MeteorLook : MonoBehaviour
    {
        private const float BurstSeconds = 0.45f;

        private static readonly Color danger = new Color(1f, 0.16f, 0.1f);
        private static readonly Color flame = new Color(1f, 0.42f, 0.08f);
        private static readonly Color heart = new Color(1f, 0.85f, 0.4f);

        private readonly StormCanvas canvas = new StormCanvas();
        private MeteorRain rain;
        private ConditionSounds sounds;
        private SpriteRenderer[] stones;
        private bool[] fell;
        private bool[] hit;
        private Vector2[] landed;
        private float[] since;
        private float time;

        public void Watch(MeteorRain rain)
        {
            this.rain = rain;
            sounds = ConditionSounds.Create(gameObject, ConditionMix.MeteorFall, ConditionMix.MeteorHit);
            Sprite stone = LavaLook.DrawStone((float)LavaRain.Radius * 0.86f);
            fell = new bool[rain.Balls.Length];
            hit = new bool[fell.Length];
            landed = new Vector2[fell.Length];
            since = fell.Select(_ => BurstSeconds).ToArray();
            stones = fell.Select(_ =>
            {
                var node = new GameObject("meteoro");
                node.transform.SetParent(transform, false);
                var renderer = node.AddComponent<SpriteRenderer>();
                renderer.sprite = stone;
                renderer.sortingLayerName = "explosion";
                renderer.sortingOrder = 21;
                renderer.enabled = false;
                return renderer;
            }).ToArray();
        }

        private void LateUpdate()
        {
            float step = GameTime.IsTimeStopped() ? 0f : Time.deltaTime;
            time += step;
            canvas.Clear();
            for (int i = 0; i < stones.Length; i++)
            {
                LavaRain.Ball ball = rain.Balls[i];
                var place = new Vector2((float)ball.X, (float)ball.Y);
                if (ball.Falls)
                {
                    Fall(i, place, (float)ball.Ground);
                    if (!fell[i])
                    {
                        sounds.Play(0, 0.3f);
                    }
                }

                bool hits = ball.Landed;
                if (hits && !hit[i])
                {
                    landed[i] = new Vector2(place.x, (float)ball.Ground);
                    since[i] = 0f;
                    ConditionLook.Shake(0.2f);
                    sounds.Play(1, 0.42f);
                }

                hit[i] = hits;
                fell[i] = ball.Falls;
                stones[i].enabled = ball.Falls;
                since[i] += step;
                if (since[i] < BurstSeconds)
                {
                    Burst(landed[i], since[i] / BurstSeconds, i);
                }
            }

            canvas.Show(transform);
        }

        private void Fall(int i, Vector2 place, float ground)
        {
            float radius = (float)LavaRain.Radius;

            // A marca aperta e pisca mais rápido conforme ele chega.
            float left = Mathf.Clamp01((place.y - ground - radius) / 44f);
            float width = radius * (1f + 1.1f * left);
            Color mark = danger;
            mark.a = 0.7f + 0.3f * Mathf.Sin(time * (left < 0.4f ? 30f : 15f));
            var spot = new Vector2(place.x, ground);
            canvas.Glow(spot, width * 3f, radius * 1.6f, new Color(1f, 0.2f, 0.1f, 0.55f));
            for (int part = 0; part < 14; part++)
            {
                float angle = part * Mathf.PI / 7f;
                canvas.Stroke(spot + Around(angle, width), spot + Around(angle + 0.28f, width), 0.5f, mark);
            }

            // O rastro sai para cima: ele cai reto.
            canvas.Stroke(place, place + Vector2.up * 15f, radius * 3.6f, new Color(flame.r, flame.g, flame.b, 0.75f), 0.1f, true);
            canvas.Stroke(place, place + Vector2.up * 9f, radius * 2.1f, new Color(heart.r, heart.g, heart.b, 0.85f), 0.1f, true);
            for (int spark = 0; spark < 7; spark++)
            {
                float rise = Mathf.Repeat(time * 1.7f + spark * 0.143f, 1f);
                float side = Mathf.Sin(spark * 2.4f + time * 5f) * radius * (0.4f + rise);
                float size = 1.2f * (1f - rise);
                canvas.Glow(place + new Vector2(side, 2f + rise * 14f), size, size, heart);
            }

            canvas.Glow(place, radius * 4.4f, radius * 4.4f, new Color(flame.r, flame.g, flame.b, 0.85f));
            stones[i].transform.position = place;
            stones[i].transform.rotation = Quaternion.Euler(0f, 0f, time * 220f + i * 70f);
        }

        private void Burst(Vector2 place, float life, int seed)
        {
            float left = 1f - life;
            float radius = (float)LavaRain.Radius;
            canvas.Glow(place, radius * (4f + 6f * life), radius * (3f + 3f * life), new Color(flame.r, flame.g, flame.b, left));
            canvas.Glow(place, radius * 3.4f * left, radius * 2.6f * left, new Color(1f, 1f, 0.85f, left));
            for (int i = 0; i < 12; i++)
            {
                float angle = Mathf.PI * (0.06f + 0.88f * (i + Noise.Hash(i, seed, 3)) / 12f);
                var ahead = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float far = radius * (0.6f + (2.4f + 1.6f * Noise.Hash(i, seed, 5)) * Mathf.Sqrt(life));
                Vector2 tip = place + ahead * far + Vector2.down * (life * life * 4f);
                canvas.Stroke(tip - ahead * (1.6f * left), tip, 0.6f * left, Color.Lerp(heart, flame, life));
            }
        }

        private static Vector2 Around(float angle, float width) => new Vector2(Mathf.Cos(angle) * width, Mathf.Sin(angle) * width * 0.3f);

        private void OnDestroy() => canvas.Dispose();
    }

    // A água que sobe na frente das plataformas.
    internal sealed class FloodLook : MonoBehaviour
    {
        private const int Columns = 97;
        private const float HalfWidth = 120f;

        // Quanto cada fileira de pontos está abaixo da crista.
        private static readonly float[] depths = { 0f, 0.7f, 1.6f, 2.8f, 4.3f, 6f, 8f, 10.5f, 13.5f, 17f, 21f, 26f, 32f, 45f };

        private static readonly Color shallow = new Color(0.36f, 0.78f, 0.95f, 0.62f);
        private static readonly Color deep = new Color(0.05f, 0.2f, 0.5f, 0.86f);
        private static readonly Color foam = new Color(0.93f, 1f, 1f, 0.95f);

        private readonly Vector3[] vertices = new Vector3[Columns * depths.Length];
        private readonly Color[] colors = new Color[Columns * depths.Length];
        private readonly Vector3[] crest = new Vector3[Columns];

        private Flood flood;
        private ConditionSounds sounds;
        private Mesh mesh;
        private Material material;
        private MeshRenderer water;
        private LineRenderer edge;
        private GeyserStage stage;
        private float time;

        public void Watch(Flood flood, GameSessionHandler session)
        {
            this.flood = flood;
            sounds = ConditionSounds.Create(gameObject, () => ConditionMix.FloodRise(Flood.RisingTicks / 60f));
            SpriteRenderer[] rocks = session.Level.transform.root.GetComponentsInChildren<StickyRoundedRectangle>()
                .Select(rock => rock.GetComponent<SpriteRenderer>()).Where(rock => rock != null).ToArray();
            int layer = rocks.Length > 0 ? rocks[0].sortingLayerID : 0;
            int order = rocks.Length > 0 ? rocks.Max(rock => rock.sortingOrder) : 0;
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Texture2D.whiteTexture };

            var triangles = new int[(depths.Length - 1) * (Columns - 1) * 6];
            int corner = 0;
            for (int row = 1; row < depths.Length; row++)
            {
                for (int column = 1; column < Columns; column++)
                {
                    int index = row * Columns + column;
                    foreach (int point in new[] { index - Columns - 1, index - Columns, index - 1, index - 1, index - Columns, index })
                    {
                        triangles[corner++] = point;
                    }
                }
            }

            mesh = new Mesh { vertices = vertices, colors = colors, uv = new Vector2[vertices.Length], triangles = triangles };
            mesh.MarkDynamic();
            var node = new GameObject("água");
            node.transform.SetParent(transform, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            water = node.AddComponent<MeshRenderer>();
            water.sharedMaterial = material;
            water.sortingLayerID = layer;
            water.sortingOrder = order + 3;
            water.enabled = false;
            edge = AddLine("espuma", 0.75f, layer, order + 4, Columns);
            edge.startColor = edge.endColor = foam;
        }

        private LineRenderer AddLine(string name, float width, int layer, int order, int points)
        {
            var node = new GameObject(name);
            node.transform.SetParent(transform, false);
            var line = node.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.positionCount = points;
            line.sortingLayerID = layer;
            line.sortingOrder = order;
            line.enabled = false;
            return line;
        }

        private void LateUpdate()
        {
            if (!GameTime.IsTimeStopped())
            {
                time += Time.deltaTime;
            }

            GeyserStage now = flood.Clock.Stage;
            if (now != stage && now == GeyserStage.Rising)
            {
                sounds.Play(0, 0.36f);
                ConditionLook.Shake(0.15f);
            }

            stage = now;
            bool high = LavaWater.Raised > Fix.Zero;
            water.enabled = edge.enabled = high;
            if (high)
            {
                Rise((float)Constants.WATER_HEIGHT);
            }
        }

        private void Rise(float level)
        {
            // No começo e no fim, ela se mistura com a água do jogo.
            float shown = Mathf.Clamp01((level - (float)LavaWater.Base) / 1.5f);
            for (int column = 0; column < Columns; column++)
            {
                float x = HalfWidth * (column / (Columns - 1f) * 2f - 1f);
                float wave = 0.32f * Mathf.Sin(x * 0.32f + time * 1.7f) + 0.18f * Mathf.Sin(x * 0.71f - time * 2.6f);
                crest[column] = new Vector3(x, level + wave * shown);
                for (int row = 0; row < depths.Length; row++)
                {
                    float depth = depths[row];
                    int index = row * Columns + column;
                    vertices[index] = new Vector3(x, level - depth + wave * shown / (1f + depth));

                    // Faixas de luz que passeiam, para ela não ficar um bloco liso.
                    float light = Mathf.Sin(x * 0.55f + depth * 0.9f + time * 1.1f) * Mathf.Sin(x * 0.21f - depth * 0.6f - time * 0.8f);
                    Color color = Color.Lerp(shallow, deep, Mathf.Clamp01(depth / 16f));
                    color = Color.Lerp(color, new Color(0.65f, 0.93f, 1f, color.a), Mathf.Clamp01(light) * 0.42f / (1f + depth * 0.06f));
                    color.a *= shown;
                    colors[index] = color;
                }
            }

            edge.SetPositions(crest);
            edge.startColor = edge.endColor = new Color(foam.r, foam.g, foam.b, foam.a * shown);
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            Destroy(mesh);
            Destroy(material);
        }
    }
}
