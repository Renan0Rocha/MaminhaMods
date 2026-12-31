using System;
using System.Collections.Generic;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // As cores de um raio, da mais clara para a mais escura. Bolt é a do raio inteiro.
    internal sealed class StormColors
    {
        public readonly Color Bolt;
        public readonly Color[] Hit;

        public StormColors(Color light, Color bolt, Color dark)
        {
            Bolt = bolt;
            Hit = new[] { Color.white, light, bolt, dark };
        }
    }

    // O raio do próprio jogo: as figuras, os materiais e o brilho são os da bobina de Tesla, e o estouro é o de um laser que acerta
    // alguma coisa. Os objetos prontos de lá não servem, porque machucam e fazem parte da simulação: daqui saem só as figuras.
    internal sealed class StormBolts
    {
        // Cada quadro das animações dura quatro passos da partida, como no jogo.
        public const int FrameTicks = 4;

        // Um raio do jogo tem 20,48 de comprimento e se repete sem emenda. Cortado em quatro, serve para qualquer distância sem
        // espremer o zigue-zague.
        private const int Cuts = 4;
        private const float Cell = 20.48f / Cuts;

        private static readonly int scale = Shader.PropertyToID("_Scale");
        private static readonly int lowest = Shader.PropertyToID("_UVYMin");
        private static readonly int highest = Shader.PropertyToID("_UVYMax");

        private readonly List<Pool> pools = new List<Pool>();
        private readonly Pool[] hits = new Pool[4];
        private readonly SpriteFrame[][] hitFrames = new SpriteFrame[4][];
        private readonly Dictionary<(int Frame, int Cells), Sprite> parts = new Dictionary<(int, int), Sprite>();
        private Pool bolts;
        private Pool orbs;
        private Pool flares;
        private SpriteFrame[] lightning;
        private SpriteFrame[] opening;
        private SpriteFrame[] closing;
        private SpriteFrame[] spinning;
        private Sprite flare;
        private bool looked;

        // Falso se uma versão nova do jogo mudou essas peças de lugar.
        public bool Found { get; private set; }

        public void Begin(Transform root)
        {
            if (looked)
            {
                return;
            }

            looked = true;
            try
            {
                Find(root);
                Found = true;
            }
            catch (Exception exception)
            {
                Plugin.Log.LogWarning($"O raio do jogo não foi encontrado, e o da tempestade fica mais simples: {exception.Message}");
            }
        }

        // De um ponto ao outro. frame: o lugar na animação do jogo.
        public void Bolt(Vector2 from, Vector2 to, int frame, float thickness, Color color, bool mirrored = false)
        {
            Vector2 way = to - from;
            float length = way.magnitude;
            if (!Found || length < 0.01f)
            {
                return;
            }

            int cells = Mathf.Max(1, Mathf.RoundToInt(length / Cell));
            float stretch = length / (cells * Cell);
            float angle = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
            for (int first = 0; first < cells; first += Cuts)
            {
                int count = Mathf.Min(Cuts, cells - first);
                SpriteRenderer piece = bolts.Take(Part(frame, count), from + way * ((first + count * 0.5f) / cells), angle, color);
                piece.transform.localScale = new Vector3(stretch, mirrored ? -thickness : thickness, 1f);

                // O que o jogo conta ao material a cada quadro: sem isso, o brilho sai cortado ou esticado.
                Rect area = piece.sprite.textureRect;
                float height = piece.sprite.texture.height;
                piece.sharedMaterial.SetFloat(scale, stretch);
                piece.sharedMaterial.SetFloat(lowest, area.yMin / height);
                piece.sharedMaterial.SetFloat(highest, area.yMax / height);
            }
        }

        // A bola de carga: um redemoinho que cresce e gira e, com a mira travada (locked, os passos desde então), se fecha em uma bola
        // cheia.
        public void Orb(Vector2 center, float size, int age, int locked, Color color)
        {
            if (!Found)
            {
                return;
            }

            SpriteFrame frame;
            float angle = 0f;
            if (locked >= 0)
            {
                frame = At(closing, locked) ?? At(spinning, (locked - Ticks(closing)) % Ticks(spinning)).Value;
            }
            else
            {
                // O jogo só tem o redemoinho nascendo: os dois últimos quadros dele se alternam enquanto ele gira.
                int spin = Math.Max(0, age - Ticks(opening));
                frame = At(opening, age) ?? opening[opening.Length - 1 - spin / FrameTicks % 2];
                angle = -8f * spin;
            }

            if (frame.sprite != null)
            {
                orbs.Take(frame.sprite, center, angle, color).transform.localScale = new Vector3(size, size, 1f);
            }
        }

        // O clarão em volta. Tamanho 1 é o da bobina.
        public void Flare(Vector2 center, float size, Color color)
        {
            if (Found && size > 0f)
            {
                flares.Take(flare, center, 0f, color).transform.localScale = flares.Model.transform.localScale * size;
            }
        }

        // O estouro onde o raio bate, com as pontas para cima.
        public void Hit(Vector2 point, float size, int age, StormColors colors)
        {
            for (int i = 0; Found && i < hits.Length; i++)
            {
                if (At(hitFrames[i], age) is SpriteFrame frame)
                {
                    hits[i].Take(frame.sprite, point, -90f, colors.Hit[i]).transform.localScale = new Vector3(size, size, 1f);
                }
            }
        }

        // O que não foi usado neste quadro some.
        public void End()
        {
            foreach (Pool pool in pools)
            {
                pool.Rest();
            }
        }

        public void Dispose()
        {
            foreach (Pool pool in pools)
            {
                pool.Dispose();
            }

            foreach (Sprite part in parts.Values)
            {
                UnityEngine.Object.Destroy(part);
            }
        }

        private void Find(Transform root)
        {
            GameObject coil = SteamManager.instance.abilityIconsFull.sprites.Find(icon => icon.name == "Tesla coil").associatedGameObject;
            SimpleSparkNode node = coil.GetComponent<PlaceSparkNode>().plantablePrefab.GetComponent<SimpleSparkNode>();
            StretchableLightning chain = node.lightningPrefab.GetComponent<StretchableLightning>();
            lightning = chain.animData.GetAnimation("lightning1");
            opening = node.OrbAnimationData.GetAnimation("EnterOrb");
            closing = node.OrbAnimationData.GetAnimation("TransitionOrb");
            spinning = node.OrbAnimationData.GetAnimation("LoopOrb");
            flare = node.LitOrbs[1].sprite;
            bolts = Add(chain.GetComponent<SpriteRenderer>(), -1);
            orbs = Add(node.LitOrbs[0], 0);
            flares = Add(node.LitOrbs[1], -2);

            BeamHitAnim hit = DetPhysics.Get().hitEffectPrefab;
            SimpleSpriteAnimator[] layers = { hit.white, hit.yellow, hit.orange, hit.red };
            for (int i = 0; i < layers.Length; i++)
            {
                hitFrames[i] = layers[i].animData.GetAnimation(layers[i].animationToPlay);
                hits[i] = Add(layers[i].GetComponent<SpriteRenderer>(), layers.Length - i);
            }

            Pool Add(SpriteRenderer model, int order)
            {
                var pool = new Pool(root, model, order);
                pools.Add(pool);
                return pool;
            }
        }

        // O começo de um quadro do raio, com tantos quartos dele.
        private Sprite Part(int frame, int cells)
        {
            Sprite whole = lightning[frame].sprite;
            if (cells == Cuts)
            {
                return whole;
            }

            if (!parts.TryGetValue((frame, cells), out Sprite part))
            {
                Rect area = whole.textureRect;
                area.width *= cells / (float)Cuts;
                part = Sprite.Create(whole.texture, area, new Vector2(0.5f, 0.5f), whole.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                parts.Add((frame, cells), part);
            }

            return part;
        }

        private static int Ticks(SpriteFrame[] frames)
        {
            int ticks = 0;
            foreach (SpriteFrame frame in frames)
            {
                ticks += Math.Abs(frame.frameDuration);
            }

            return ticks;
        }

        // Nada depois do fim da animação.
        private static SpriteFrame? At(SpriteFrame[] frames, int age)
        {
            foreach (SpriteFrame frame in frames)
            {
                age -= Math.Abs(frame.frameDuration);
                if (age < 0)
                {
                    return frame;
                }
            }

            return null;
        }

        // Figuras iguais a um modelo do jogo, usadas de novo a cada quadro.
        private sealed class Pool
        {
            public readonly SpriteRenderer Model;
            private readonly List<SpriteRenderer> made = new List<SpriteRenderer>();
            private readonly Transform root;
            private readonly int order;
            private int used;

            public Pool(Transform root, SpriteRenderer model, int order)
            {
                this.root = root;
                this.order = order;
                Model = model;
            }

            public SpriteRenderer Take(Sprite sprite, Vector2 place, float angle, Color color)
            {
                if (used == made.Count)
                {
                    made.Add(Copy());
                }

                SpriteRenderer figure = made[used++];
                figure.sprite = sprite;
                figure.color = color;
                figure.enabled = true;
                figure.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, 0f, angle));
                return figure;
            }

            public void Rest()
            {
                for (int i = used; i < made.Count; i++)
                {
                    made[i].enabled = false;
                }

                used = 0;
            }

            public void Dispose()
            {
                foreach (SpriteRenderer figure in made)
                {
                    if (figure != null)
                    {
                        UnityEngine.Object.Destroy(figure.sharedMaterial);
                    }
                }
            }

            private SpriteRenderer Copy()
            {
                var node = new GameObject(Model.name) { layer = LayerMask.NameToLayer("Explosion") };
                node.transform.SetParent(root, false);
                SpriteRenderer figure = node.AddComponent<SpriteRenderer>();
                figure.sharedMaterial = new Material(Model.sharedMaterial);
                figure.maskInteraction = Model.maskInteraction;

                // Na frente das plataformas e atrás de quem joga.
                figure.sortingLayerName = "effect";
                figure.sortingOrder = order;
                return figure;
            }
        }
    }
}
