using System;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O mar de lava. A água do jogo é uma tela plana que mostra, de cabeça para baixo e com ondas, o que a câmera do céu vê. Aqui
    // essa câmera passa a ver um chão em perspectiva, já de cabeça para baixo: as ondas e os círculos em volta das plataformas
    // continuam sendo os do jogo, em cima da lava.
    //
    // Os shaders do jogo ignoram o deslocamento da textura, então quem anda são as coordenadas de cada ponto da malha.
    internal sealed class LavaSea : MonoBehaviour
    {
        // Altura do horizonte na tela, e quanto abaixo dele as plataformas tocam a lava.
        public const float Horizon = 2.25f;
        internal const float Shore = 13.45f;

        // Placas por unidade de largura e por unidade de fundo, medidas na linha das plataformas: cada uma tem ali uns 5 x 1,2.
        internal const float Across = 2.7f;
        internal const float Away = 150f;

        private const float Nearest = 26f;
        private const float Farthest = 0.12f;
        private const float HalfWidth = 112f;
        private const int Rows = 48;
        private const int Columns = 33;

        private Camera view;
        private Layer molten;
        private Layer crust;
        private float time;

        public static LavaSea Create(Camera view, int layer, Material material, Texture molten, Texture crust)
        {
            // Ao lado da câmera, e não dentro dela: ela só vai para o lugar certo no fim do primeiro quadro.
            var sea = new GameObject("lava") { layer = layer }.AddComponent<LavaSea>();
            sea.view = view;
            sea.transform.SetParent(view.transform.parent, false);
            sea.transform.position = new Vector3(0f, Horizon, -94f);

            // Perto do horizonte as placas ficam menores que um pixel: ali só se vê a lava e o ar quente.
            sea.molten = new Layer(sea.transform, "derretida", material, molten, -902, away => Color.Lerp(new Color(1f, 0.93f, 0.86f), new Color(0.86f, 0.74f, 0.74f), away / Nearest));
            sea.crust = new Layer(sea.transform, "crosta", material, crust, -901, away => new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, (away - 1f) / 8f)));
            AddHaze(sea.transform, material);
            return sea;
        }

        private void Update()
        {
            if (GameTime.IsTimeStopped())
            {
                return;
            }

            // O fim da lava fica sempre na frente da câmera, e as placas perto das plataformas não saem do lugar quando ela anda.
            float center = view.transform.position.x;
            transform.position = new Vector3(center, Horizon, transform.position.z);
            float shift = center * Across / Shore;
            time += Time.deltaTime;
            molten.Move(shift + time * 0.06f, time * -0.11f, time * 0.7f, 0.16f);
            crust.Move(shift + time * 0.022f, time * -0.035f, time * 0.45f, 0.07f);
        }

        // Faixa de ar quente que esconde o fim da lava e a emenda com o céu.
        private static void AddHaze(Transform sea, Material material)
        {
            const int Steps = 12;
            const float Height = 9f;
            var vertices = new Vector3[(Steps + 1) * 2];
            var colors = new Color[vertices.Length];
            var triangles = new int[Steps * 6];
            for (int i = 0; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                Color color = Color.Lerp(new Color(1f, 0.8f, 0.44f), new Color(1f, 0.6f, 0.24f), t);
                color.a = 0.95f * Mathf.Pow(1f - t, 1.5f);
                for (int side = 0; side < 2; side++)
                {
                    vertices[i * 2 + side] = new Vector3(side == 0 ? -HalfWidth : HalfWidth, t * Height, 0f);
                    colors[i * 2 + side] = color;
                }

                if (i < Steps)
                {
                    new[] { 0, 2, 1, 1, 2, 3 }.CopyTo(triangles, i * 6);
                    for (int corner = 0; corner < 6; corner++)
                    {
                        triangles[i * 6 + corner] += i * 2;
                    }
                }
            }

            Show(sea, "ar quente", material, Texture2D.whiteTexture, -900, new Mesh { vertices = vertices, colors = colors, uv = new Vector2[vertices.Length], triangles = triangles });
        }

        private static void Show(Transform sea, string name, Material material, Texture texture, int order, Mesh mesh)
        {
            var node = new GameObject(name) { layer = sea.gameObject.layer };
            node.transform.SetParent(sea, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(material) { mainTexture = texture };
            renderer.sortingLayerName = "background";
            renderer.sortingOrder = order;
        }

        // Um chão visto em perspectiva: cada fileira guarda a que distância do horizonte está, e as de longe ficam mais juntas.
        private sealed class Layer
        {
            private readonly Mesh mesh;
            private readonly Vector2[] plates = new Vector2[Rows * Columns];
            private readonly Vector2[] moved = new Vector2[Rows * Columns];

            public Layer(Transform sea, string name, Material material, Texture texture, int order, Func<float, Color> colorAt)
            {
                var vertices = new Vector3[Rows * Columns];
                var colors = new Color[Rows * Columns];
                var triangles = new int[(Rows - 1) * (Columns - 1) * 6];
                for (int row = 0; row < Rows; row++)
                {
                    float below = Farthest * Mathf.Pow(Nearest / Farthest, row / (Rows - 1f));
                    for (int column = 0; column < Columns; column++)
                    {
                        int index = row * Columns + column;
                        float x = HalfWidth * (column / (Columns - 1f) * 2f - 1f);
                        vertices[index] = new Vector3(x, below, 0f);
                        colors[index] = colorAt(below);
                        plates[index] = new Vector2(x * Across / below, Away / below);
                        if (row > 0 && column > 0)
                        {
                            int corner = ((row - 1) * (Columns - 1) + column - 1) * 6;
                            triangles[corner] = index - Columns - 1;
                            triangles[corner + 1] = triangles[corner + 4] = index - 1;
                            triangles[corner + 2] = triangles[corner + 3] = index - Columns;
                            triangles[corner + 5] = index;
                        }
                    }
                }

                mesh = new Mesh { vertices = vertices, colors = colors, triangles = triangles };
                mesh.MarkDynamic();
                Move(0f, 0f, 0f, 0f);
                Show(sea, name, material, texture, order, mesh);
            }

            // Anda tudo junto e balança cada pedaço num tempo diferente. As medidas são em placas.
            public void Move(float sideways, float forward, float phase, float sway)
            {
                sideways %= LavaArt.Plates;
                forward %= LavaArt.Plates;
                for (int i = 0; i < plates.Length; i++)
                {
                    Vector2 plate = plates[i];
                    float x = plate.x + sideways + Mathf.Sin(phase + plate.y * 0.9f) * sway;
                    float y = plate.y + forward + Mathf.Sin(phase * 0.8f + plate.x * 0.7f) * sway;
                    moved[i] = new Vector2(x / LavaArt.Plates, y / LavaArt.Plates);
                }

                mesh.uv = moved;
            }
        }
    }
}
