using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // O que se vê e se ouve do gêiser. Só lê o relógio dele (LavaGeyser.Clock) a cada quadro: não decide nada e não encosta na
    // simulação. Os sorteios daqui são de um acaso próprio, para não mexer nem no da Unity, que o jogo também usa.
    internal sealed class GeyserLook : MonoBehaviour
    {
        // As pedras encostam na lava na linha da água. O jato sai um pouco abaixo dela na tela, ou seja, na frente das pedras.
        private static float Foot => (float)LavaWater.Raised - 12.6f;

        private static float Surface => (float)LavaWater.Raised - 11.9f;

        // O desenho é mais largo que o jato que queima: as pontas dele e o balanço nunca deixam aparecer perigo onde não há lava.
        private static readonly float half = ((float)LavaGeyser.HalfWidth + LavaColumn.Sway) / GeyserArt.SolidEdge;

        private readonly System.Random random = new System.Random();

        // Quando saem dois juntos, só um se ouve e sacode a tela.
        private bool quiet;

        private LavaGeyser geyser;
        private ShakableCamera shaker;
        private GameObject ring;

        private SpriteRenderer halo;
        private SpriteRenderer beam;
        private SpriteRenderer spot;
        private LavaColumn flow;
        private LavaColumn core;
        private LavaSpray bubbles;
        private LavaSpray drops;
        private LavaSpray embers;

        // O aviso e o jato, na última vez que tocaram. Vazios enquanto os sons da lava não ficam prontos.
        private InterruptableAudio boil;
        private InterruptableAudio roar;

        private bool frozen;
        private bool warned;
        private bool burned;
        private int rings;
        private float x;
        private float time;
        private float run;
        private float swell;
        private float haloLight;
        private float beamLight;
        private float spotLight;

        // O que se desenha uma vez só, quando o jogo abre (LavaLook).
        internal sealed class Parts
        {
            public Texture Flow;
            public Texture Core;
            public Texture Drop;
            public Texture Bubble;
            public Texture Spark;
            public Sprite Beam;
            public Sprite Glow;
        }

        public static void Create(Transform parent, GameSessionHandler session, Material material, Parts parts)
        {
            // Primeiro o que vem do jogo: se algo mudar nele, é melhor ficar sem o desenho do que com um pela metade.
            LavaGeyser[] geysers = session.Level.transform.root.GetComponentsInChildren<LavaGeyser>();
            GameObject splash = session.PlayerPrefab.GetComponent<DestroyIfOutsideSceneBounds>().DownEffect;
            GameObject ring = splash.GetComponent<SpawnWaterRing>().WaterRingPrefab;
            ShakableCamera shaker = Camera.main.transform.parent.GetComponent<ShakableCamera>();

            for (int i = 0; i < geysers.Length; i++)
            {
                Create(parent, geysers[i], material, parts, ring, shaker).quiet = i % 2 == 1;
            }
        }

        private static GeyserLook Create(Transform parent, LavaGeyser geyser, Material material, Parts parts, GameObject ring, ShakableCamera shaker)
        {
            GeyserLook look = new GameObject("jato de lava").AddComponent<GeyserLook>();
            look.transform.SetParent(parent, false);
            look.transform.position = Vector3.zero;
            look.geyser = geyser;
            look.ring = ring;
            look.shaker = shaker;

            look.halo = look.AddLight("clarão", material, parts.Glow, 0);
            look.beam = look.AddLight("facho", material, parts.Beam, 1);
            look.spot = look.AddLight("lava quente", material, parts.Glow, 2);
            look.flow = new LavaColumn(look.transform, "jato", material, parts.Flow, 3);
            look.core = new LavaColumn(look.transform, "miolo", material, parts.Core, 4);

            var bubble = new Material(material) { mainTexture = parts.Bubble };
            var drop = new Material(material) { mainTexture = parts.Drop };
            var pops = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.7f, 1f), new Keyframe(0.92f, 1.15f), new Keyframe(1f, 0f));
            AnimationCurve shrinks = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.45f);
            look.bubbles = new LavaSpray(look.transform, "bolhas", bubble, 5, 0f, 0f, pops);
            look.drops = new LavaSpray(look.transform, "gotas", drop, 6, 58f, 0.045f, shrinks);
            look.embers = new LavaSpray(look.transform, "brasas", Brighten(material, parts.Spark), 7, 0f, 0.025f, shrinks);
            return look;
        }

        private void Update()
        {
            if (frozen != GameTime.IsTimeStopped())
            {
                frozen = !frozen;
                bubbles.Hold(frozen);
                drops.Hold(frozen);
                embers.Hold(frozen);
                boil.TryPause(frozen);
                roar.TryPause(frozen);
            }

            if (frozen)
            {
                return;
            }

            GeyserClock clock = geyser.Clock;
            float seconds = Time.deltaTime;
            time += seconds;
            float progress = (float)clock.Progress;
            bool warns = clock.Stage == GeyserStage.Warning;
            if (warns || clock.Burns)
            {
                x = clock.X;
            }

            if (warns)
            {
                Warn(progress, seconds);
            }
            else if (clock.Burns)
            {
                Burn(clock, progress, seconds);
            }
            else
            {
                Settle(seconds);
            }

            warned = warns;
            burned = clock.Burns;
            Shine(halo, haloLight, (Foot + 26f) * 0.5f, 30f, 62f);
            Shine(beam, beamLight, Foot + 22f, 2f * (float)LavaGeyser.HalfWidth / 0.88f, 44f);
            Shine(spot, spotLight, Surface, 17f, 6.5f);
        }

        // A lava incha e ferve, e o facho mostra até onde o jato vai chegar.
        private void Warn(float progress, float seconds)
        {
            if (!warned)
            {
                rings = 0;
                boil = quiet ? default : LavaSounds.Play(LavaSound.Warning);
            }

            if (progress * 3f >= rings)
            {
                rings++;
                OpenRing(0.7f);
            }

            float beat = 0.5f + 0.5f * Mathf.Cos(progress * (3f + 3f * progress) * Mathf.PI * 2f);
            beamLight = Mathf.Lerp(0.3f, 0.8f, progress) * Mathf.Lerp(0.65f, 1f, beat);
            spotLight = Mathf.Lerp(0.25f, 1f, progress);
            swell = Mathf.Lerp(0.8f, 4f, progress * progress) + 0.3f * progress * Mathf.Sin(time * 31f);
            run += Mathf.Lerp(3f, 12f, progress) * seconds;
            ShowColumn(Foot + swell, half * Mathf.Lerp(0.55f, 1f, progress), Color.white);

            // Cada bolha que nasce estoura outra: por isso as gotas que saltam vêm junto.
            for (int i = bubbles.Due(Mathf.Lerp(10f, 40f, progress), seconds); i > 0; i--)
            {
                var place = new Vector2(x + Between(-1f, 1f) * half * 1.1f, Foot + Between(-0.9f, 0.7f));
                bubbles.Throw(place, Vector2.zero, Between(0.7f, 1.7f + 1.5f * progress), Between(0.28f, 0.5f), Color.white);
                ThrowFromFoot(Between(7f, 12f + 9f * progress), Between(0.3f, 0.7f));
            }

            for (int i = embers.Due(Mathf.Lerp(25f, 120f, progress), seconds); i > 0; i--)
            {
                ThrowEmber(14f, 26f + 18f * progress);
            }

            shaker.AddMinTrauma(Mathf.Lerp(0.08f, 0.3f, progress));
        }

        private void Burn(GeyserClock clock, float progress, float seconds)
        {
            if (!burned)
            {
                Burst();
            }

            bool falls = clock.Stage == GeyserStage.Falling;
            float width = half * (float)clock.Width;
            float top = Mathf.Max(Foot + swell, (float)LavaWater.Base + (float)(LavaGeyser.FullHeight * clock.Height));
            run += (falls ? Mathf.Lerp(48f, -34f, progress) : 48f) * seconds;
            ShowColumn(top, width, falls ? Color.Lerp(Color.white, new Color(0.82f, 0.46f, 0.36f), progress * progress) : Color.white);

            beamLight = 0f;
            spotLight = falls ? 1f - 0.4f * progress : 1f;
            haloLight = (falls ? 1f - progress : 1f) * (0.5f + 0.06f * Mathf.Sin(time * 37f) + (clock.Stage == GeyserStage.Rising ? 0.25f : 0f));
            swell = falls ? Mathf.Min(swell, 3f * (1f - progress)) : swell;

            // Do pé as gotas saem para cima; da cabeça, para os lados, e caem em volta.
            for (int i = drops.Due(falls ? 90f : 210f, seconds); i > 0; i--)
            {
                if (random.Next(3) == 0)
                {
                    ThrowFromFoot(Between(10f, 24f), DropSize());
                    continue;
                }

                float side = Between(-1f, 1f);
                drops.Throw(new Vector2(x + side * width * 0.8f, top - Between(0.4f, 2.6f)),
                    new Vector2(side * Between(5f, 15f), falls ? Between(-8f, 8f) : Between(6f, 24f)), DropSize(), Between(0.35f, 0.75f), Color.white);
            }
        }

        private void Burst()
        {
            LavaSounds.Stop(boil);
            roar = quiet ? default : LavaSounds.Play(LavaSound.Burst);

            // O jato leva as bolhas embora.
            bubbles.Clear();
            OpenRing(1.3f);
            shaker.AddTrauma(quiet ? 0f : 0.4f);
            for (int i = 0; i < 44; i++)
            {
                ThrowFromFoot(Between(14f, 40f), DropSize());
                ThrowEmber(24f, 62f);
            }
        }

        private void ThrowFromFoot(float speed, float size)
        {
            float side = Between(-1f, 1f);
            float angle = side * 0.75f;
            drops.Throw(new Vector2(x + side * half, Surface + Between(-0.4f, 0.6f)), new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * speed,
                size, Between(0.5f, 1f), Color.white);
        }

        private void ThrowEmber(float slowest, float fastest)
        {
            Color color = Color.Lerp(new Color(1f, 0.45f, 0.12f), new Color(1f, 0.85f, 0.45f), Between(0f, 1f));
            embers.Throw(new Vector2(x + Between(-1f, 1f) * half * 0.8f, Foot + 1f), new Vector2(Between(-1f, 1f), Between(slowest, fastest)),
                Between(0.35f, 0.8f), Between(0.5f, 1.2f), color);
        }

        // Muitas gotas pequenas e poucas grandes.
        private float DropSize()
        {
            float luck = Between(0f, 1f);
            return Mathf.Lerp(0.4f, 2.4f, luck * luck * luck);
        }

        // Depois do jato, ou se a rodada acabou no meio do aviso, tudo se apaga aos poucos.
        private void Settle(float seconds)
        {
            if (warned)
            {
                LavaSounds.Stop(boil);
            }

            if (burned)
            {
                OpenRing(1f);
                for (int i = 0; i < 14; i++)
                {
                    ThrowFromFoot(Between(8f, 18f), DropSize());
                }
            }

            haloLight = Mathf.MoveTowards(haloLight, 0f, seconds * 3f);
            beamLight = Mathf.MoveTowards(beamLight, 0f, seconds * 3f);
            spotLight = Mathf.MoveTowards(spotLight, 0f, seconds * 1.4f);
            swell = Mathf.MoveTowards(swell, 0f, seconds * 9f);
            if (swell > 0f)
            {
                ShowColumn(Foot + swell, half, Color.white);
            }
            else
            {
                flow.Hide();
                core.Hide();
            }
        }

        // Um som em pausa ficaria assim depois da fase, e na próxima vez continuaria do meio.
        private void OnDestroy()
        {
            if (frozen)
            {
                LavaSounds.Stop(boil);
                LavaSounds.Stop(roar);
            }
        }

        private void ShowColumn(float top, float width, Color tint)
        {
            flow.Show(x, Foot, top, width, run, time, tint);
            core.Show(x, Foot, top - 0.5f, width * 0.92f, run * 1.45f, time + 0.05f, tint);
        }

        // O círculo que o jogo abre na superfície quando alguém cai. Já nasce com a cor da lava (LavaRingPatch).
        private void OpenRing(float size)
        {
            Transform wave = Instantiate(ring).transform;
            wave.position = ring.transform.position + new Vector3(x, 0f, 0f);
            wave.localScale *= size;
        }

        private void Shine(SpriteRenderer glow, float light, float y, float width, float height)
        {
            glow.enabled = light > 0.004f;
            if (glow.enabled)
            {
                glow.transform.position = new Vector3(x, y, 0f);
                glow.transform.localScale = new Vector3(width, height, 1f);
                Color color = glow.color;
                color.a = Mathf.Clamp01(light);
                glow.color = color;
            }
        }

        private SpriteRenderer AddLight(string name, Material material, Sprite sprite, int order)
        {
            SpriteRenderer light = new GameObject(name).AddComponent<SpriteRenderer>();
            light.transform.SetParent(transform, false);
            light.sprite = sprite;
            light.sharedMaterial = Brighten(material, null);
            light.color = new Color(1f, 0.6f, 0.2f);
            light.sortingLayerName = "explosion";
            light.sortingOrder = order;
            light.enabled = false;
            return light;
        }

        // O shader só sabe cobrir o que está atrás. Uma cor muito forte e quase transparente cobre pouco e soma muito: vira luz.
        private static Material Brighten(Material material, Texture texture)
        {
            const float Strength = 8f;
            return new Material(material) { mainTexture = texture, color = new Color(Strength, Strength, Strength, 1f / Strength) };
        }

        private float Between(float from, float to) => from + (to - from) * (float)random.NextDouble();
    }
}
