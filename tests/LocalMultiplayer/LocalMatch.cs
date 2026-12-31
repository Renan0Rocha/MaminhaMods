using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace BoplLocalMultiplayer
{
    // Partida com todos no mesmo PC, pelo caminho das pessoas: LOCAL no menu, cada um aperta A no próprio controle (um pode
    // usar teclado e mouse), escolhe, fica pronto, joga as rodadas pelos dispositivos simulados e volta para a sala. Depois,
    // abandona uma partida pelo menu de pausa e, por fim, sai da sala para o menu.
    internal sealed class LocalMatch : MonoBehaviour
    {
        private const float GameSpeed = 4f;

        private readonly Dictionary<int, BotBrain> brains = new Dictionary<int, BotBrain>();
        private readonly System.Random random = new System.Random(TestSettings.Seed * 31 + 7);
        private bool playing;
        private float sinceInput;
        private int round;

        private IEnumerator Start()
        {
            HarnessPlugin.AddMissingDevices();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            yield return HarnessPlugin.WaitForOtherCopies();
            if (SceneManager.GetActiveScene().name == "ChSelect_online")
            {
                yield return Press(InputSystem.AddDevice<Gamepad>(), GamepadButton.Select);
            }

            while (SceneManager.GetActiveScene().name != "MainMenu" || SteamManager.instance == null || Settings.Get() == null)
            {
                yield return null;
            }

            if (TestSettings.AbilityCount > 0)
            {
                Settings.Get().NumberOfAbilities = TestSettings.AbilityCount;
            }

            yield return new WaitForSecondsRealtime(2f);
            yield return OpenRoom();
            for (int match = 1; match <= Matches; match++)
            {
                if (match == 1)
                {
                    yield return Photo("vazia");
                    LocalBoxCheck.References(Boxes);
                    LocalBoxCheck.Compare("livre", Boxes);
                    LocalBoxCheck.Row("sala vazia", Boxes);
                    yield return Join();
                    yield return Photo("escolha");
                    // Quem entra com A pode já começar uma opção abaixo: nas vagas do jogo, isso varia de uma para outra.
                    Taken.ToList().ForEach(box => box.SetSelected(1));
                    LocalBoxCheck.Compare("escolhendo", Boxes);
                    yield return LeaveAndReturn();
                    yield return ChooseFromList();
                    yield return Choose();
                }

                yield return GetReady();
                yield return Photo($"prontos-{match}");
                LocalBoxCheck.Compare("pronta", Boxes);
                if (Rounds > 0)
                {
                    yield return PlayMatch();
                }
            }

            if (Rounds > 0)
            {
                string before = Describe();
                yield return AbandonMatch();
                if (!HarnessPlugin.IsLastStage)
                {
                    // Vai do menu para a próxima etapa com a lista de jogadores que o jogo guardou.
                    HarnessPlugin.FinishStage("partida local");
                    yield break;
                }

                yield return OpenRoom();
                string after = Describe();
                LocalBoxCheck.Row($"sala aberta depois de abandonar a partida, escolhas {(after == before ? "mantidas" : $"MUDARAM: {after}")}", Boxes);
            }

            yield return BackToMenu();
            HarnessPlugin.FinishStage(Rounds == 0 ? "só a sala" : "partida local completa");
        }

        // Em volta de uma partida online, a local é curta.
        private static int Matches => TestSettings.LocalAround > 0 ? 1 : TestSettings.Matches;

        private static int Rounds => TestSettings.LocalAround > 0 ? 1 : TestSettings.Rounds;

        private static CharacterSelectBox[] Boxes => CharacterSelectHandler.selfRef.characterSelectBoxes;

        private static IEnumerable<CharacterSelectBox> Taken => Boxes.Where(box => box.menuState != CharSelectMenu.join);

        private static IEnumerator OpenRoom()
        {
            PlayButton local = FindObjectsOfType<PlayButton>().First(button => !button.startOnlineInstead && !button.startTutorialInstead);
            local.InputActive = true;
            local.Click();
            yield return WaitScene(scene => scene.name == "CharacterSelect");
            yield return new WaitForSecondsRealtime(1.5f);
        }

        // Um por vez, na ordem de chegada; a pessoa do teclado clica na vaga livre com o mouse.
        private static IEnumerator Join()
        {
            for (int person = 1; person <= TestSettings.LocalPlayers; person++)
            {
                if (person == TestSettings.KeyboardPerson)
                {
                    int free = System.Array.FindIndex(Boxes, box => box.menuState == CharSelectMenu.join);
                    ClickOn((RectTransform)Boxes[free].joinColor.transform);
                }
                else
                {
                    yield return Press(InputSystem.AddDevice<Gamepad>(), GamepadButton.South);
                }

                yield return new WaitForSecondsRealtime(0.5f);
                int inside = Taken.Count();
                LocalBoxCheck.Row($"pessoa {person} ({(person == TestSettings.KeyboardPerson ? "clique do mouse" : "A no controle")}) {(inside == person ? "entrou" : "NÃO ENTROU")}", Boxes);
            }
        }

        // Quem está na 2ª vaga sai e entra de novo; quando ninguém mais cabe na frente, a vaga dele é a primeira livre.
        private static IEnumerator LeaveAndReturn()
        {
            Gamepad pad = Boxes[1].currentGamePad;
            if (pad == null)
            {
                yield break;
            }

            yield return Press(pad, GamepadButton.East);
            yield return new WaitForSecondsRealtime(0.5f);
            LocalBoxCheck.Row("a pessoa da vaga 2 saiu", Boxes);
            yield return Press(pad, GamepadButton.South);
            yield return new WaitForSecondsRealtime(0.5f);
            LocalBoxCheck.Row($"a pessoa voltou para a vaga {System.Array.FindIndex(Boxes, box => box.currentGamePad == pad && box.menuState != CharSelectMenu.join) + 1}", Boxes);
        }

        // Todos abrem a lista de habilidades ao mesmo tempo, a tela mais cheia da sala, e escolhem a do lado.
        private static IEnumerator ChooseFromList()
        {
            yield return PressAll(GamepadButton.DpadDown, Key.S);
            yield return PressAll(GamepadButton.South, Key.Enter);
            yield return Photo("lista");
            LocalBoxCheck.Compare("com a lista aberta", Boxes);
            List<int> before = FirstAbilities();
            yield return PressAll(GamepadButton.DpadRight, Key.D);
            yield return PressAll(GamepadButton.South, Key.Enter);
            HarnessPlugin.Log.LogInfo($"[sala local] habilidade de cima antes e depois da lista: {string.Join(",", before)} > {string.Join(",", FirstAbilities())}");
        }

        private static List<int> FirstAbilities() => Taken.Select(box => ((SelectAbility)box.selectables[2]).SelectedIndex).ToList();

        private IEnumerator Choose()
        {
            TeamSelector first = Selector(Boxes[0]);
            var visited = new List<int> { first.selectedIndex };
            for (int i = 0; i < first.teams.teamColors.Length; i++)
            {
                first.Move(true);
                visited.Add(first.selectedIndex);
                yield return new WaitForSecondsRealtime(0.1f);
            }

            HarnessPlugin.Log.LogInfo($"[sala local] setas de time do jogador 1: {string.Join(" > ", visited)}");
            int person = 0;
            foreach (CharacterSelectBox box in Taken)
            {
                if (TestSettings.Teams.Length > person)
                {
                    Selector(box).Select(TestSettings.Teams[person]);
                }

                person++;
                foreach (SelectAbility ability in box.selectables.OfType<SelectAbility>())
                {
                    // 1 é a habilidade aleatória; o jogador 2 escolhe só ela, para mostrar o sorteio.
                    ability.Select(person == 2 ? 1 : random.Next(2, ability.abilityIcons.sprites.Count));
                }
            }
        }

        private static IEnumerator GetReady()
        {
            foreach (CharacterSelectBox box in Taken.Where(box => box.UseskeyboardMouse).ToList())
            {
                box.OnEnterReady();
            }

            yield return PressAll(GamepadButton.Start, null);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!(CharacterSelectHandler.startButtonAvailable && CharacterSelectHandler.allReadyForMoreThanOneFrame) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            LocalBoxCheck.Row($"todos prontos, começar liberado: {CharacterSelectHandler.startButtonAvailable}", Boxes);
        }

        private IEnumerator PlayMatch()
        {
            string before = Describe();
            HarnessPlugin.Log.LogInfo($"[sala local] escolhas: {before}; habilidades de cima {string.Join(",", FirstAbilities())}");
            yield return StartMatch();
            for (int i = 1; i <= Rounds; i++)
            {
                yield return PlayRound(last: i == Rounds);
            }

            yield return WaitScene(scene => scene.name == "CharacterSelect");
            yield return new WaitForSecondsRealtime(1.5f);
            string after = Describe();
            LocalBoxCheck.Row($"de volta à sala, escolhas {(after == before ? "mantidas" : $"MUDARAM: {after}")}", Boxes);
            yield return Photo("volta");
        }

        // Quem está pronto começa a partida com A; aqui, a última pessoa.
        private static IEnumerator StartMatch()
        {
            CharacterSelectBox last = Taken.Last();
            if (last.UseskeyboardMouse)
            {
                CharacterSelectHandler.TryStartGame();
            }
            else
            {
                yield return Press(last.currentGamePad, GamepadButton.South);
            }
        }

        private static IEnumerator WaitSpawns()
        {
            yield return WaitScene(scene => scene.buildIndex >= 6);
            while (GameSessionHandler.selfRef == null || GameSessionHandler.selfRef.slimeControllers == null || GameSessionHandler.selfRef.slimeControllers.Length == 0)
            {
                yield return null;
            }
        }

        // A última pessoa abre o menu de pausa no começo da rodada, vai até SAIR e confirma.
        private IEnumerator AbandonMatch()
        {
            yield return GetReady();
            yield return StartMatch();
            yield return WaitSpawns();
            yield return new WaitForSecondsRealtime(2f);
            if (HarnessPlugin.IsLastStage && TestSettings.Index == 0)
            {
                yield return WaitFriendsLeaveSteamRoom();
            }

            var last = new List<Player> { PlayerHandler.Get().PlayerList().Last() };
            yield return PressAllPlaying(GamepadButton.Start, Key.Escape, last);
            yield return PressAllPlaying(GamepadButton.DpadRight, Key.D, last);
            yield return Photo("pausa");
            yield return ExpectStillPlaying();
            yield return PressAllPlaying(GamepadButton.South, Key.Enter, last);
            yield return WaitScene(scene => scene.name == "MainMenu");
            HarnessPlugin.Log.LogInfo($"[sala local] partida abandonada pelo menu de pausa; o jogo guardou {PlayerHandler.Get().NumberOfPlayers()} jogadores.");
            yield return new WaitForSecondsRealtime(1.5f);
        }

        // Depois de uma partida online, o grupo continua na mesma sala da Steam, mesmo com cada um jogando no próprio PC. As
        // outras cópias abandonam a partida delas e saem dessa sala; a partida daqui não pode sentir.
        private static IEnumerator WaitFriendsLeaveSteamRoom()
        {
            List<SteamConnection> friends = SteamManager.instance.connectedPlayers;
            if (friends.Count == 0)
            {
                yield break;
            }

            int before = friends.Count;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (friends.Count > 0 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            yield return new WaitForSecondsRealtime(1f);
            HarnessPlugin.Log.LogInfo($"[sala local] amigos que ainda estavam na sala da Steam: {before}; agora: {friends.Count}; cena {SceneManager.GetActiveScene().name}.");
            yield return ExpectStillPlaying();
        }

        private static IEnumerator ExpectStillPlaying()
        {
            if (SceneManager.GetActiveScene().buildIndex < 6)
            {
                HarnessPlugin.Quit("A PARTIDA LOCAL FECHOU SOZINHA");
                yield return new WaitForSecondsRealtime(60f);
            }
        }

        private IEnumerator PlayRound(bool last)
        {
            round++;
            yield return WaitSpawns();
            LogSpawns();
            if (round == 1)
            {
                yield return Photo("rodada");
            }

            playing = true;
            Time.timeScale = GameSpeed;
            float started = Time.realtimeSinceStartup;
            while (!GameSessionHandler.GameIsPaused && Time.realtimeSinceStartup - started < TestSettings.MaxSceneSeconds)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            playing = false;
            ReleaseEverything();
            if (!GameSessionHandler.GameIsPaused)
            {
                HarnessPlugin.Quit($"TRAVOU: a rodada {round} não acabou");
                yield break;
            }

            HarnessPlugin.Log.LogInfo($"[rodada {round}] acabou aos {(float)Updater.SimTimeSinceLevelLoaded:F0} s de jogo.");
            yield return new WaitForSecondsRealtime(4f);
            LogScore();
            CharacterStatsList stats = WinnerTriangleCanvas.instance.charStatsList;
            if (round == 1)
            {
                yield return Photo("placar");
                yield return PressAllPlaying(GamepadButton.DpadUp, Key.W);
                yield return Photo("placar-listas");
                yield return CloseAbilityLists();
            }

            if (last)
            {
                yield return ClickUntilSceneChanges("trocar habilidades", stats.OnClick_AbilitySelect);
                yield break;
            }

            if (TestSettings.Levels.Length > 0)
            {
                GameSession.SetCurrentLevel((byte)TestSettings.Levels[(round - 1) % TestSettings.Levels.Length]);
            }

            yield return ClickUntilSceneChanges("próxima fase", stats.OnClick_NextLevel);
        }

        // Como uma pessoa faria: se alguém está com a lista de habilidades aberta, o jogo não avança; fecha e clica de novo.
        private static IEnumerator ClickUntilSceneChanges(string button, System.Action click)
        {
            int before = SceneManager.GetActiveScene().handle;
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                click();
                float deadline = Time.realtimeSinceStartup + 2.5f;
                while (Time.realtimeSinceStartup < deadline)
                {
                    if (SceneManager.GetActiveScene().handle != before)
                    {
                        yield break;
                    }

                    yield return null;
                }

                yield return CloseAbilityLists();
            }

            HarnessPlugin.Quit($"TRAVOU no botão {button}");
        }

        // Um controle que ainda não entrou tenta entrar (só não pode com a sala cheia) e depois volta para o menu, com a
        // fileira do tamanho em que estiver. A sala aberta de novo tem de estar vazia.
        private static IEnumerator BackToMenu()
        {
            Gamepad extra = InputSystem.AddDevice<Gamepad>();
            if (Taken.Count() == Boxes.Length)
            {
                yield return Press(extra, GamepadButton.South);
                bool joined = CharacterSelectBox.deviceIds.Contains(extra.deviceId);
                HarnessPlugin.Log.LogInfo($"[sala local] mais um controle com a sala cheia: {(joined ? "ENTROU" : "ficou de fora")}.");
            }

            yield return PressAndHold(extra, GamepadButton.Select, 0.15f);
            HarnessPlugin.Screenshot("saindo");
            yield return WaitScene(scene => scene.name == "MainMenu");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return OpenRoom();
            LocalBoxCheck.Row("sala aberta de novo", Boxes);
        }

        private void Update()
        {
            WindowPlacement.Update();
            sinceInput += Time.unscaledDeltaTime * GameSpeed;
            if (!playing || sinceInput < 1f / 60f)
            {
                return;
            }

            sinceInput = 0f;
            foreach (Player player in PlayerHandler.Get().PlayerList())
            {
                if (!brains.TryGetValue(player.Id, out BotBrain brain))
                {
                    brains[player.Id] = brain = new BotBrain(player.Id * 977 + TestSettings.Seed * 7717);
                }

                var input = new InputPacket();
                brain.Decide(player, ref input);
                if (player.UsesKeyboardAndMouse)
                {
                    SendKeyboard(input);
                }
                else
                {
                    SendGamepad((Gamepad)player.inputDevice, input);
                }
            }
        }

        private static void SendGamepad(Gamepad pad, InputPacket input)
        {
            var state = new GamepadState { leftStick = (Vector2)Player.InputProfile.inputVectorFromByte(input.joystickAngle) };
            state = state.WithButton(GamepadButton.South, input.jump).WithButton(GamepadButton.West, input.ab1)
                .WithButton(GamepadButton.East, input.ab2).WithButton(GamepadButton.North, input.ab3);
            InputSystem.QueueStateEvent(pad, state);
        }

        private static void SendKeyboard(InputPacket input)
        {
            var keys = new List<Key>();
            if (input.a) { keys.Add(Key.A); }
            if (input.d) { keys.Add(Key.D); }
            if (input.w) { keys.Add(Key.W); }
            if (input.jump) { keys.Add(Key.Space); }
            if (input.ab3) { keys.Add(Key.E); }
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys.ToArray()));

            var mouse = new MouseState
            {
                position = new Vector2(Screen.width, Screen.height) / 2f + (Vector2)Player.InputProfile.inputVectorFromByte(input.joystickAngle) * 300f
            };
            InputSystem.QueueStateEvent(Mouse.current, mouse.WithButton(MouseButton.Left, input.ab1).WithButton(MouseButton.Right, input.ab2));
        }

        private static void ReleaseEverything()
        {
            foreach (Gamepad pad in Gamepad.all)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState());
            }

            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            InputSystem.QueueStateEvent(Mouse.current, new MouseState());
        }

        private static IEnumerator CloseAbilityLists()
        {
            List<Player> open = PlayerHandler.Get().PlayerList().Where(player => player.HasAbilitySelectOpenend).ToList();
            HarnessPlugin.Log.LogInfo($"[placar] com a lista de habilidades aberta: {(open.Count == 0 ? "ninguém" : string.Join(",", open.Select(player => player.Id)))}");
            if (open.Count > 0)
            {
                yield return PressAllPlaying(GamepadButton.South, Key.Enter, open);
                yield return new WaitForSecondsRealtime(1.5f);
            }
        }

        // Todos os que estão na sala apertam juntos, no mesmo frame.
        private static IEnumerator PressAll(GamepadButton button, Key? key)
        {
            return PressTogether(Taken.Where(box => box.currentGamePad != null).Select(box => box.currentGamePad), button,
                Taken.Any(box => box.UseskeyboardMouse) ? key : null);
        }

        private static IEnumerator PressAllPlaying(GamepadButton button, Key key, List<Player> players = null)
        {
            players = players ?? PlayerHandler.Get().PlayerList();
            return PressTogether(players.Where(player => !player.UsesKeyboardAndMouse).Select(player => (Gamepad)player.inputDevice), button,
                players.Any(player => player.UsesKeyboardAndMouse) ? key : (Key?)null);
        }

        private static IEnumerator PressTogether(IEnumerable<Gamepad> pads, GamepadButton button, Key? key)
        {
            foreach (Gamepad pad in pads.ToList())
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            }

            if (key.HasValue)
            {
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key.Value));
            }

            yield return new WaitForSecondsRealtime(0.15f);
            ReleaseEverything();
            yield return new WaitForSecondsRealtime(0.35f);
        }

        private static IEnumerator Press(Gamepad pad, GamepadButton button)
        {
            yield return PressAndHold(pad, button, 0.15f);
            yield return new WaitForSecondsRealtime(0.35f);
        }

        private static IEnumerator PressAndHold(Gamepad pad, GamepadButton button, float seconds)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return new WaitForSecondsRealtime(seconds);
            InputSystem.QueueStateEvent(pad, new GamepadState());
        }

        // O mesmo caminho do mouse: quem recebe o clique é o que estiver por cima naquele ponto da tela.
        internal static void ClickOn(RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var click = new PointerEventData(EventSystem.current) { position = (corners[0] + corners[2]) / 2f, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click, hits);
            GameObject handler = hits.Select(hit => ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject)).FirstOrDefault();
            HarnessPlugin.Log.LogInfo($"[mouse] clique em {target.parent.name}/{target.name}: {(handler == null ? "NADA recebeu" : $"recebido por {handler.transform.parent.name}/{handler.name}")}");
            if (handler != null)
            {
                ExecuteEvents.Execute(handler, click, ExecuteEvents.pointerClickHandler);
            }
        }

        internal static IEnumerator Photo(string name)
        {
            if (!TestSettings.Screenshots)
            {
                yield break;
            }

            yield return new WaitForSecondsRealtime(1f);
            HarnessPlugin.Screenshot(name);
            UiDump.Write(name);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private static IEnumerator WaitScene(System.Func<Scene, bool> arrived)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!arrived(SceneManager.GetActiveScene()))
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    HarnessPlugin.Quit($"TRAVOU na cena {SceneManager.GetActiveScene().name}");
                    yield return new WaitForSecondsRealtime(60f);
                }

                yield return null;
            }
        }

        private static TeamSelector Selector(CharacterSelectBox box) => box.selectables[1].GetComponent<TeamSelector>();

        private static string Describe()
        {
            return string.Join("; ", Taken.Select(box =>
            {
                PlayerInit init = box.playerInit;
                string device = box.UseskeyboardMouse ? "teclado" : $"controle {box.currentGamePad.deviceId}";
                return $"vaga {box.RectangleIndex + 1} {device} time {init.team} cor {init.color}";
            }));
        }

        private void LogSpawns()
        {
            var text = new StringBuilder($"[rodada {round}] fase {GameSession.CurrentLevel()} ({SceneManager.GetActiveScene().name}) nascimentos:");
            List<Player> players = PlayerHandler.Get().PlayerList();
            SlimeController[] slimes = GameSessionHandler.selfRef.slimeControllers;
            for (int i = 0; i < slimes.Length && i < players.Count; i++)
            {
                Vector2 position = slimes[i].transform.position;
                text.Append(string.Format(CultureInfo.InvariantCulture, " P{0}/time{1}=({2:F2},{3:F2})", players[i].Id, players[i].Team, position.x, position.y));
            }

            HarnessPlugin.Log.LogInfo(text.ToString());
            Player random = players.FirstOrDefault(player => player.Id == 2);
            if (random != null)
            {
                HarnessPlugin.Log.LogInfo($"[rodada {round}] sorteio do jogador 2: {string.Join("+", random.CurrentAbilities.Select(ability => ability.name.Replace("(Clone)", "")))}");
            }
        }

        private void LogScore()
        {
            IEnumerable<string> scores = PlayerHandler.Get().PlayerList()
                .Select(player => $"P{player.Id}={player.GamesWon}v/{player.Kills}k/{player.CauseOfDeath}{(player.WonThisRound ? "*" : "")}");
            HarnessPlugin.Log.LogInfo($"[rodada {round}] placar: {string.Join(" ", scores)}");
            GeyserWatch.LogRound(round);
            ShieldWatch.LogRound(round);
        }

        // Estado do gerador do jogo logo antes de sortear habilidades: igual em toda abertura do jogo = sorteio repetido.
        [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.SpawnPlayers))]
        internal static class RandomStatePatch
        {
            private static void Prefix()
            {
                HarnessPlugin.Log.LogInfo($"[sorteio] {SceneManager.GetActiveScene().name}: estado do gerador {Updater.random.state:X8}.");
            }
        }

        // Quanto a sala demora a mais para abrir com as vagas novas.
        [HarmonyPatch(typeof(CharacterSelectHandler), nameof(CharacterSelectHandler.Start))]
        internal static class RoomStartTimePatch
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(out Stopwatch __state)
            {
                __state = Stopwatch.StartNew();
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Stopwatch __state)
            {
                HarnessPlugin.Log.LogInfo($"[sala local] abriu com {Boxes.Length} vagas em {__state.Elapsed.TotalMilliseconds:F0} ms.");
            }
        }
    }
}
