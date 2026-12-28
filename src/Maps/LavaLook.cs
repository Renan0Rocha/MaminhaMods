using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // A aparência do mapa de lava, por cima da cena da fase do jogo. Os shaders são os que o jogo já tem (um novo não compila com o
    // jogo pronto) e os desenhos são feitos por código, então a DLL continua sendo o mod inteiro.
    //
    // Nada daqui pode entrar na simulação: sem FixTransform, sem os sorteios dela e sem mexer no que LavaLevel montou.
    internal static class LavaLook
    {
        // Pixels por unidade da cena. Em 1080p a tela tem 18.
        private const float RockDetail = 32f;
        private const float SkyDetail = 16f;

        // Camada da Unity que o jogo não usa: a lava só pode aparecer para a câmera que a água reflete.
        private const int LavaLayer = 31;

        private static Task<Pictures> drawing;

        // As pedras de cada mapa, na ordem de LavaLayout.Maps. Só vão para a placa de vídeo quando o mapa abre pela primeira vez.
        private static Picture[][] rockPictures;
        private static Sprite[][] rocks;
        private static Sprite sky;
        private static Sprite shore;
        private static Texture2D molten;
        private static Texture2D crust;
        private static Texture2D spark;
        private static GeyserLook.Parts geyser;

        // Desenha tudo uma vez só, fora da thread do jogo, assim que ele abre: até a fase sair no sorteio, está pronto. No começo da
        // partida, o desenho disputaria o processador com a carga da primeira fase.
        public static void Prepare()
        {
            drawing = Task.Run(() => new Pictures());
        }

        public static void Apply(GameSessionHandler session)
        {
            var watch = Stopwatch.StartNew();
            if (rocks == null)
            {
                Pictures pictures = drawing.GetAwaiter().GetResult();
                Plugin.Log.LogInfo($"Desenhos do mapa de lava feitos em {pictures.Milliseconds} ms.");
                LoadPictures(pictures);

                // Já estão na placa de vídeo.
                drawing = null;
            }

            int map = Array.IndexOf(LavaLayout.Maps, LavaLevel.Map);
            if (rocks[map] == null)
            {
                rocks[map] = rockPictures[map].Select(picture => ToSprite(picture, RockDetail)).ToArray();
                rockPictures[map] = null;
            }

            long waited = watch.ElapsedMilliseconds;
            StickyRoundedRectangle[] grounds = session.Level.transform.root.GetComponentsInChildren<StickyRoundedRectangle>();
            for (int i = 0; i < grounds.Length; i++)
            {
                Dress(grounds[i], rocks[map][i]);
            }

            Material material = PaintSky();
            PourLava(material);
            Transform background = Find<Transform>("BG");
            LavaShore.Create(background, grounds, LavaLevel.Map.Rocks, shore);
            LavaSparks.Create(background, material, spark);
            GeyserLook.Create(background, session, material, geyser);
            Plugin.Log.LogInfo($"Mapa de lava {LavaLevel.Map.Name} aberto em {watch.ElapsedMilliseconds} ms, {waited} ms deles com os desenhos.");
        }

        // Troca só o desenho. O material fica, porque é ele que mostra a gosma e é a ele que a plataforma volta depois de tremer.
        private static void Dress(StickyRoundedRectangle ground, Sprite sprite)
        {
            SpriteRenderer renderer = ground.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            foreach (SpriteRenderer tuft in ground.GetComponentsInChildren<SpriteRenderer>().Where(part => part != renderer))
            {
                tuft.enabled = false;
            }

            // A câmera que pinta o rastro de gosma copiou as medidas do desenho antigo, se já acordou.
            PlatformSlimeTrailCamera trail = ground.GetComponentInChildren<PlatformSlimeTrailCamera>();
            if (trail != null && trail.groundRenderer != null)
            {
                Bounds bounds = sprite.bounds;
                trail.slimeCamera.aspect = bounds.size.x / bounds.size.y;
                trail.slimeCamera.orthographicSize = bounds.extents.y;
                trail.GenerateRenderTarget();
            }
        }

        // O céu novo fica pendurado no do jogo, que já acompanha a câmera e estica em telas mais largas. Devolve o material dele, que é
        // o mais simples da cena: serve para tudo que não tem luz nem gosma.
        private static Material PaintSky()
        {
            SpriteRenderer old = Find<SpriteRenderer>("BG/Background/skyBIG");
            foreach (Renderer part in old.transform.parent.GetComponentsInChildren<Renderer>())
            {
                part.enabled = false;
            }

            var node = new GameObject("ceu de lava") { layer = old.gameObject.layer };
            node.transform.SetParent(old.transform, false);
            Vector3 scale = old.transform.lossyScale;
            node.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f);
            var renderer = node.AddComponent<SpriteRenderer>();
            renderer.sprite = sky;
            renderer.sharedMaterial = old.sharedMaterial;
            renderer.sortingLayerID = old.sortingLayerID;
            renderer.sortingOrder = old.sortingOrder;
            return old.sharedMaterial;
        }

        private static void PourLava(Material material)
        {
            Camera view = Find<Camera>("BG/BackgroundCamera");
            foreach (Camera camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))
            {
                camera.cullingMask &= ~(1 << LavaLayer);
            }

            view.cullingMask |= 1 << LavaLayer;
            LavaSea.Create(view, LavaLayer, material, molten, crust);

            // A lava brilha sozinha: não espelha as plataformas nem os jogadores.
            Find<Camera>("BG/ReflectiveCamera").cullingMask = 0;
            Material water = Find<SpriteRenderer>("BG/LevelWater/ReflectiveWater").material;
            water.SetFloat("_Alpha", 1f);
            water.SetColor("_WaterColor", new Color(1f, 0.82f, 0.4f));
            water.SetColor("_Gradient", new Color(1f, 0.7f, 0.3f));
            water.SetColor("_Gradient2", new Color(1f, 0.4f, 0.1f));

            // Lava é mais grossa que água: ondas menores. Com as do jogo, as placas do meio viram chuvisco.
            water.SetFloat("_DistortionStrength", 0.06f);
            water.SetFloat("_ExtraNoise", 1f);
        }

        private static T Find<T>(string path)
            where T : Component
        {
            GameObject node = GameObject.Find(path);
            return node != null && node.TryGetComponent(out T part) ? part : throw new InvalidOperationException($"A cena não tem {path}.");
        }

        private static void LoadPictures(Pictures pictures)
        {
            sky = ToSprite(pictures.Sky, SkyDetail);
            shore = ToSprite(pictures.Shore, LavaArt.ShoreDetail, LavaArt.ShoreEnd * LavaArt.ShoreDetail);
            molten = ToTexture(pictures.Molten, true);
            crust = ToTexture(pictures.Crust, true);
            spark = ToTexture(pictures.Spark, false);
            geyser = new GeyserLook.Parts
            {
                Flow = ToTexture(pictures.GeyserFlow, true),
                Core = ToTexture(pictures.GeyserCore, true),
                Drop = ToTexture(pictures.GeyserDrop, false),
                Bubble = ToTexture(pictures.GeyserBubble, false),
                Spark = spark,

                // Uma unidade de lado: quem usa estica.
                Beam = ToSprite(pictures.GeyserBeam, pictures.GeyserBeam.Width),
                Glow = ToSprite(pictures.GeyserGlow, pictures.GeyserGlow.Width),
            };
            rockPictures = pictures.Rocks;
            rocks = new Sprite[rockPictures.Length][];
        }

        // As pontas são a parte que não se repete quando o desenho é esticado para os lados.
        private static Sprite ToSprite(Picture picture, float pixelsPerUnit, float ends = 0f)
        {
            var area = new Rect(0f, 0f, picture.Width, picture.Height);
            var border = new Vector4(ends, 0f, ends, 0f);
            Sprite sprite = Sprite.Create(ToTexture(picture, false), area, new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // Fica guardada entre as fases: sem o hideFlags, a Unity a apagaria na troca de cena.
        private static Texture2D ToTexture(Picture picture, bool repeats)
        {
            var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.RGBA32, repeats)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = repeats ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = repeats ? FilterMode.Trilinear : FilterMode.Bilinear,
                anisoLevel = repeats ? 8 : 1,
            };
            texture.SetPixelData(picture.Pixels, 0);
            texture.Apply(repeats, true);
            return texture;
        }

        private sealed class Pictures
        {
            public readonly Picture[][] Rocks;
            public readonly Picture Sky;
            public readonly Picture Molten;
            public readonly Picture Crust;
            public readonly Picture Shore;
            public readonly Picture Spark;
            public readonly Picture GeyserFlow;
            public readonly Picture GeyserCore;
            public readonly Picture GeyserDrop;
            public readonly Picture GeyserBubble;
            public readonly Picture GeyserBeam;
            public readonly Picture GeyserGlow;
            public readonly long Milliseconds;

            public Pictures()
            {
                var watch = Stopwatch.StartNew();
                Rocks = LavaLayout.Maps
                    .Select(map => map.Rocks
                        .Select((rock, i) => RockArt.Draw((float)rock.HalfWidth, (float)rock.HalfHeight, (float)rock.Radius, RockDetail, 11 + i))
                        .ToArray())
                    .ToArray();
                Sky = SkyArt.Draw(SkyDetail, 5);
                Molten = LavaArt.DrawMolten(3);
                Crust = LavaArt.DrawCrust(4);
                Shore = LavaArt.DrawShore(6);
                Spark = LavaArt.DrawSpark();
                GeyserFlow = GeyserArt.DrawFlow(21);
                GeyserCore = GeyserArt.DrawCore(22);
                GeyserDrop = GeyserArt.DrawDrop();
                GeyserBubble = GeyserArt.DrawBubble();
                GeyserBeam = GeyserArt.DrawBeam();
                GeyserGlow = GeyserArt.DrawGlow();
                Milliseconds = watch.ElapsedMilliseconds;
            }
        }
    }
}
