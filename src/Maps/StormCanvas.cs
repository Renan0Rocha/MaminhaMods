using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Um único desenho por quadro, mesmo com vários raios. As posições já estão em coordenadas do mundo.
    internal sealed class StormCanvas
    {
        private static readonly Task<Picture> Art;
        private static readonly Rect Stripe = new Rect(160, 2, 64, 124);
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private Mesh mesh;
        private MeshRenderer renderer;
        private Material material;
        private Texture2D texture;

        // Inicia a ilustração na abertura da primeira rodada, antes de aparecer o primeiro aviso.
        static StormCanvas() => Art = StormArt.Draw();

        public void Clear()
        {
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            indices.Clear();
        }

        public void Show(Transform root)
        {
            if (vertices.Count == 0)
            {
                if (renderer != null) renderer.enabled = false;
                return;
            }

            if (mesh == null)
            {
                if (!Art.IsCompleted) return;
                Picture picture = Art.Result;
                texture = new Texture2D(picture.Width, picture.Height, TextureFormat.RGBA32, true)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear
                };
                texture.SetPixelData(picture.Pixels, 0);
                texture.Apply(true, true);
                material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
                var node = new GameObject("tempestade");
                node.transform.SetParent(root, true);
                mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.MarkDynamic();
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.sortingLayerName = "explosion";
                renderer.sortingOrder = 20;
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            renderer.enabled = true;
        }

        public void Cloud(Vector2 p, float width, bool lethal)
        {
            float y = lethal ? 256 : 128;
            Box(p, width, width * .5f, Color.white, new Rect(2, y + 2, 252, 124));
        }

        public void Glow(Vector2 p, float w, float h, Color color) =>
            Box(p, w, h, color, new Rect(2, 2, 124, 124));

        private void Box(Vector2 p, float w, float h, Color color, Rect area)
        {
            Vector2 side = new Vector2(w * .5f, 0);
            Vector2 up = new Vector2(0, h * .5f);
            Quad(p - side, p + side, up, up, color, area);
        }

        public void Stroke(Vector2 a, Vector2 b, float width, Color color, float taper = 1, bool soft = false)
        {
            Vector2 d = (b - a).normalized;
            Vector2 normal = new Vector2(-d.y, d.x) * (width * .5f);
            Vector2 cap = d * (width * (soft ? .03f : .18f));
            Quad(a - cap, b + cap * taper, normal, normal * taper, color,
                soft ? new Rect(64, 2, 0, 124) : Stripe);
        }

        // As duas bordas se encontram na bissetriz de cada curva, sem lacunas entre os segmentos.
        public void Ribbon(Vector2[] path, int last, float width, Color color)
        {
            Vector2 side = Vector2.Perpendicular(path[1] - path[0]).normalized * (.5f * width);
            for (int i = 1; i <= last; i++)
            {
                Vector2 normal = Vector2.Perpendicular(path[i] - path[i - 1]).normalized;
                Vector2 next = i == last ? normal : Vector2.Perpendicular(path[i + 1] - path[i]).normalized;
                Vector2 bisector = (normal + next).normalized;
                Vector2 end = bisector * (.5f * width / Mathf.Max(.62f, Vector2.Dot(bisector, normal)));
                Quad(path[i - 1], path[i], side, end, color, Stripe);
                side = end;
            }
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 left, Vector2 right, Color color, Rect area)
        {
            int i = vertices.Count;
            vertices.Add(a - left);
            vertices.Add(a + left);
            vertices.Add(b - right);
            vertices.Add(b + right);
            uv.Add(new Vector2(area.xMin / 256, area.yMin / 384));
            uv.Add(new Vector2(area.xMin / 256, area.yMax / 384));
            uv.Add(new Vector2(area.xMax / 256, area.yMin / 384));
            uv.Add(new Vector2(area.xMax / 256, area.yMax / 384));
            Color32 tint = color;
            for (int j = 0; j < 4; j++) colors.Add(tint);
            indices.Add(i);
            indices.Add(i + 1);
            indices.Add(i + 2);
            indices.Add(i + 2);
            indices.Add(i + 1);
            indices.Add(i + 3);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(texture);
            Object.Destroy(material);
        }
    }
}
