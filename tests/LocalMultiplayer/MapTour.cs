using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BoplFixedMath;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoplLocalMultiplayer
{
    // Carrega os níveis um a um com N jogadores parados e grava, por nível: plataformas, pontos de nascimento, onde cada
    // jogador nasceu e onde está alguns segundos depois (de pé numa plataforma, caindo ou morto).
    internal sealed class MapTour : MonoBehaviour
    {
        private const int FirstLevelScene = 6;
        private static readonly float[] CheckTimes = { 2.5f, 5f, 8f };

        private StreamWriter output;

        private static int PlayerCount => int.Parse(System.Environment.GetEnvironmentVariable("BMPH_PLAYERS") ?? "8");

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

            yield return new WaitForSecondsRealtime(1.5f);
            Host.recordReplay = false;
            GameLobby.isOnlineGame = false;
            Application.targetFrameRate = -1;
            output = new StreamWriter(Path.Combine(TestSettings.OutputDir, $"mapas-{TestSettings.Index}.tsv")) { AutoFlush = true };
            DumpColors();

            int levelCount = SceneManager.sceneCountInBuildSettings - FirstLevelScene;
            Write("NIVEIS", levelCount);
            IEnumerable<int> levels = TestSettings.Levels.Length > 0 ? TestSettings.Levels : Enumerable.Range(0, levelCount);
            foreach (int level in levels.Where((_, i) => i % TestSettings.Count == TestSettings.Index))
            {
                yield return RunLevel(level);
            }

            output.Dispose();
            HarnessPlugin.Quit("mapas conferidos");
        }

        private IEnumerator RunLevel(int level)
        {
            Time.timeScale = 1f;
            Updater.ReInit();
            Updater.InitSeed((uint)(1000 + level));
            PlayerHandler.Get().SetPlayerList(CreatePlayers());
            GameSession.Init();
            GameSession.SetCurrentLevel((byte)level);
            if (FirstLevelScene + level < SceneManager.sceneCountInBuildSettings)
            {
                Updater.PreLevelLoad();
                SceneManager.LoadScene(FirstLevelScene + level, LoadSceneMode.Single);
                Updater.PostLevelLoad();
            }
            else
            {
                // Fase do mod: só ele sabe em que cena ela abre, e é por aqui que ele entra.
                GameSessionHandler.LoadNextLevelScene();
            }

            if (!WinnerTriangleCanvas.HasBeenSpawned)
            {
                SceneManager.LoadScene("winnerTriangle", LoadSceneMode.Additive);
            }

            yield return null;
            yield return null;

            GameSessionHandler session = FindObjectOfType<GameSessionHandler>();
            if (session == null)
            {
                Write("ERRO", level, SceneManager.GetActiveScene().name, "sem GameSessionHandler");
                yield break;
            }

            string name = SceneManager.GetActiveScene().name;
            Write("NIVEL", level, name, session.levelType, session.grounds.Length, F(session.timeBeforeTwo), F(session.timeBeforeGO), F(session.TimeBeforeSuddenDeath));
            for (int i = 0; i < session.grounds.Length; i++)
            {
                WriteGround(level, i, session);
            }

            for (int i = 0; i < session.teamSpawns.Length; i++)
            {
                Write("SPAWN", level, i, F(session.teamSpawns[i].x), F(session.teamSpawns[i].y));
            }

            WriteCamera(level);
            Time.timeScale = 6f;
            float deadline = Time.realtimeSinceStartup + 25f;
            while (session != null && session.slimeControllers == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            if (session == null || session.slimeControllers == null)
            {
                Write("ERRO", level, name, "jogadores não nasceram");
                yield break;
            }

            List<Player> players = PlayerHandler.Get().PlayerList();
            SlimeController[] slimes = session.slimeControllers;
            for (int i = 0; i < slimes.Length; i++)
            {
                Vec2 position = slimes[i].GetComponent<FixTransform>().position;
                Write("NASCEU", level, players[i].Id, players[i].Team, F(position.x), F(position.y));
            }

            foreach (float time in CheckTimes)
            {
                while ((float)Updater.SimTimeSinceLevelLoaded < time && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                WriteState(level, time, players, slimes);
                if (time == CheckTimes[0])
                {
                    HarnessPlugin.Screenshot($"mapa{level:D2}");
                    yield return null;
                    if (TestSettings.DescribeScene)
                    {
                        SceneDump.Write($"{level:D2}");
                        SoundDump.WriteTable();
                    }
                }
            }

            // A essa altura os jogadores já não são a fumaça colorida do nascimento.
            Time.timeScale = 1f;
            HarnessPlugin.Screenshot($"mapa{level:D2}-jogo");
            yield return null;
            yield return null;
            if (TestSettings.TweaksFile.Length > 0)
            {
                yield return SceneTweaks.Run(TestSettings.TweaksFile, $"mapa{level:D2}");

                // As ordens também soltam jogadores e chamam o gêiser: aqui se vê quem escapou.
                WriteState(level, (float)Updater.SimTimeSinceLevelLoaded, players, slimes);
            }
        }

        private static List<Player> CreatePlayers()
        {
            PlayerColors colors = Resources.FindObjectsOfTypeAll<PlayerColors>().First();
            var players = new List<Player>();
            for (int i = 0; i < PlayerCount; i++)
            {
                Player player = CharacterSelectHandler_online.InitPlayer(i + 1, (byte)(i % colors.Length), (byte)i, 1, 2, 3, 3, colors);
                players.Add(player);
            }

            return players;
        }

        private void WriteState(int level, float time, List<Player> players, SlimeController[] slimes)
        {
            for (int i = 0; i < slimes.Length; i++)
            {
                bool exists = slimes[i] != null && !slimes[i].IsDestroyed;
                bool grounded = exists && slimes[i].playerPhysics.IsGrounded();
                Vector2 position = exists ? (Vector2)slimes[i].body.position : Vector2.zero;
                Write("ESTADO", level, players[i].Id, F(time), players[i].IsAlive ? "vivo" : "morto", grounded ? "apoiado" : "no ar",
                    F(position.x), F(position.y), players[i].CauseOfDeath);
            }
        }

        private void WriteGround(int level, int index, GameSessionHandler session)
        {
            StickyRoundedRectangle ground = session.grounds[index];
            if (ground == null)
            {
                return;
            }

            var body = ground.GetComponent<FixTransform>();
            var rect = ground.GetComponent<DPhysicsRoundedRect>();
            var velocity = ground.GetComponent<AnimateVelocity>();
            Vec2 extents = rect.CalcExtents();
            string behaviours = string.Join(",", ground.GetComponents<MonoBehaviour>().Select(part => part.GetType().Name));
            Write("CHAO", level, index, ground.name, F(session.targetPositions[index].x), F(session.targetPositions[index].y),
                F(body.serializedRotation), F(extents.x), F(extents.y), F(rect.radius), F(rect.Scale), ground.platformType,
                velocity != null ? velocity.HomeIsMovable : false, body.offset.x == Fix.Zero && body.offset.y == Fix.Zero ? "0" : $"{F(body.offset.x)};{F(body.offset.y)}",
                body.transform.parent != null ? body.transform.parent.name : "-", behaviours, DriftDelay(ground));
            BoplBody weight = ground.GetComponent<BoplBody>();
            Write("PESO", level, index, ground.name, F(Fix.One / weight.InverseMass), F(Fix.One / weight.InverseMomentOfInertia), F(weight.bounciness),
                F(weight.friction), velocity != null ? $"{F(velocity.rotationResistence)} {F(velocity.speed)} {F(velocity.mu)} {F(velocity.rotationSpeed)}" : "-");
        }

        // A câmera anda em tempo real; com o jogo acelerado, o que se vê aqui não vale. Com estes valores dá para calcular.
        private void WriteCamera(int level)
        {
            PlayerAverageCamera camera = FindObjectOfType<PlayerAverageCamera>();
            Vector3 position = camera.transform.position;
            Write("CAMERA", level, F(position.x), F(position.y), F(camera.GetComponent<Camera>().orthographicSize), F(camera.weight), F(camera.zoomWeight),
                F(camera.MIN_ZOOM), F(camera.MAX_ZOOM), F(camera.extraZoomRoom), F(camera.outsideLevelX), F(camera.MinHeightAboveFloor),
                camera.useMinMaxForCameraX, camera.UpdateX, camera.UpdateY, F(SceneBounds.Camera_XMin), F(SceneBounds.Camera_XMax), F(SceneBounds.WaterHeight),
                F(SceneBounds.Camera_YMax), camera.enabled, FindObjectsOfType<PlayerAverageCamera>().Length);
        }

        // Segundos até a plataforma começar a andar sozinha; "-" se ela fica parada.
        private static string DriftDelay(StickyRoundedRectangle ground)
        {
            var orbit = ground.GetComponent<VectorFieldPlatform>();
            var path = ground.GetComponent<AntiLockPlatform>();
            return orbit != null ? $"orbita {F(orbit.DelaySeconds)} vel {F(orbit.orbitSpeed)}" : path != null ? $"caminho {F(path.DelaySeconds)} força {F(path.OrbitForce)}" : "-";
        }

        private void DumpColors()
        {
            foreach (TeamColors teams in Resources.FindObjectsOfTypeAll<TeamColors>())
            {
                for (int i = 0; i < teams.teamColors.Length; i++)
                {
                    TeamColor color = teams.teamColors[i];
                    Write("TIME", teams.name, i, color.team, Hex(color.fill), Hex(color.border), Hex(color.saturated));
                }
            }

            foreach (PlayerColors colors in Resources.FindObjectsOfTypeAll<PlayerColors>())
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    Material material = colors[i].playerMaterial;
                    string shades = string.Join(" ", new[] { "_Color", "_ShadowColor", "_HighlightColor", "_BaseColor" }
                        .Where(material.HasProperty).Select(property => $"{property}={Hex(material.GetColor(property))}"));
                    Write("COR", colors.name, i, colors[i].colorIndex, material.name, shades);
                }
            }
        }

        private static string Hex(Color color) => $"#{ColorUtility.ToHtmlStringRGBA(color)}";

        private static string F(Fix value) => F((float)value);

        private static string F(float value) => value.ToString("F3", CultureInfo.InvariantCulture);

        private void Write(params object[] values)
        {
            output.WriteLine(string.Join("\t", values));
        }
    }
}
