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

        // As pedras de um mapa só, o último que saiu: as de todos juntas tomariam memória demais.
        private static LavaMap rockMap;
        private static Task<(Picture[] Pictures, long Milliseconds)> rockDrawing;
        private static Sprite[] rocks;
        private static Sprite stone;
        private static Sprite sky;
        private static Sprite shore;
        private static Texture2D molten;
        private static Texture2D crust;
        private static Texture2D spark;
        private static Texture2D puff;
        private static GeyserLook.Parts geyser;

        // Desenha tudo uma vez só, fora da thread do jogo, assim que ele abre: até a fase sair no sorteio, está pronto. No começo da
        // partida, o desenho disputaria o processador com a carga da primeira fase.
        public static void Prepare()
        {
            drawing = Task.Run(() => new Pictures());
        }

        // Desenha as pedras do mapa, também fora da thread do jogo. Chamado assim que se sabe que ele é a próxima fase.
        public static void PrepareRocks(LavaMap map)
        {
            if (rockMap == map)
            {
                return;
            }

            rockMap = map;
            rockDrawing = Task.Run(() =>
            {
                var watch = Stopwatch.StartNew();
                return (DrawRocks(map), watch.ElapsedMilliseconds);
            });
        }

        internal static Picture[] DrawRocks(LavaMap map) => map.Rocks
            .Select((rock, i) => RockArt.Draw((float)map.WidestOf(i), (float)rock.HalfHeight, (float)rock.Radius, RockDetail, 11 + i))
            .ToArray();

        public static void Apply(GameSessionHandler session)
        {
            var watch = Stopwatch.StartNew();
            if (sky == null)
            {
                Pictures pictures = drawing.GetAwaiter().GetResult();
                Plugin.Log.LogInfo($"Desenhos do mapa de lava feitos em {pictures.Milliseconds} ms.");
                LoadPictures(pictures);

                // Já estão na placa de vídeo.
                drawing = null;
            }

            LavaMap map = LavaLevel.Map;
            PrepareRocks(map);
            LoadRocks(map);

            long waited = watch.ElapsedMilliseconds;
            StickyRoundedRectangle[] grounds = session.Level.transform.root.GetComponentsInChildren<StickyRoundedRectangle>();
            LavaMover[] movers = session.Level.transform.root.GetComponentsInChildren<LavaMover>();
            for (int i = 0; i < grounds.Length; i++)
            {
                Dress(grounds[i], rocks[i]);
            }

            // Estas mudam de largura (LavaSigns): as pontas ficam como são e o meio estica.
            foreach (LavaMover mover in movers.Where(mover => mover.Swell != null))
            {
                Transform rock = mover.Rock.transform;
                Vector3 scale = rock.localScale;
                rock.GetComponent<SpriteRenderer>().drawMode = SpriteDrawMode.Sliced;

                // Ao trocar o modo, a Unity estica o objeto para o desenho caber no tamanho guardado na cena.
                rock.localScale = scale;
            }

            Material material = PaintSky();
            PourLava(material);
            Transform background = Find<Transform>("BG");
            LavaShore.Create(background, grounds, map.Rocks, movers, shore);
            LavaSparks.Create(background, material, spark);
            GeyserLook.Create(background, session, material, geyser);
            ShowHazards(background, session.Level.transform.root, grounds, material);
            Plugin.Log.LogInfo($"Mapa de lava {map.Name} aberto em {watch.ElapsedMilliseconds} ms, {waited} ms deles com os desenhos.");
        }

        private static void ShowHazards(Transform background, Transform level, StickyRoundedRectangle[] grounds, Material material)
        {
            LavaSigns.Create(background, level, grounds, LavaLevel.Map, material, geyser.Drop);
            if (level.GetComponentInChildren<LavaTide>() is LavaTide tide)
            {
                LavaTideLook.Create(background, tide, grounds[0].GetComponent<SpriteRenderer>(), material, molten, crust);
            }

            if (level.GetComponentInChildren<LavaVents>() is LavaVents vents)
            {
                LavaVentsLook.Create(background, vents, material, puff);
            }

            if (level.GetComponentInChildren<LavaFalls>() is LavaFalls falls)
            {
                LavaFallsLook.Create(background, falls, material, geyser);
            }
        }

        // Uma pedra redonda, fora dos mapas de lava.
        internal static Sprite DrawStone(float radius)
        {
            if (stone == null)
            {
                stone = ToSprite(RockArt.Draw(0.01f, 0.01f, radius, RockDetail, 5), RockDetail);
            }

            return stone;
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

        private static void LoadRocks(LavaMap map)
        {
            if (rockDrawing == null)
            {
                return;
            }

            (Picture[] pictures, long milliseconds) = rockDrawing.GetAwaiter().GetResult();
            rockDrawing = null;
            Plugin.Log.LogInfo($"Pedras de {map.Name} desenhadas em {milliseconds} ms.");
            foreach (Sprite old in rocks ?? new Sprite[0])
            {
                UnityEngine.Object.Destroy(old.texture);
                UnityEngine.Object.Destroy(old);
            }

            rocks = pictures.Select((picture, i) =>
            {
                bool swells = map.Motions.Any(motion => motion.Rock == i && motion.Swell != null);
                return ToSprite(picture, RockDetail, swells ? ((float)map.Rocks[i].Radius + RockArt.Margin) * RockDetail : 0f);
            }).ToArray();
        }

        private static void LoadPictures(Pictures pictures)
        {
            sky = ToSprite(pictures.Sky, SkyDetail);
            shore = ToSprite(pictures.Shore, LavaArt.ShoreDetail, LavaArt.ShoreEnd * LavaArt.ShoreDetail);
            molten = ToTexture(pictures.Molten, true);
            crust = ToTexture(pictures.Crust, true);
            spark = ToTexture(pictures.Spark, false);
            puff = ToTexture(pictures.Puff, false);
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
            public readonly Picture Sky;
            public readonly Picture Molten;
            public readonly Picture Crust;
            public readonly Picture Shore;
            public readonly Picture Spark;
            public readonly Picture Puff;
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
                Sky = SkyArt.Draw(SkyDetail, 5);
                Molten = LavaArt.DrawMolten(3);
                Crust = LavaArt.DrawCrust(4);
                Shore = LavaArt.DrawShore(6);
                Spark = LavaArt.DrawSpark();
                Puff = LavaArt.DrawPuff();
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
