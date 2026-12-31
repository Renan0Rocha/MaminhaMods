using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // As nuvens da tempestade: descem do topo da tela, que enchem de ponta a ponta, e sobem de novo quando ninguém mais está na mira.
    // Ficam no céu, atrás das plataformas e de quem joga. As medidas são para a câmera no tamanho normal, e acompanham o zoom dela.
    internal sealed class StormBand
    {
        private const float ViewHeight = 60f;

        // Da beira de baixo do desenho ao topo da tela, e de lá até o ponto de onde os raios saem. O que sobra do desenho fica acima da
        // tela, para o tremor da câmera não mostrar onde ele acaba.
        private const float Depth = 10.4f;
        private const float Outline = 4.6f;
        private const float Margin = 3f;

        // Quantos passos da partida elas ficam depois que ninguém mais precisa delas: entre um raio e o seguinte, não vão embora.
        private const int Stays = 100;

        private const int Seed = 6;
        private const int Columns = 72;
        private const int Row = (Columns + 1) * 2;
        private const int Corners = 4;

        // De trás para a frente: cada camada é a nuvem e, por cima, a luz que passa por ela.
        private static readonly Layer[] layers =
        {
            new Layer(-1.12f, 1.3f, 0.22f, 31f, 58f, new Color(0.94f, 0.96f, 1f)),
            new Layer(1f, 0f, 0.4f, 0f, 34f, new Color(0.8f, 0.83f, 0.9f)),
        };

        private static Task<(Picture Clouds, Picture Glow)> painting;
        private static Texture2D clouds;
        private static Texture2D glow;

        private readonly List<Spot> spots = new List<Spot>();
        private readonly Vector3[] vertices = new Vector3[Row * layers.Length * 2 + Corners];
        private readonly Vector2[] uv = new Vector2[Row * layers.Length * 2 + Corners];
        private readonly Color32[] colors = new Color32[Row * layers.Length * 2 + Corners];
        private readonly Material[] materials = new Material[layers.Length * 2];

        // Onde cada camada está, de 0 (acima da tela) a 1, e com que velocidade: elas balançam como penduradas em uma mola.
        private readonly float[] places = new float[layers.Length];
        private readonly float[] speeds = new float[layers.Length];
        private Mesh mesh;
        private MeshRenderer renderer;
        private Rect view;
        private Color mood;
        private int time;
        private int wanted = int.MinValue / 2;

        public bool Visible => time - wanted < Stays || places[0] > 0.02f || places[1] > 0.02f;

        // Tamanho das coisas nesta altura do zoom.
        public float Scale => view.height / ViewHeight;

        // De onde os raios saem.
        public float Edge => Bottom(layers.Length - 1) + Outline * Scale;

        private readonly struct Layer
        {
            public readonly float Size;
            public readonly float Drop;
            public readonly float Speed;
            public readonly float Start;
            public readonly float Pull;
            public readonly Color Tint;

            // Tamanho negativo: espelhada, para não repetir o desenho da outra. pull: a força da mola que traz a camada.
            public Layer(float size, float drop, float speed, float start, float pull, Color tint)
            {
                Size = size;
                Drop = drop;
                Speed = speed;
                Start = start;
                Pull = pull;
                Tint = tint;
            }
        }

        private readonly struct Spot
        {
            public readonly float X;
            public readonly float Reach;
            public readonly float Sink;
            public readonly Color Light;

            public Spot(float x, float reach, float sink, Color light)
            {
                X = x;
                Reach = reach;
                Sink = sink;
                Light = light;
            }
        }

        public void Begin(Camera camera, int tick)
        {
            // O tremor mexe no pai da câmera, e as nuvens não tremem junto.
            Transform place = camera.transform;
            Vector3 center = place.parent == null ? place.position : place.position - place.parent.position;
            float height = camera.orthographicSize * 2f;
            float width = height * camera.aspect;
            view = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            mood = Mood();

            for (int i = Mathf.Clamp(tick - time, 0, 10); i > 0; i--)
            {
                Swing(tick - wanted < Stays ? 1f : 0f);
            }

            time = tick;
            spots.Clear();
            Rumble();
            Prepare();
        }

        // Na primeira vez, começa a pintar. Depois, quando a pintura acaba, guarda os desenhos.
        public static void Prepare()
        {
            if (clouds != null)
            {
                return;
            }

            if (painting == null)
            {
                painting = Task.Run(() => (StormArt.Clouds(20f, Seed), StormArt.Glow(10f, Seed)));
            }
            else if (painting.IsCompleted)
            {
                (Picture Clouds, Picture Glow) art = painting.GetAwaiter().GetResult();
                painting = null;
                clouds = StormCanvas.Upload(art.Clouds, TextureWrapMode.Repeat);
                glow = StormCanvas.Upload(art.Glow, TextureWrapMode.Repeat);
            }
        }

        // Alguém está na mira: as nuvens aparecem, pesam em cima dele (sink) e se acendem ali.
        public void Gather(float x, float sink, Color light)
        {
            wanted = time;
            spots.Add(new Spot(x, 7f, sink, light));
        }

        // Um raio caiu: clareia muito mais longe, e a nuvem não pesa mais.
        public void Flash(float x, Color light)
        {
            spots.Add(new Spot(x, 34f, 0f, light));
        }

        public void Show(Transform root)
        {
            if (!Visible || clouds == null)
            {
                if (renderer != null)
                {
                    renderer.enabled = false;
                }

                return;
            }

            if (mesh == null)
            {
                Build(root);
            }

            for (int i = 0; i <= Columns; i++)
            {
                float x = Mathf.Lerp(view.xMin - Margin * Scale, view.xMax + Margin * Scale, i / (float)Columns);
                (Color light, float sink) = At(x);
                for (int j = 0; j < layers.Length; j++)
                {
                    Layer layer = layers[j];
                    float size = Mathf.Abs(layer.Size) * Scale;
                    float bottom = Bottom(j);
                    float u = (x / (layer.Size * Scale) + layer.Start + layer.Speed * time / StormClock.Second) / StormArt.Width;

                    // A de trás pesa menos.
                    float low = bottom - sink * Scale * (j + 1f) / layers.Length;
                    Put(Row * j * 2 + i * 2, x, u, low, bottom + StormArt.Height * size, layer.Tint * mood);
                    Put(Row * (j * 2 + 1) + i * 2, x, u, low, bottom + StormArt.Height * size, light);
                }
            }

            Shade();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            renderer.enabled = true;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(mesh);
            foreach (Material material in materials)
            {
                UnityEngine.Object.Destroy(material);
            }
        }

        // As nuvens acompanham o céu de cada tipo de fase: na neve e na lava ele é escuro.
        private static Color Mood()
        {
            if (LavaLevel.IsOpen)
            {
                return new Color(0.78f, 0.6f, 0.62f);
            }

            return Constants.leveltype == LevelType.grass ? Color.white : new Color(0.66f, 0.68f, 0.78f);
        }

        // Clarões fracos e longe, em lugares sorteados, para a tempestade não ficar parada fora da mira.
        private void Rumble()
        {
            for (int i = 0; i < 2; i++)
            {
                int every = 97 + 34 * i;
                int age = time % every;
                float x = Mathf.Lerp(view.xMin, view.xMax, Noise.Hash(time / every, i, 71));
                float again = age < 9 ? 0f : 0.8f * Mathf.Exp(-(age - 9) / 10f);
                float power = 0.42f * Noise.Hash(time / every, i, 72) * (Mathf.Exp(-age / 4f) + again);
                spots.Add(new Spot(x, 9f, 0f, new Color(0.8f, 0.92f, 1f, power)));
            }
        }

        private void Put(int index, float x, float u, float bottom, float top, Color color)
        {
            vertices[index] = new Vector3(x, bottom);
            vertices[index + 1] = new Vector3(x, top);
            uv[index] = new Vector2(u, 0f);
            uv[index + 1] = new Vector2(u, 1f);
            colors[index] = color;
            colors[index + 1] = color;
        }

        // O céu escurece embaixo das nuvens. Usa um ponto do desenho delas onde é tudo tinta.
        private void Shade()
        {
            int first = vertices.Length - Corners;
            float top = view.yMax + Margin * Scale;
            float bottom = view.yMax - 30f * Scale;
            var dark = new Color(0.2f, 0.22f, 0.4f, 0.55f * Mathf.Clamp01(places[0]));
            var clear = new Color(dark.r, dark.g, dark.b, 0f);
            for (int i = 0; i < Corners; i++)
            {
                float x = i < 2 ? view.xMin - Margin * Scale : view.xMax + Margin * Scale;
                vertices[first + i] = new Vector3(x, i % 2 == 0 ? bottom : top);
                uv[first + i] = new Vector2(0.5f, 0.95f);
                colors[first + i] = i % 2 == 0 ? clear : dark;
            }
        }

        // A luz de todos os que estão perto deste ponto e quanto a nuvem pesa nele.
        private (Color Light, float Sink) At(float x)
        {
            var light = new Color(0f, 0f, 0f, 0f);
            float sink = 0f;
            foreach (Spot spot in spots)
            {
                float away = (x - spot.X) / (spot.Reach * Scale);
                float near = Mathf.Exp(-away * away);
                float amount = spot.Light.a * near;
                light += new Color(spot.Light.r * amount, spot.Light.g * amount, spot.Light.b * amount, amount);
                sink = Mathf.Max(sink, spot.Sink * near);
            }

            return (light.a <= 0f ? light : new Color(light.r / light.a, light.g / light.a, light.b / light.a, Mathf.Clamp01(light.a)), sink);
        }

        // Um passo da partida.
        private void Swing(float target)
        {
            const float Step = 1f / StormClock.Second;
            for (int i = 0; i < layers.Length; i++)
            {
                float pull = layers[i].Pull;
                speeds[i] += ((target - places[i]) * pull - speeds[i] * 1.5f * Mathf.Sqrt(pull)) * Step;
                places[i] += speeds[i] * Step;
            }
        }

        // Onde começa o desenho da camada, embaixo.
        private float Bottom(int index)
        {
            Layer layer = layers[index];
            float breath = 0.15f * Mathf.Sin(time * 0.016f + layer.Start);
            return view.yMax + (breath - Mathf.LerpUnclamped(1f, Depth + layer.Drop, places[index])) * Scale;
        }

        private void Build(Transform root)
        {
            var node = new GameObject("nuvens da tempestade") { layer = LayerMask.NameToLayer("Sky") };
            node.transform.SetParent(root, true);
            mesh = new Mesh();
            mesh.MarkDynamic();
            mesh.SetVertices(vertices);
            mesh.subMeshCount = materials.Length;
            for (int i = 0; i < materials.Length; i++)
            {
                // Uma malha só: quem decide a ordem das camadas é a fila de cada material.
                materials[i] = new Material(Shader.Find("Sprites/Default"))
                {
                    mainTexture = i % 2 == 0 ? clouds : glow,
                    renderQueue = 3000 + i,
                };
                mesh.SetTriangles(Triangles(i), i);
            }

            // A tela inteira sempre: não há o que calcular a cada quadro.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2000f, 2000f, 1f));
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.sortingLayerName = "background";
            renderer.sortingOrder = -500;
        }

        private static int[] Triangles(int sheet)
        {
            var indices = new List<int>();
            if (sheet == 0)
            {
                Square(Row * layers.Length * 2);
            }

            for (int i = 0; i < Columns; i++)
            {
                Square(Row * sheet + i * 2);
            }

            return indices.ToArray();

            void Square(int first)
            {
                indices.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }
        }
    }
}
