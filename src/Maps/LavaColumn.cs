using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Uma coluna de lava em pé, com a cabeça arredondada. A malha é refeita a cada quadro, e a lava corre por dentro dela porque quem
    // anda são as coordenadas da textura: os shaders do jogo ignoram o deslocamento dela.
    internal sealed class LavaColumn
    {
        // Quanto a coluna pode ir para o lado quando balança.
        public const float Sway = 0.22f;

        private const int HeadRows = 14;
        private const int Rows = HeadRows + 40;

        private readonly Mesh mesh = new Mesh();
        private readonly MeshRenderer renderer;
        private readonly Vector3[] vertices = new Vector3[Rows * 2];
        private readonly Vector2[] places = new Vector2[Rows * 2];
        private readonly Color[] colors = new Color[Rows * 2];

        public LavaColumn(Transform parent, string name, Material material, Texture texture, int order)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(material) { mainTexture = texture };
            renderer.sortingLayerName = "explosion";
            renderer.sortingOrder = order;
            renderer.enabled = false;

            var triangles = new int[(Rows - 1) * 6];
            for (int row = 0; row < Rows - 1; row++)
            {
                int corner = row * 6;
                triangles[corner] = row * 2;
                triangles[corner + 1] = triangles[corner + 4] = row * 2 + 2;
                triangles[corner + 2] = triangles[corner + 3] = row * 2 + 1;
                triangles[corner + 5] = row * 2 + 3;
            }

            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
        }

        // De cabeça para baixo: cai de top até bottom, com a ponta arredondada embaixo.
        public void Drop(float x, float top, float bottom, float halfWidth, float flow, float time, Color tint) =>
            Shape(x, -top, -bottom, halfWidth, flow, time, tint, -1f);

        public void Hide() => renderer.enabled = false;

        // flow: quanto a lava já correu para cima, em unidades. time: segundos, só para o balanço.
        public void Show(float x, float foot, float top, float halfWidth, float flow, float time, Color tint) =>
            Shape(x, foot, top, halfWidth, flow, time, tint, 1f);

        private void Shape(float x, float foot, float top, float halfWidth, float flow, float time, Color tint, float up)
        {
            float height = top - foot;
            if (height < 0.05f)
            {
                Hide();
                return;
            }

            float head = Mathf.Min(halfWidth * 1.2f, height * 0.9f);
            for (int row = 0; row < Rows; row++)
            {
                // Da cabeça para o pé: as primeiras fileiras acompanham a curva dela, as outras se dividem no resto.
                float below;
                float width;
                if (row < HeadRows)
                {
                    float angle = row / (HeadRows - 1f) * Mathf.PI * 0.5f;
                    below = head * (1f - Mathf.Cos(angle));
                    width = Mathf.Sin(angle);
                }
                else
                {
                    below = Mathf.Lerp(head, height, (row - HeadRows + 1f) / (Rows - HeadRows));
                    width = 1f;
                }

                float y = top - below;
                float above = height - below;
                float neck = (below - head) / head;
                width *= halfWidth * (1f + 0.1f * Mathf.Exp(-neck * neck * 2f) + 0.3f * Mathf.Exp(-above / 1.5f));
                float middle = x + Sway * Mathf.Sin(y * 0.42f - time * 19f) * Mathf.Clamp01(above / 6f);

                vertices[row * 2] = new Vector3(middle - width, y * up, 0f);
                vertices[row * 2 + 1] = new Vector3(middle + width, y * up, 0f);
                float place = (y - flow % GeyserArt.FlowHeight) / GeyserArt.FlowHeight;
                places[row * 2] = new Vector2(0f, place);
                places[row * 2 + 1] = new Vector2(1f, place);

                // O pé se mistura com o mar.
                Color color = tint;
                color.a *= Mathf.Clamp01(above / 1.1f);
                colors[row * 2] = colors[row * 2 + 1] = color;
            }

            mesh.vertices = vertices;
            mesh.uv = places;
            mesh.colors = colors;
            mesh.RecalculateBounds();
            renderer.enabled = true;
        }
    }
}
