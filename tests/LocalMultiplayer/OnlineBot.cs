using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BoplFixedMath;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BoplLocalMultiplayer
{
    // Joga sozinho pelo mesmo caminho de uma pessoa: aceita o convite, clica em Online, escolhe habilidades, fica
    // pronto; o host clica em START, avança as rodadas e no fim volta para o lobby.
    internal sealed class OnlineBot : MonoBehaviour
    {
        private const string LobbyScene = "ChSelect_online";

        public static int Round { get; private set; }

        private readonly System.Random random = new System.Random(TestSettings.Index * 101 + 13 + TestSettings.Seed * 7717);
        private string sceneName;
        private float sinceScene;
        private float sinceProgress;
        private Fix lastSimTime;
        private float sinceInvite = 1000f;
        private float sinceSelect;
        private float sinceStartAvailable;
        private float sinceWinnerScreen;
        private bool clickedOnline;
        private bool choseAbilities;
        private bool openedAbilities;
        private bool closedAbilities;
        private bool lobbyCaptured;
        private bool lobbyLogged;
        private bool selectCaptured;
        private bool spawnsLogged;
        private bool matchCaptured;
        private bool suddenDeathLogged;
        private bool winnerCaptured;
        private bool advanced;
        private bool finished;
        private bool kicked;
        private bool leaverGone;
        private bool internetFell;
        private bool backInMenu;
        private int lobbyVisits;
        private float lastTeamMove;
        private readonly List<int> teamsVisited = new List<int>();
        private Gamepad gamepad;

        private bool UsesGamepad => TestSettings.GamepadEvery > 0 && TestSettings.Index % TestSettings.GamepadEvery == TestSettings.GamepadEvery - 1;

        private IEnumerator Start()
        {
            HarnessPlugin.AddMissingDevices();
            enabled = false;
            yield return HarnessPlugin.WaitForOtherCopies();
            enabled = true;
        }

        private void Update()
        {
            WindowPlacement.Update();
            if (finished)
            {
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            string key = $"{scene.name}#{scene.handle}";
            if (key != sceneName)
            {
                sceneName = key;
                OnEnterScene(scene);
            }

            sinceScene += Time.unscaledDeltaTime;
            sinceInvite += Time.unscaledDeltaTime;
            sinceProgress += Time.unscaledDeltaTime;
            if (scene.buildIndex >= 6 && !GameSessionHandler.GameIsPaused && Updater.SimTimeSinceLevelLoaded != lastSimTime)
            {
                lastSimTime = Updater.SimTimeSinceLevelLoaded;
                sinceProgress = 0f;
            }

            if (TestSettings.LeaverComesBack && !leaverGone && Round > 0)
            {
                leaverGone = SteamManager.instance.connectedPlayers.All(player => FakeSteam.IndexOf(player.id) != TestSettings.LeaverIndex);
            }

            if (sinceProgress > TestSettings.MaxSceneSeconds)
            {
                HarnessPlugin.Screenshot("travou");
                if (CharacterSelectHandler_online.selfRef != null)
                {
                    CharacterSelectHandler_online handler = CharacterSelectHandler_online.selfRef;
                    LogLobby($"travou em {handler.characterSelectBox.menuState}, esperando {ExpectedGuests()} convidados, " +
                             $"esperando resposta: {CharacterSelectHandler_online.awaitingReadyResponse}, começar liberado: {CharacterSelectHandler_online.startButtonAvailable}, " +
                             $"dono: {SteamManager.LocalPlayerIsLobbyOwner}", handler);
                }

                Finish($"TRAVOU na cena {scene.name} por {TestSettings.MaxSceneSeconds} s");
                return;
            }

            if (scene.name == "MainMenu")
            {
                UpdateMenu();
            }
            else if (scene.name == LobbyScene)
            {
                UpdateLobby();
            }
            else if (scene.buildIndex >= 6)
            {
                UpdateMatch();
            }
        }

        private void OnEnterScene(Scene scene)
        {
            sinceScene = 0f;
            sinceProgress = 0f;
            clickedOnline = false;
            choseAbilities = false;
            lobbyCaptured = false;
            lobbyLogged = false;
            sinceSelect = 0f;
            sinceStartAvailable = 0f;
            HarnessPlugin.Log.LogInfo($"[bot] cena {scene.name} ({scene.buildIndex}), {Time.realtimeSinceStartup:F0} s.");
            if (scene.name == LobbyScene)
            {
                lobbyVisits++;
            }
            else if (scene.name == "MainMenu" && Round > 0 && (TestSettings.CrashIndex < 0 || lobbyVisits >= TestSettings.Matches))
            {
                backInMenu = true;
                matchCaptured = false;
            }
            else if (scene.buildIndex >= 6)
            {
                Round++;
                spawnsLogged = false;
                matchCaptured = false;
                suddenDeathLogged = false;
                winnerCaptured = false;
                advanced = false;
                openedAbilities = false;
                closedAbilities = false;
                sinceWinnerScreen = 0f;
            }
        }

        private void UpdateMenu()
        {
            SteamManager steam = SteamManager.instance;
            if (steam == null || sinceScene < 2f)
            {
                return;
            }

            if (backInMenu)
            {
                if (!matchCaptured)
                {
                    matchCaptured = true;
                    HarnessPlugin.Screenshot("menu-volta");
                }
                else if (sinceScene > 3f)
                {
                    Finish("voltou ao menu depois da partida");
                }

                return;
            }

            if (TestSettings.Index == TestSettings.OutsiderIndex)
            {
                UpdateOutsider();
                return;
            }

            // Depois de uma queda, ou de sair de uma partida local, a sala é outra: quem convida manda o id novo, até todos
            // entrarem.
            if (TestSettings.IsHost && (Round > 0 || TestSettings.LocalAround > 0) && sinceInvite > 1f)
            {
                sinceInvite = 0f;
                FakeSteam.InviteEveryone(steam.currentLobby.Id);
            }

            bool inHostLobby = steam.currentLobby.Id.Value == FakeSteam.HostLobbyId;
            if (!TestSettings.IsHost && !inHostLobby)
            {
                // Ao abrir, o jogo leva um instante para criar a própria sala; ninguém aceita um convite antes disso.
                if (steam.currentLobby.Id.Value == 0 && sinceScene < 15f)
                {
                    return;
                }

                float inviteDelay = TestSettings.IsLate ? TestSettings.LateSeconds : 3f + TestSettings.Index * 0.5f;
                if (sinceScene > inviteDelay && sinceInvite > 4f)
                {
                    sinceInvite = 0f;
                    FakeSteam.AcceptInvite();
                }

                return;
            }

            if (!clickedOnline && sinceScene > 3.5f + TestSettings.Index * 0.7f)
            {
                PlayButton online = FindObjectsOfType<PlayButton>().FirstOrDefault(button => button.startOnlineInstead);
                if (online != null)
                {
                    clickedOnline = true;
                    HarnessPlugin.Screenshot("menu");
                    UiDump.Write("menu");
                    online.InputActive = true;
                    online.Click();
                }
            }
        }

        private void UpdateLobby()
        {
            CharacterSelectHandler_online handler = CharacterSelectHandler_online.selfRef;
            if (handler == null || sinceScene < 1.5f)
            {
                return;
            }

            if (TestSettings.Index == TestSettings.LeaveRoomIndex && !TestSettings.IsReturning && lobbyVisits == 2
                && sinceScene > TestSettings.LeaveRoomAfterSeconds)
            {
                Finish("saiu da sala entre as partidas, de propósito");
                return;
            }

            CharacterSelectBox box = handler.characterSelectBox;
            int matchesToPlay = TestSettings.Matches - (TestSettings.MissesFirstMatch ? 1 : 0);
            if (lobbyVisits > matchesToPlay)
            {
                // Volta ao lobby no fim do teste: confere se o estado voltou inteiro e termina.
                if (!lobbyCaptured && sinceScene > 4f)
                {
                    lobbyCaptured = true;
                    LogLobby("de volta ao lobby", handler);
                    HarnessPlugin.Screenshot("lobby-volta");
                }

                if (sinceScene > 7f)
                {
                    finished = true;
                    HarnessPlugin.FinishStage("partida completa");
                }

                return;
            }

            if (box.menuState == CharSelectMenu.join)
            {
                JoinBox(box);
                return;
            }

            if (box.menuState == CharSelectMenu.select)
            {
                sinceSelect += Time.unscaledDeltaTime;
                if (!choseAbilities)
                {
                    choseAbilities = true;
                    ChooseOptions(box);
                }
                else if (TestSettings.Screenshots && !selectCaptured && sinceSelect > 1f)
                {
                    selectCaptured = true;
                    HarnessPlugin.Screenshot("escolha");
                    UiDump.Write("escolha");
                }
                else if (sinceSelect > 1.5f + TestSettings.Index * 0.3f)
                {
                    if (TestSettings.TeamMoves > 0 && !MoveTeams(box))
                    {
                        return;
                    }

                    sinceSelect = 0f;
                    box.OnEnterReady();
                }

                return;
            }

            if (TestSettings.KickLast && !kicked && lobbyLogged && lobbyVisits == 1 && SteamManager.instance.currentLobby.Id.Value != FakeSteam.HostLobbyId)
            {
                Finish("expulso da sala");
                return;
            }

            if (!CharacterSelectHandler_online.IsLocalPlayerReady())
            {
                return;
            }

            int connected = SteamManager.instance.connectedPlayers.Count(player => player.Connected);
            if (connected < ExpectedGuests() || (TestSettings.LeaveRoomIndex >= 0 && connected > ExpectedGuests()))
            {
                return;
            }

            sinceStartAvailable = CharacterSelectHandler_online.startButtonAvailable ? sinceStartAvailable + Time.unscaledDeltaTime : 0f;
            if (sinceStartAvailable > 1.5f && !lobbyLogged)
            {
                lobbyLogged = true;
                LogLobby("todos prontos", handler);
                HarnessPlugin.Screenshot($"lobby{lobbyVisits}");
                UiDump.Write("lobby");
                if (TestSettings.KickLast && SteamManager.LocalPlayerIsLobbyOwner && !kicked)
                {
                    Kick();
                }
            }

            if (SteamManager.LocalPlayerIsLobbyOwner && sinceStartAvailable > 3f + TestSettings.LobbyWaitSeconds)
            {
                CharacterSelectHandler_online.TryStartGame();
            }
        }

        // Um amigo que não instalou o mod aceita o convite: o jogo dele tem de dizer por que não entrou, e a sala dos
        // outros tem de começar mesmo assim.
        private void UpdateOutsider()
        {
            bool isMember = FakeSteam.Find(FakeSteam.HostLobbyId) != null;
            if (!isMember && sinceInvite > 4f && sinceScene > 6f)
            {
                sinceInvite = 0f;
                FakeSteam.AcceptInvite();
            }
            else if (isMember && !selectCaptured && sinceInvite > 2f)
            {
                selectCaptured = true;
                HarnessPlugin.Screenshot("recusa");
            }
            else if (selectCaptured && sinceInvite > 40f)
            {
                Finish($"sem o mod, ficou na cena {SceneManager.GetActiveScene().name}");
            }
        }

        // Depois que todos entraram, aperta a seta de time algumas vezes, uma por meio segundo, e anota por onde passou.
        private bool MoveTeams(CharacterSelectBox box)
        {
            if (SteamManager.instance.connectedPlayers.Count(player => player.Connected) < ExpectedGuests())
            {
                return false;
            }

            var selector = box.selectables[1].GetComponent<TeamSelector>();
            if (teamsVisited.Count == 0)
            {
                teamsVisited.Add(selector.selectedIndex);
            }

            if (teamsVisited.Count > TestSettings.TeamMoves)
            {
                HarnessPlugin.Log.LogInfo($"[lobby] setas de time: {string.Join(" > ", teamsVisited)}");
                return true;
            }

            if (Time.unscaledTime - lastTeamMove > 0.5f)
            {
                lastTeamMove = Time.unscaledTime;
                selector.Move(TestSettings.Index % 2 == 0);
                teamsVisited.Add(selector.selectedIndex);
            }

            return false;
        }

        private void Kick()
        {
            kicked = true;
            List<SteamConnection> guests = SteamManager.instance.connectedPlayers;
            int square = guests.Count - 1;
            SteamFrameButton avatar = FindObjectOfType<SteamFrame>().squares[square];
            HarnessPlugin.Log.LogInfo($"[lobby] expulsando {guests[square].steamName} pelo avatar {square + 1} (clicável: {avatar.isActiveAndEnabled && avatar.button.IsInteractable()}).");
            avatar.button.onClick.Invoke();
        }

        // Quantos outros jogadores devem estar na sala antes de começar esta partida.
        private int ExpectedGuests()
        {
            bool firstMatch = !TestSettings.MissesFirstMatch && lobbyVisits == 1;
            int others = TestSettings.Count - 1;
            if (TestSettings.LateSeconds > 0 && firstMatch)
            {
                others--;
            }

            if (TestSettings.OutsiderIndex >= 0)
            {
                others--;
            }

            if (kicked)
            {
                others--;
            }

            bool someoneLeft = TestSettings.QuitIndex >= 0 || TestSettings.CrashIndex >= 0 || TestSettings.LeaveRoomIndex >= 0;
            bool everyoneIsBack = TestSettings.IsReturning || leaverGone;
            return someoneLeft && !firstMatch && !everyoneIsBack ? others - 1 : others;
        }

        private void JoinBox(CharacterSelectBox box)
        {
            if (!UsesGamepad)
            {
                box.joinColor.GetComponent<CharSelectClickToJoin>().OnPointerClick(null);
                return;
            }

            gamepad ??= InputSystem.AddDevice<Gamepad>();
            box.UseskeyboardMouse = false;
            box.currentGamePad = gamepad;
            CharacterSelectBox.deviceIds[box.RectangleIndex] = gamepad.deviceId;
            box.OnEnterSelect();
        }

        private void ChooseOptions(CharacterSelectBox box)
        {
            for (int i = 2; i <= 4; i++)
            {
                var ability = (SelectAbility)box.selectables[i];
                int choice = random.Next(1, ability.abilityIcons.sprites.Count);
                if (TestSettings.Abilities.Length > 0)
                {
                    string wanted = TestSettings.Abilities[(i - 2) % TestSettings.Abilities.Length];
                    choice = ability.abilityIcons.sprites.FindIndex(icon => icon.name == wanted);
                    if (choice < 0)
                    {
                        HarnessPlugin.Log.LogError($"Habilidade '{wanted}' não existe. Opções: {string.Join(", ", ability.abilityIcons.sprites.Select(icon => icon.name))}");
                        choice = 1;
                    }
                }

                ability.Select(choice);
            }

            if (TestSettings.Teams.Length > TestSettings.Index)
            {
                // Pela seta, como uma pessoa, dando a volta se já estiver nele: o mod só troca o time de quem ainda não mexeu nela.
                var selector = box.selectables[1].GetComponent<TeamSelector>();
                int presses = 0;
                do
                {
                    selector.Move(true);
                    presses++;
                }
                while (presses < selector.teams.Length && selector.selectedIndex != TestSettings.Teams[TestSettings.Index]);
            }
        }

        private void UpdateMatch()
        {
            GameSessionHandler session = GameSessionHandler.selfRef;
            if (session == null)
            {
                return;
            }

            if (!spawnsLogged && session.slimeControllers != null && session.slimeControllers.Length > 0 && !GameSessionHandler.HasGameEnded())
            {
                spawnsLogged = true;
                LogSpawns(session);
                LogAbilities();
                if (TestSettings.DrawsLevels && Round % TestSettings.Rounds == 1 % TestSettings.Rounds)
                {
                    LeaveInTheBag(TestSettings.Levels);
                }
            }

            if (!matchCaptured && sinceScene > 4f)
            {
                matchCaptured = true;
                HarnessPlugin.Screenshot($"rodada{Round}");
            }

            if (!suddenDeathLogged && GameSessionHandler.SuddenDeathInProgress)
            {
                suddenDeathLogged = true;
                int alive = PlayerHandler.Get().PlayerList().Count(player => player.IsAlive);
                HarnessPlugin.Log.LogInfo($"[rodada {Round}] morte súbita aos {(float)session.TimeBeforeSuddenDeath:F0} s, com {alive} vivos.");
            }

            if (Round == TestSettings.OutageRound && sinceScene > TestSettings.OutageAfterSeconds && !internetFell)
            {
                internetFell = true;
                HarnessPlugin.Log.LogInfo($"[rodada {Round}] a internet daqui caiu por {TestSettings.OutageSeconds} s.");
                Wire.StartOutage(TestSettings.OutageSeconds);
            }

            if (TestSettings.Index == TestSettings.QuitIndex && !TestSettings.IsReturning && Round >= TestSettings.QuitRound
                && sinceScene > TestSettings.QuitAfterSeconds)
            {
                if (TestSettings.QuitThroughMenu)
                {
                    // O que ExitGameMenu faz quando a pessoa confirma SAIR; o teste desta cópia acaba no menu.
                    GameSessionHandler.LeaveGame(abandonLobbyEntirely: false, sendOthersBackToAbilitySelect: true);
                    return;
                }

                Finish("saiu no meio da partida, de propósito");
                return;
            }

            if (TestSettings.Index == TestSettings.CrashIndex && Round >= TestSettings.QuitRound && sinceScene > 5f)
            {
                HarnessPlugin.Vanish("caiu no meio da partida, de propósito");
                return;
            }

            if (!GameSessionHandler.GameIsPaused || WinnerTriangleCanvas.instance == null || !WinnerTriangleCanvas.instance.gameObject.activeInHierarchy)
            {
                return;
            }

            sinceWinnerScreen += Time.unscaledDeltaTime;
            if (!winnerCaptured && sinceWinnerScreen > 3.5f)
            {
                winnerCaptured = true;
                LogScore();
                HarnessPlugin.Screenshot($"placar{Round}");
                UiDump.Write($"placar{Round}");
            }

            if (TestSettings.SwapAbilities)
            {
                SwapAbility();
            }

            // O dono da sala muda se quem criou sair no meio.
            if (SteamManager.LocalPlayerIsLobbyOwner && !advanced && sinceWinnerScreen > (TestSettings.SwapAbilities ? 11f : 5f))
            {
                advanced = true;
                CharacterStatsList stats = WinnerTriangleCanvas.instance.charStatsList;
                if (Round % TestSettings.Rounds == 0)
                {
                    stats.OnClick_AbilitySelect();
                    return;
                }

                if (TestSettings.DrawsLevels)
                {
                    HarnessPlugin.Log.LogInfo($"[rodada {Round}] o jogo sorteou a fase {GameSession.CurrentLevel()}, entre {GameSession.playedLevelsBag.Length}.");
                }

                stats.OnClick_NextLevel();
            }
        }

        // No começo da partida, como se todas as outras fases já tivessem saído; daí em diante a sacola é do jogo. Se
        // a que está aberta for a última, o jogo enche a sacola e volta ao Level1.
        private static void LeaveInTheBag(int[] levels)
        {
            for (int i = 0; i < GameSession.playedLevelsBag.Length; i++)
            {
                GameSession.playedLevelsBag[i] = !levels.Contains(i);
            }
        }

        // Quem perdeu abre a própria bolinha no rodapé, troca a primeira habilidade e fecha, como uma pessoa faria.
        private void SwapAbility()
        {
            AbilitySelectController mine = FindObjectsOfType<AbilitySelectController>()
                .FirstOrDefault(controller => controller.isActiveAndEnabled && controller.player != null && controller.player.IsLocalPlayer);
            if (mine == null)
            {
                return;
            }

            if (!openedAbilities && sinceWinnerScreen > 6f)
            {
                openedAbilities = true;
                mine.openCloseMenuNextFrame = true;
            }
            else if (openedAbilities && !closedAbilities && sinceWinnerScreen > 8f)
            {
                closedAbilities = true;
                HarnessPlugin.Screenshot($"troca{Round}");
                mine.abilityCirclesParent.Right();
                mine.openCloseMenuNextFrame = true;
            }
        }

        private static void LogAbilities()
        {
            IEnumerable<string> choices = PlayerHandler.Get().PlayerList().Select(player => $"P{player.Id}={string.Join("+", player.Abilities.Select(ability => ability.name))}");
            HarnessPlugin.Log.LogInfo($"[rodada {Round}] habilidades: {string.Join(" ", choices)}");
        }

        private static void LogLobby(string moment, CharacterSelectHandler_online handler)
        {
            var text = new StringBuilder($"[lobby] {moment}: eu time {handler.characterSelectBox.playerInit.team} cor {handler.characterSelectBox.playerInit.color}");
            foreach (SteamConnection player in SteamManager.instance.connectedPlayers)
            {
                text.Append($"; {player.steamName} time {player.lobby_team} cor {player.lobby_color} {(player.lobby_isReady ? "pronto" : "escolhendo")}");
            }

            int visible = handler.networkPlayerBoxes.Count(box => box.isVisible);
            text.Append($" | caixas visíveis {visible} de {handler.networkPlayerBoxes.Length}");
            HarnessPlugin.Log.LogInfo(text.ToString());
        }

        private static void LogSpawns(GameSessionHandler session)
        {
            var text = new StringBuilder($"[rodada {Round}] fase {GameSession.CurrentLevel()} ({SceneManager.GetActiveScene().name}) nascimentos:");
            List<Player> players = PlayerHandler.Get().PlayerList();
            for (int i = 0; i < session.slimeControllers.Length && i < players.Count; i++)
            {
                Vector2 position = session.slimeControllers[i].transform.position;
                text.Append(string.Format(CultureInfo.InvariantCulture, " P{0}/time{1}=({2:F2},{3:F2})", players[i].Id, players[i].Team, position.x, position.y));
            }

            HarnessPlugin.Log.LogInfo(text.ToString());
        }

        private static void LogScore()
        {
            IEnumerable<string> scores = PlayerHandler.Get().PlayerList()
                .Select(player => $"P{player.Id}={player.GamesWon}v/{player.Kills}k/{player.CauseOfDeath}{(player.WonThisRound ? "*" : "")}");
            HarnessPlugin.Log.LogInfo($"[rodada {Round}] {SceneManager.GetActiveScene().name} placar: {string.Join(" ", scores)}");
            GeyserWatch.LogRound(Round);
            ShieldWatch.LogRound(Round);
        }

        private void Finish(string reason)
        {
            finished = true;
            HarnessPlugin.Quit(reason);
        }
    }

    // As fases de Levels, em ordem, saem pelo sorteio do jogo, por onde também passa quem vira dono da sala no placar. Por último: o mod
    // também olha o que saiu.
    [HarmonyPatch(typeof(GameSession), nameof(GameSession.RandomBagLevel))]
    internal static class ForcedLevelPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(ref int __result)
        {
            // As partidas locais de antes e de depois escolhem a própria fase (LocalMatch).
            if (GameLobby.isOnlineGame)
            {
                __result = TestSettings.Levels[(OnlineBot.Round - 1) % TestSettings.Levels.Length];
                GameSession.currentLevel = (byte)__result;
            }
        }
    }

    // Empate forçado: mata todos no mesmo instante da simulação, igual em todas as cópias.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.UpdateSim))]
    internal static class ForcedDrawPatch
    {
        private static int lastRound;

        private static void Prefix(GameSessionHandler __instance)
        {
            int round = OnlineBot.Round;
            if (round != TestSettings.DrawRound || round == lastRound || Updater.SimTimeSinceLevelLoaded < (Fix)3L)
            {
                return;
            }

            lastRound = round;
            KillEveryone(__instance);
        }

        public static void KillEveryone(GameSessionHandler session, int exceptTeam = -1)
        {
            foreach (SlimeController slime in session.slimeControllers)
            {
                if (PlayerHandler.Get().GetPlayer(slime.playerNumber).Team != exceptTeam)
                {
                    slime.GetActivePlayerCollision()?.killPlayer(Constants.ENVIRONMENTAL_PLAYER_ID, false, true, CauseOfDeath.Accident);
                }
            }
        }
    }

    // Rodada de duração fixa, para medir a rede: ninguém morre antes da hora, e nela todos (ou todos os outros times) morrem juntos.
    [HarmonyPatch]
    internal static class FixedRoundPatch
    {
        private static bool isTimeUp;

        [HarmonyPatch(typeof(PlayerCollision), nameof(PlayerCollision.killPlayer)), HarmonyPrefix]
        private static bool Kill() => TestSettings.RoundSeconds == 0 || isTimeUp;

        [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.UpdateSim)), HarmonyPrefix]
        private static void End(GameSessionHandler __instance)
        {
            bool wasTimeUp = isTimeUp;
            isTimeUp = TestSettings.RoundSeconds > 0 && Updater.SimTimeSinceLevelLoaded >= (Fix)(long)TestSettings.RoundSeconds;
            if (isTimeUp && !wasTimeUp)
            {
                ForcedDrawPatch.KillEveryone(__instance, TestSettings.WinningTeam);
            }
        }
    }

    // Antecipa a morte súbita, no mesmo instante da simulação em todas as cópias.
    [HarmonyPatch(typeof(GameSessionHandler), nameof(GameSessionHandler.UpdateSim))]
    internal static class EarlySuddenDeathPatch
    {
        private static void Prefix(GameSessionHandler __instance)
        {
            if (TestSettings.SuddenDeathSeconds > 0)
            {
                __instance.TimeBeforeSuddenDeath = (Fix)(long)TestSettings.SuddenDeathSeconds;
            }
        }
    }

    [HarmonyPatch(typeof(Host), nameof(Host.CurrentInputAsPacket))]
    internal static class BotInputPatch
    {
        private static readonly BotBrain brain = new BotBrain(TestSettings.Index * 977 + 5 + TestSettings.Seed * 7717);

        private static void Postfix(int hostPlayerId, ref InputPacket __result)
        {
            // Nas partidas locais, quem joga são os dispositivos simulados.
            if (GameLobby.isOnlineGame)
            {
                brain.Decide(PlayerHandler.Get().GetPlayer(hostPlayerId), ref __result);
            }
        }
    }
}
