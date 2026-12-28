using System.Linq;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O brilho onde as pedras encostam na lava. Só lê o lugar de cada uma, a cada quadro: acompanha a pedra que balança, afunda na
    // morte súbita ou muda de tamanho.
    internal sealed class LavaShore : MonoBehaviour
    {
        private Contact[] contacts;

        public static void Create(Transform parent, StickyRoundedRectangle[] grounds, LavaRock[] rocks, LavaMover[] movers, Sprite glow)
        {
            var shore = new GameObject("beira da lava").AddComponent<LavaShore>();
            shore.transform.SetParent(parent, false);
            shore.contacts = new Contact[grounds.Length];
            for (int i = 0; i < grounds.Length; i++)
            {
                shore.contacts[i] = new Contact(shore.transform, grounds[i].GetComponent<SpriteRenderer>(), rocks[i],
                    movers.FirstOrDefault(mover => mover.Rock == grounds[i])?.Swell, glow);
            }
        }

        private void LateUpdate()
        {
            float level = (float)Constants.WATER_HEIGHT;
            for (int i = 0; i < contacts.Length; i++)
            {
                contacts[i].Follow(level, 0.86f + 0.14f * Mathf.Sin(Time.time * 1.7f + i * 2f));
            }
        }

        private sealed class Contact
        {
            private const int CornerPoints = 7;

            private readonly SpriteRenderer rock;
            private readonly SpriteRenderer glow;
            private readonly Vector2[] outline;
            private readonly RockSwell swell;
            private readonly float halfWidth;

            public Contact(Transform parent, SpriteRenderer rock, LavaRock shape, RockSwell swell, Sprite sprite)
            {
                this.rock = rock;
                this.swell = swell;
                halfWidth = (float)shape.HalfWidth;
                outline = Outline((float)shape.HalfWidth, (float)shape.HalfHeight, (float)shape.Radius);
                glow = new GameObject(rock.name).AddComponent<SpriteRenderer>();
                glow.transform.SetParent(parent, false);
                glow.sprite = sprite;
                glow.drawMode = SpriteDrawMode.Tiled;
                glow.sortingLayerID = rock.sortingLayerID;

                // Por cima das pedras e atrás dos jogadores.
                glow.sortingOrder = rock.sortingOrder + 3;
            }

            public void Follow(float level, float strength)
            {
                bool touches = rock != null && rock.enabled && rock.gameObject.activeInHierarchy;
                float left = float.MaxValue;
                float right = float.MinValue;
                if (touches)
                {
                    Matrix4x4 place = rock.transform.localToWorldMatrix;
                    float wider = swell != null ? (float)swell.HalfWidth - halfWidth : 0f;
                    Vector2 last = place.MultiplyPoint3x4(Widen(outline[outline.Length - 1], wider));
                    foreach (Vector2 corner in outline)
                    {
                        Vector2 point = place.MultiplyPoint3x4(Widen(corner, wider));
                        if (point.y < level != last.y < level)
                        {
                            float x = Mathf.Lerp(last.x, point.x, (level - last.y) / (point.y - last.y));
                            left = Mathf.Min(left, x);
                            right = Mathf.Max(right, x);
                        }

                        last = point;
                    }
                }

                glow.enabled = left < right;
                if (glow.enabled)
                {
                    glow.transform.position = new Vector3((left + right) * 0.5f, level - LavaArt.ShoreDepth + LavaArt.ShoreHeight * 0.5f, 0f);
                    glow.size = new Vector2(right - left + LavaArt.ShoreEnd * 2f, LavaArt.ShoreHeight);
                    glow.color = new Color(1f, 1f, 1f, strength);
                }
            }

            private static Vector2 Widen(Vector2 corner, float wider) => new Vector2(corner.x + Mathf.Sign(corner.x) * wider, corner.y);

            // A pedra é um retângulo com uma volta de raio radius por fora.
            private static Vector2[] Outline(float halfWidth, float halfHeight, float radius)
            {
                var points = new Vector2[4 * CornerPoints];
                for (int i = 0; i < points.Length; i++)
                {
                    int corner = i / CornerPoints;
                    float angle = (corner + i % CornerPoints / (CornerPoints - 1f)) * Mathf.PI * 0.5f;
                    float x = corner == 0 || corner == 3 ? halfWidth : -halfWidth;
                    float y = corner < 2 ? halfHeight : -halfHeight;
                    points[i] = new Vector2(x + Mathf.Cos(angle) * radius, y + Mathf.Sin(angle) * radius);
                }

                return points;
            }
        }
    }
}
