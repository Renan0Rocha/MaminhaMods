using System.Collections.Generic;
using BoplFixedMath;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Só apresentação. Nenhum sorteio ou tempo de tela entra na simulação.
    internal sealed class StormLook
    {
        private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        private readonly List<(int tick, float x, float end, bool absorbed)> flashes =
            new List<(int, float, float, bool)>();
        private static readonly Color Blue = new Color(.22f, .75f, 1f);
        private static readonly Color Ink = new Color(.13f, .11f, .25f);
        private static readonly Color Gold = new Color(1f, .83f, .19f);
        private Transform parent;
        private Texture2D texture;
        private Sprite circle;
        private Sprite pixel;
        private int used;
        private int time;
        private bool warning;
        private bool thunder;

        public void Warn() => warning = true;

        public void Flash(int tick, Fix x, Fix end, bool absorbed)
        {
            flashes.Add((tick, (float)x, (float)end, absorbed));
            thunder = true;
        }

        public void Begin(Transform root, int tick)
        {
            parent = root;
            time = tick;
            used = 0;
            if (thunder) AudioManager.Get().Play("explosion");
            else if (warning) AudioManager.Get().Play("transform2");
            warning = thunder = false;
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var f = flashes[i];
                int age = time - f.tick;
                if (age >= 15)
                {
                    flashes.RemoveAt(i);
                    continue;
                }
                float intensity = 1f - age / 15f;
                var a = new Vector2(f.x, f.end);
                for (int j = 1; j <= 30; j++)
                {
                    var b = new Vector2(f.x + .65f * Mathf.Sin(j * 4.7f + age / 3),
                        Mathf.Lerp(f.end, (float)SceneBounds.BlastZone_YMax, j / 30f));
                    Line(a, b, .65f * intensity, Blue, 20);
                    Line(a, b, .30f * intensity, Color.white, 21);
                    a = b;
                }
                for (int j = 0; j < 10; j++)
                {
                    float r = f.absorbed ? intensity : 1f - intensity;
                    Dot(f.x + 3f * r * Mathf.Cos(j * 2.4f), f.end + r * (2f + 2f * Mathf.Sin(j * 2.4f)),
                        .38f * intensity, .38f * intensity, Gold, 23);
                }
            }
        }

        public void Cloud(Fix aim, Fix height, bool invisible, bool sparks, bool locked)
        {
            float x = (float)aim;
            if (invisible && !locked) x = Mathf.Round(x / 6f) * 6f;
            float y = (invisible ? Mathf.Ceil((float)height / 5f) * 5f : (float)height) + 4.6f;
            float pulse = .1f * Mathf.Sin(time * .16f);
            for (int i = -1; i <= 1; i++)
            {
                float cy = y + (i == 0 ? .5f + pulse : 0f);
                Dot(x + i * 1.25f, cy, 2.9f, 2.1f, Ink, 12);
                Dot(x + i * 1.25f, cy + .08f, 2.6f, 1.75f, locked ? new Color(.33f,.24f,.5f) : new Color(.31f,.32f,.54f), 13);
            }
            if (!sparks) return;
            for (int i = -1; i <= 1; i++)
            {
                var p = new Vector2(x + i * 1.3f, y - .6f + i * pulse);
                Line(p, p + new Vector2(-.3f,-.6f), .18f, Gold, 14);
                Line(p + new Vector2(-.3f,-.6f), p + new Vector2(.2f,-.5f), .18f, Gold, 14);
                Line(p + new Vector2(.2f,-.5f), p + new Vector2(-.2f,-1.2f), .18f, Gold, 14);
            }
            if (locked) Line(new Vector2(x,y-2), new Vector2(x,y-3.2f), .18f, Gold, 11);
        }

        public void Cracks(StickyRoundedRectangle rock, int hits)
        {
            var rr = rock.rr;
            var e = rr.CalcExtents();
            Vector2 center = (Vector2)rr.position;
            Vector2 up = (Vector2)rr.up * (float)(e.y + rr.radius);
            Vector2 right = (Vector2)rr.right * (float)(e.x + rr.radius);
            for (int i = 0; i < hits; i++)
            {
                var p = center + right * (i == 0 ? 0f : i == 1 ? .45f : -.45f);
                Line(p + up, p - right * .1f, .22f, Ink, 8);
                Line(p - right * .1f, p + right * .08f, .22f, Ink, 8);
                Line(p + right * .08f, p - up * .8f, .22f, Ink, 8);
            }
        }

        private void Line(Vector2 a, Vector2 b, float width, Color color, int order)
        {
            var d = b - a;
            Draw((a+b)*.5f, d.magnitude + width*.4f, width, Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg, color, order, false);
        }

        private void Dot(float x, float y, float w, float h, Color color, int order) =>
            Draw(new Vector2(x,y), w, h, 0, color, order, true);

        private void Draw(Vector2 p, float w, float h, float angle, Color color, int order, bool round)
        {
            if (texture == null)
            {
                texture = new Texture2D(48,48,TextureFormat.RGBA32,false);
                for (int i=0; i<48; i++)
                    for (int j=0; j<48; j++)
                        texture.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(23.5f-new Vector2(i-23.5f,j-23.5f).magnitude)));
                texture.Apply();
                circle = Sprite.Create(texture,new Rect(0,0,48,48),Vector2.one*.5f,48);
                pixel = Sprite.Create(texture,new Rect(20,20,8,8),Vector2.one*.5f,8);
            }
            if (used == pool.Count)
            {
                var node = new GameObject("tempestade");
                node.transform.SetParent(parent,false);
                var renderer = node.AddComponent<SpriteRenderer>();
                renderer.sortingLayerName = "explosion";
                pool.Add(renderer);
            }
            var part = pool[used++];
            part.sprite = round ? circle : pixel;
            part.enabled = true;
            part.sortingOrder = order;
            part.color = color;
            part.transform.position = p;
            part.transform.rotation = Quaternion.Euler(0,0,angle);
            part.transform.localScale = new Vector3(w,h,1);
        }

        public void End()
        {
            for (int i=used; i<pool.Count; i++) pool[i].enabled = false;
        }

        public void Clear()
        {
            used = 0;
            End();
        }

        public void Dispose()
        {
            Object.Destroy(circle);
            Object.Destroy(pixel);
            Object.Destroy(texture);
        }
    }
}
