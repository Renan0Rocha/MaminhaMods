using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // A lava que sobe na frente das pedras, e a marca de até onde ela vai chegar. Só lê LavaTide. É a parte de perto do mar (LavaSea),
    // com as mesmas placas em perspectiva, que sobe com a maré.
    internal sealed class LavaTideLook : MonoBehaviour
    {
        private const int Columns = 65;
        private const float HalfWidth = 120f;

        // Quanto cada fileira de pontos está abaixo da crista: a última passa do fundo da tela com a maré cheia.
        private static readonly float[] depths = { 0f, 0.35f, 0.8f, 1.5f, 2.6f, 4f, 6f, 8.5f, 11.5f, 15f, 19f, 24f, 30f, 38f, 50f };

        private readonly Vector3[] vertices = new Vector3[Columns * depths.Length];

        private LavaTide tide;
        private Layer molten;
        private Layer crust;
        private LineRenderer mark;
        private bool warned;
        private float time;

        public static void Create(Transform parent, LavaTide tide, SpriteRenderer rock, Material material, Texture molten, Texture crust)
        {
            LavaTideLook look = new GameObject("maré de lava").AddComponent<LavaTideLook>();
            look.transform.SetParent(parent, false);
            look.transform.position = Vector3.zero;
            look.tide = tide;

            // Por cima das pedras, atrás dos jogadores e do brilho da beira. Na crista ainda não há crosta: é um fio de lava viva.
            look.molten = new Layer(look.transform, "derretida", rock, 1, material, molten,
                depth => Color.Lerp(new Color(1f, 1f, 0.9f), new Color(0.92f, 0.82f, 0.79f), depth / 6f));
            look.crust = new Layer(look.transform, "crosta", rock, 2, material, crust, depth => new Color(1f, 1f, 1f, Mathf.Clamp01((depth - 0.3f) / 1.4f)));

            var line = new GameObject("marca da maré");
            line.transform.SetParent(look.transform, false);
            look.mark = line.AddComponent<LineRenderer>();
            look.mark.sharedMaterial = new Material(material) { mainTexture = Texture2D.whiteTexture };
            look.mark.useWorldSpace = true;
            look.mark.widthMultiplier = 0.45f;
            look.mark.sortingLayerID = rock.sortingLayerID;
            look.mark.sortingOrder = rock.sortingOrder - 1;
            float top = (float)(LavaWater.Base + LavaTide.Height);
            look.mark.positionCount = 2;
            look.mark.SetPositions(new[] { new Vector3(-HalfWidth, top), new Vector3(HalfWidth, top) });
            look.mark.enabled = false;
        }

        private void LateUpdate()
        {
            if (!GameTime.IsTimeStopped())
            {
                time += Time.deltaTime;
            }

            GeyserStage stage = tide.Clock.Stage;
            bool warns = stage == GeyserStage.Warning;
            if (warns && !warned)
            {
                LavaSounds.Play(LavaSound.Warning);
            }

            warned = warns;
            mark.enabled = warns || stage == GeyserStage.Rising;
            if (mark.enabled)
            {
                mark.startColor = mark.endColor = new Color(1f, 0.25f, 0.1f, 0.5f + 0.4f * Mathf.Sin(time * 14f));
            }

            bool high = LavaWater.Raised > Fix.Zero;
            molten.Show(high);
            crust.Show(high);
            if (high)
            {
                Rise((float)Constants.WATER_HEIGHT);
                molten.Move(vertices, time * 0.06f, time * -0.11f, time * 0.7f, 0.16f);
                crust.Move(vertices, time * 0.022f, time * -0.035f, time * 0.45f, 0.07f);
            }
        }

        private void OnDestroy()
        {
            molten?.Destroy();
            crust?.Destroy();
        }

        private void Rise(float level)
        {
            for (int column = 0; column < Columns; column++)
            {
                float x = HalfWidth * (column / (Columns - 1f) * 2f - 1f);
                float wave = 0.16f * Mathf.Sin(x * 0.45f + time * 1.9f) + 0.1f * Mathf.Sin(x * 0.8f - time * 2.7f);
                for (int row = 0; row < depths.Length; row++)
                {
                    vertices[row * Columns + column] = new Vector3(x, level - depths[row] + wave / (1f + depths[row]), 0f);
                }
            }
        }

        private sealed class Layer
        {
            private readonly Mesh mesh = new Mesh();
            private readonly MeshRenderer renderer;
            private readonly Vector2[] plates = new Vector2[Columns * depths.Length];
            private readonly Vector2[] moved = new Vector2[Columns * depths.Length];

            public Layer(Transform parent, string name, SpriteRenderer rock, int above, Material material, Texture texture, System.Func<float, Color> colorAt)
            {
                var colors = new Color[plates.Length];
                var triangles = new int[(depths.Length - 1) * (Columns - 1) * 6];
                int corner = 0;
                for (int row = 0; row < depths.Length; row++)
                {
                    // Metade do passo do mar: a maré é funda, e com o passo dele as placas de baixo ficariam enormes.
                    float below = LavaSea.Shore + depths[row] * 0.5f;
                    for (int column = 0; column < Columns; column++)
                    {
                        int index = row * Columns + column;
                        colors[index] = colorAt(depths[row]);
                        plates[index] = new Vector2(HalfWidth * (column / (Columns - 1f) * 2f - 1f) * LavaSea.Across / below, LavaSea.Away / below);
                        if (row > 0 && column > 0)
                        {
                            foreach (int point in new[] { index - Columns - 1, index - Columns, index - 1, index - 1, index - Columns, index })
                            {
                                triangles[corner++] = point;
                            }
                        }
                    }
                }

                mesh.MarkDynamic();
                mesh.vertices = new Vector3[plates.Length];
                mesh.colors = colors;
                mesh.triangles = triangles;

                var node = new GameObject(name);
                node.transform.SetParent(parent, false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = new Material(material) { mainTexture = texture };
                renderer.sortingLayerID = rock.sortingLayerID;
                renderer.sortingOrder = rock.sortingOrder + above;
                renderer.enabled = false;
            }

            public void Show(bool visible) => renderer.enabled = visible;

            // O mesmo passeio das placas do mar.
            public void Move(Vector3[] vertices, float sideways, float forward, float phase, float sway)
            {
                for (int i = 0; i < plates.Length; i++)
                {
                    Vector2 plate = plates[i];
                    float x = plate.x + sideways % LavaArt.Plates + Mathf.Sin(phase + plate.y * 0.9f) * sway;
                    float y = plate.y + forward % LavaArt.Plates + Mathf.Sin(phase * 0.8f + plate.x * 0.7f) * sway;
                    moved[i] = new Vector2(x / LavaArt.Plates, y / LavaArt.Plates);
                }

                mesh.vertices = vertices;
                mesh.uv = moved;
                mesh.RecalculateBounds();
            }

            public void Destroy() => Object.Destroy(mesh);
        }
    }
}
