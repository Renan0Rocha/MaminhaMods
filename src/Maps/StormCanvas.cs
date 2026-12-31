using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Traços e clarões soltos, um único desenho por quadro. As posições já estão em coordenadas do mundo.
    internal sealed class StormCanvas
    {
        private const float ArtWidth = 256f;
        private const float ArtHeight = 128f;
        private static readonly Rect Stripe = new Rect(160, 2, 64, 124);
        private static readonly Task<Picture> Art;
        private static Texture2D texture;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private readonly string layer;
        private readonly int order;
        private Mesh mesh;
        private MeshRenderer renderer;
        private Material material;

        // Pinta assim que o jogo abre: o ícone do escudo também passa por esta classe.
        static StormCanvas() => Art = Task.Run(StormArt.Beam);

        public StormCanvas(string layer = "explosion", int order = 20)
        {
            this.layer = layer;
            this.order = order;
        }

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
                if (texture == null) texture = Upload(Art.Result, TextureWrapMode.Clamp);
                material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
                var node = new GameObject("tempestade");
                node.transform.SetParent(root, true);
                mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.MarkDynamic();
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.sortingLayerName = layer;
                renderer.sortingOrder = order;
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            renderer.enabled = true;
        }

        // Fica guardada de uma rodada para a outra: sem o hideFlags, a Unity a apagaria na troca de cena. Só se repete para os lados,
        // senão a beira de cima aparece como um risco na de baixo.
        public static Texture2D Upload(Picture picture, TextureWrapMode sideways)
        {
            var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.RGBA32, true)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapModeU = sideways,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            texture.SetPixelData(picture.Pixels, 0);
            texture.Apply(true, true);
            return texture;
        }

        public void Glow(Vector2 p, float w, float h, Color color)
        {
            Vector2 side = new Vector2(w * .5f, 0);
            Vector2 up = new Vector2(0, h * .5f);
            Quad(p - side, p + side, up, up, color, color, new Rect(2, 2, 124, 124));
        }

        // Uma coluna de luz macia, com uma cor em cada ponta.
        public void Beam(Vector2 a, Vector2 b, float width, Color first, Color last)
        {
            Vector2 d = (b - a).normalized;
            Vector2 normal = new Vector2(-d.y, d.x) * (width * .5f);
            Quad(a, b, normal, normal, first, last, new Rect(64, 2, 0, 124));
        }

        public void Stroke(Vector2 a, Vector2 b, float width, Color color, float taper = 1, bool soft = false)
        {
            Vector2 d = (b - a).normalized;
            Vector2 normal = new Vector2(-d.y, d.x) * (width * .5f);
            Vector2 cap = d * (width * (soft ? .03f : .18f));
            Quad(a - cap, b + cap * taper, normal, normal * taper, color, color,
                soft ? new Rect(64, 2, 0, 124) : Stripe);
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 left, Vector2 right, Color first, Color last, Rect area)
        {
            int i = vertices.Count;
            vertices.Add(a - left);
            vertices.Add(a + left);
            vertices.Add(b - right);
            vertices.Add(b + right);
            uv.Add(new Vector2(area.xMin / ArtWidth, area.yMin / ArtHeight));
            uv.Add(new Vector2(area.xMin / ArtWidth, area.yMax / ArtHeight));
            uv.Add(new Vector2(area.xMax / ArtWidth, area.yMin / ArtHeight));
            uv.Add(new Vector2(area.xMax / ArtWidth, area.yMax / ArtHeight));
            for (int j = 0; j < 4; j++) colors.Add(j < 2 ? first : last);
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
            Object.Destroy(material);
        }
    }
}
