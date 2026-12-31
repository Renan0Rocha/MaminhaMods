using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoplLocalMultiplayer
{
    // Desenha o círculo que fica sobre o personagem, com cada habilidade em cada cor de time, usando o prefab e o shader do
    // jogo. Grava a folha para olhar e mede o quanto cada ícone se destaca: nas cores do mod, nenhum pode sumir mais do que
    // o pior caso das cores originais. Mede também o tamanho: um ícone do mod não pode esconder mais do círculo do que nove em
    // cada dez originais, nem passar mais da beira dele do que todos. Precisa de janela (-ComJanela 0).
    internal sealed class IconSheet : MonoBehaviour
    {
        private const int FirstLevelScene = 6;
        private const int OriginalTeams = 4;
        private const int CellPixels = 96;
        private const float CellSize = 4f;

        // Fundo do círculo, sem a borda, em pixels da célula e com a origem embaixo, como a Unity guarda as texturas.
        private const float CircleRadius = 18f;

        // Daqui para fora, nem a borda do círculo aparece: só o que passa do ícone.
        private const float RimRadius = 22f;
        private static readonly Vector2 circleCenter = new Vector2(47.5f, 48.5f);

        private static readonly Vector3 origin = new Vector3(5000f, 5000f, 0f);
        private static readonly Color32 sky = new Color32(0x48, 0xB6, 0xFA, 0xFF);

        private void Update()
        {
            WindowPlacement.Update();
        }

        private IEnumerator Start()
        {
            HarnessPlugin.AddMissingDevices();
            while (SceneManager.GetActiveScene().name != "MainMenu" || SteamManager.instance == null || Settings.Get() == null)
            {
                yield return null;
            }

            // O prefab do círculo só existe na memória depois que um nível é carregado.
            yield return new WaitForSecondsRealtime(1.5f);
            Host.recordReplay = false;
            GameLobby.isOnlineGame = false;
            Updater.ReInit();
            Updater.InitSeed(1);
            PlayerColors playerColors = Resources.FindObjectsOfTypeAll<PlayerColors>().First();
            PlayerHandler.Get().SetPlayerList(Enumerable.Range(0, 2)
                .Select(i => CharacterSelectHandler_online.InitPlayer(i + 1, (byte)i, (byte)i, 1, 2, 3, 3, playerColors)).ToList());
            GameSession.Init();
            GameSession.SetCurrentLevel(0);
            Updater.PreLevelLoad();
            SceneManager.LoadScene(FirstLevelScene, LoadSceneMode.Single);
            Updater.PostLevelLoad();
            yield return null;
            yield return null;

            GameSessionHandler session = FindObjectOfType<GameSessionHandler>();
            Color[] teams = session.teamColors.teamColors.Select(team => team.fill).ToArray();
            NamedSprite[] icons = SteamManager.instance.abilityIcons.sprites.Where(icon => icon.name != "NullAbility").ToArray();

            // Com o círculo preto e o branco dá para saber quais pixels são do ícone e quais são da cor do time.
            Color[] columns = teams.Concat(new[] { Color.black, Color.white }).ToArray();
            Camera camera = PlaceIndicators(session.AbilityReadyIndicators[0], icons, columns);
            yield return null;
            yield return new WaitForEndOfFrame();

            Texture2D sheet = Read(camera.targetTexture);
            File.WriteAllBytes(Path.Combine(TestSettings.OutputDir, $"icones-{TestSettings.Index}.png"), sheet.EncodeToPNG());
            Color32[] pixels = sheet.GetPixels32();
            bool visible = Measure(pixels, sheet.width, icons, teams);
            bool fitting = MeasureSize(pixels, sheet.width, icons, teams.Length);
            HarnessPlugin.Quit(!visible ? "HÁ ÍCONES QUE SOMEM MAIS DO QUE NAS CORES ORIGINAIS"
                : !fitting ? "HÁ ÍCONES MAIORES DO QUE OS ORIGINAIS"
                : "ícones visíveis em todos os times e do tamanho dos originais");
        }

        // Uma linha por habilidade e uma coluna por cor, longe do nível, com uma câmera só para elas.
        private static Camera PlaceIndicators(GameObject prefab, NamedSprite[] icons, Color[] columns)
        {
            for (int row = 0; row < icons.Length; row++)
            {
                for (int column = 0; column < columns.Length; column++)
                {
                    var indicator = Instantiate(prefab).GetComponent<AbilityReadyIndicator>();
                    indicator.Init();
                    indicator.SetColor(columns[column]);
                    indicator.SetSprite(icons[row].sprite);
                    indicator.SetCooldownProgress(1f);
                    indicator.GetComponent<FollowTransform>().enabled = false;
                    indicator.transform.position = origin + new Vector3(column + 0.5f, -row - 0.5f) * CellSize;
                }
            }

            var camera = new GameObject("câmera da folha").AddComponent<Camera>();
            camera.targetTexture = new RenderTexture(columns.Length * CellPixels, icons.Length * CellPixels, 24, RenderTextureFormat.ARGB32);
            camera.orthographic = true;
            camera.orthographicSize = icons.Length * CellSize / 2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = sky;
            camera.transform.position = origin + new Vector3(columns.Length * CellSize / 2f, -icons.Length * CellSize / 2f, -10f);
            return camera;
        }

        private static Texture2D Read(RenderTexture source)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = source;
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            return texture;
        }

        private static bool Measure(Color32[] pixels, int width, NamedSprite[] icons, Color[] teams)
        {
            var scores = new List<(int Team, string Icon, float Score)>();
            for (int row = 0; row < icons.Length; row++)
            {
                int bottom = (icons.Length - 1 - row) * CellPixels;
                int[] shape = IconPixels(pixels, width, bottom, teams.Length);
                for (int team = 0; team < teams.Length; team++)
                {
                    int left = team * CellPixels;
                    Vector3 background = Oklab(teams[team]);
                    scores.Add((team, icons[row].name, 100f * shape.Average(offset => Vector3.Distance(Oklab(pixels[bottom * width + left + offset]), background))));
                }
            }

            float limit = scores.Where(entry => entry.Team < OriginalTeams).Min(entry => entry.Score);
            for (int team = 0; team < teams.Length; team++)
            {
                IEnumerable<string> weakest = scores.Where(entry => entry.Team == team).OrderBy(entry => entry.Score).Take(3).Select(Describe);
                HarnessPlugin.Log.LogInfo($"[icones] time {team} #{ColorUtility.ToHtmlStringRGB(teams[team])}, os menos visíveis: {string.Join(", ", weakest)}");
            }

            string[] hidden = scores.Where(entry => entry.Score < limit).Select(entry => $"time {entry.Team} {Describe(entry)}").ToArray();
            HarnessPlugin.Log.LogInfo($"[icones] pior caso das cores originais: {limit.ToString("F1", CultureInfo.InvariantCulture)}; abaixo dele: {(hidden.Length == 0 ? "nenhum" : string.Join(", ", hidden))}");
            return hidden.Length == 0;
        }

        // Os ícones do jogo dividem a mesma folha, e os do mod têm a própria.
        private static bool MeasureSize(Color32[] pixels, int width, NamedSprite[] icons, int blackColumn)
        {
            var sizes = new List<(string Name, bool Original, int Hidden, int Outside)>();
            int circle = Enumerable.Range(0, CellPixels * CellPixels)
                .Count(i => Vector2.Distance(new Vector2(i % CellPixels, i / CellPixels), circleCenter) <= CircleRadius);
            for (int row = 0; row < icons.Length; row++)
            {
                int bottom = (icons.Length - 1 - row) * CellPixels;
                int hidden = 100 * IconPixels(pixels, width, bottom, blackColumn).Length / circle;
                int outside = 0;
                for (int y = 0; y < CellPixels; y++)
                {
                    for (int x = 0; x < CellPixels; x++)
                    {
                        Color32 color = pixels[(bottom + y) * width + blackColumn * CellPixels + x];
                        int change = Mathf.Abs(color.r - sky.r) + Mathf.Abs(color.g - sky.g) + Mathf.Abs(color.b - sky.b);
                        outside += change > 60 && Vector2.Distance(new Vector2(x, y), circleCenter) > RimRadius ? 1 : 0;
                    }
                }

                sizes.Add((icons[row].name, icons[row].sprite.texture == icons[0].sprite.texture, hidden, outside));
            }

            // O maior dos originais tapa o círculo inteiro, como faria um ícone que viesse sem círculo: ele não serve de limite.
            int[] originals = sizes.Where(size => size.Original).Select(size => size.Hidden).OrderBy(hidden => hidden).ToArray();
            int mostHidden = originals[originals.Length * 9 / 10 - 1];
            int mostOutside = sizes.Where(size => size.Original).Max(size => size.Outside);
            HarnessPlugin.Log.LogInfo($"[icones] nove em cada dez originais escondem de {originals[0]}% a {mostHidden}% do círculo, e eles passam até {mostOutside} pixels da beira");
            foreach ((string name, bool original, int hidden, int outside) in sizes)
            {
                if (!original)
                {
                    HarnessPlugin.Log.LogInfo($"[icones] {name}, do mod, esconde {hidden}% e passa {outside} pixels");
                }
            }

            return sizes.All(size => size.Original || (size.Hidden <= mostHidden && size.Outside <= mostOutside));
        }

        private static string Describe((int Team, string Icon, float Score) entry) => $"{entry.Icon} {entry.Score.ToString("F1", CultureInfo.InvariantCulture)}";

        // Posições, dentro do círculo, em que o desenho muda pouco ou nada entre o círculo preto e o branco.
        private static int[] IconPixels(Color32[] pixels, int width, int bottom, int blackColumn)
        {
            var offsets = new List<int>();
            for (int y = 0; y < CellPixels; y++)
            {
                for (int x = 0; x < CellPixels; x++)
                {
                    int black = (bottom + y) * width + blackColumn * CellPixels + x;
                    int white = black + CellPixels;
                    int change = pixels[white].r - pixels[black].r + pixels[white].g - pixels[black].g + pixels[white].b - pixels[black].b;
                    if (Vector2.Distance(new Vector2(x, y), circleCenter) <= CircleRadius && change < 0.9f * 3 * 255)
                    {
                        offsets.Add(y * width + x);
                    }
                }
            }

            return offsets.ToArray();
        }

        // Espaço de cor em que a distância acompanha a diferença que o olho percebe.
        private static Vector3 Oklab(Color color)
        {
            Color linear = color.linear;
            float l = Mathf.Pow(0.4122215f * linear.r + 0.5363325f * linear.g + 0.0514460f * linear.b, 1f / 3f);
            float m = Mathf.Pow(0.2119035f * linear.r + 0.6806995f * linear.g + 0.1073970f * linear.b, 1f / 3f);
            float s = Mathf.Pow(0.0883025f * linear.r + 0.2817188f * linear.g + 0.6299787f * linear.b, 1f / 3f);
            return new Vector3(0.2104543f * l + 0.7936178f * m - 0.0040720f * s, 1.9779985f * l - 2.4285922f * m + 0.4505937f * s, 0.0259040f * l + 0.7827718f * m - 0.8086758f * s);
        }
    }
}
