using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BoplMorePlayers.Central;
using BoplMorePlayers.Diagnostics;
using BoplMorePlayers.Match;
using BoplMorePlayers.Network;
using BoplMorePlayers.Patches;
using BoplMorePlayers.Room;
using BoplMorePlayers.Updates;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoplMorePlayers
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.renanrocha.boplmoreplayers";
        public const string Name = "BoplMorePlayers";
        public const string Version = "0.4.0";

        internal static ManualLogSource Log;

        // Público porque o IL do jogo passa a chamar este getter (LobbySizePatch).
        public static int MaxPlayers { get; private set; } = Protocol.MaxPlayers;

        internal static int FirstGuestPlayerId { get; private set; } = 2;

        internal static bool IgnoreMembersWithoutMod { get; private set; } = true;

        // Com este número de jogadores ou mais, os comandos passam por um jogador central (CentralRound).
        internal static int CentralFrom { get; private set; } = 5;

        private static Plugin instance;
        private static bool applicationQuitting;
        private static bool modNetworkActive;
        private static bool checkForUpdates;
        private static bool reportedLobbyError;

        private void Awake()
        {
            instance = this;
            Log = Logger;
            Application.quitting += OnApplicationQuitting;
            BindConfig();

            // Antes do resto e à parte dele: se uma atualização do jogo quebrar o mod, é por aqui que o conserto chega.
            if (checkForUpdates)
            {
                StartUpdates();
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            StartMod();
        }

        private void StartUpdates()
        {
            try
            {
                ModUpdate.Start(this, Info.Location);
            }
            catch (Exception exception)
            {
                Log.LogError($"O mod não vai procurar atualizações: {exception}");
            }
        }

        private static void StartMod()
        {
            Hello.Register();
            OnlineMatch.Register();
            CentralMode.Register();
            DesyncMonitor.Register();
            RoundReport.Register();

            ApplyPatchGroup("versao",
                typeof(PrintTextAwakePatch),
                typeof(LeaveIncompatibleLobbyPatch));

            modNetworkActive = ApplyPatchGroup("rede",
                typeof(SteamSocketReceivePatch),
                typeof(SendPingPatch),
                typeof(SendHelloOnConnectPatch));

            // O que vem abaixo depende da rede do mod: o StartRequest estendido e os checksums são pacotes do mod.
            if (modNetworkActive)
            {
                ApplyPatchGroup("diagnostico", typeof(SimulationTickPatch), typeof(RoundReportPatch));
                ApplyPatchGroup("partida",
                    typeof(LobbySizePatch),
                    typeof(HostGamePatch),
                    typeof(HostNextLevelPatch),
                    typeof(InitNetworkClientPatch),
                    typeof(ForceLoadNextLevelPatch),
                    typeof(ForceStartGamePatch),
                    typeof(HostInitPatch),
                    typeof(ProcessNetworkPacketsPatch),
                    typeof(HostUpdatePatch),
                    typeof(CentralUpdatePatch),
                    typeof(CentralSilencePatch),
                    typeof(EarlySuggestionPatch),
                    typeof(LobbyInitDuringMatchPatch));
            }

            ApplyPatchGroup("fim da partida", typeof(ForgetFinishedMatchPatch));

            // Salvar o replay de uma partida que não cabe no formato lançaria uma exceção no fim da rodada.
            if (!ApplyPatchGroup("replay", typeof(SaveReplayPatch)))
            {
                Host.recordReplay = false;
            }

            // Mais de 4 times só faz sentido com o StartRequest estendido, e a paleta só cresce se o nascimento aceitar.
            if (modNetworkActive && ApplyPatchGroup("times",
                    typeof(SpawnPlayersPatch),
                    typeof(TeamSelectorRangePatch),
                    typeof(InitialTeamPatch),
                    typeof(ArrivalTeamPatch),
                    typeof(ChosenTeamPatch),
                    typeof(RemoteTeamGuessPatch)))
            {
                TeamPalette.Enable();

                // As vagas novas começam nos times novos.
                ApplyPatchGroup("sala local",
                    typeof(AddLocalBoxesPatch),
                    typeof(ArrangeLocalBoxesPatch));
            }

            ApplyPatchGroup("sons",
                typeof(PlaySoundPatch),
                typeof(PlaySoundWithPitchPatch),
                typeof(PlayInterruptablePatch));

            ApplyPatchGroup("sala",
                typeof(AddRemoteBoxesPatch),
                typeof(ArrangeRemoteBoxesPatch),
                typeof(AvatarSquaresPatch));

            ApplyPatchGroup("placar",
                typeof(AbilityRowPatch),
                typeof(DrawWinnersSlotsPatch));

            Log.LogInfo($"{Name} {Version} carregado. MaxPlayers = {MaxPlayers}, CentralAPartirDe = {CentralFrom}, " +
                        $"FirstGuestPlayerId = {FirstGuestPlayerId}, IgnoreMembersWithoutMod = {IgnoreMembersWithoutMod}.");
        }

        private void Update()
        {
            // Sem a rede do mod, ninguém manda o olá e todos pareceriam não ter o mod.
            if (!modNetworkActive)
            {
                return;
            }

            try
            {
                Hello.Update();
                if (IgnoreMembersWithoutMod)
                {
                    LobbyMemberFilter.Update();
                }
            }
            catch (Exception exception)
            {
                if (!reportedLobbyError)
                {
                    reportedLobbyError = true;
                    Log.LogError($"Erro ao acompanhar o lobby (repetições omitidas): {exception}");
                }
            }
        }

        private void BindConfig()
        {
            MaxPlayers = Config.Bind("Geral", "MaxPlayers", Protocol.MaxPlayers,
                new ConfigDescription("Vagas no lobby online quando você é o host (o jogo original tem 4).",
                    new AcceptableValueRange<int>(2, Protocol.MaxPlayers))).Value;

            checkForUpdates = Config.Bind("Geral", "ProcurarAtualizacoes", true,
                "Ao abrir o menu, vê no GitHub se saiu uma versão nova do mod e avisa. Nada é baixado sem o seu clique.").Value;

            CentralFrom = Config.Bind("Rede", "CentralAPartirDe", 5,
                new ConfigDescription("Com este número de jogadores ou mais, um dos jogos (no começo, o do dono da sala) junta os " +
                                      "comandos de todos e devolve prontos, e um engasgo na internet de alguém só trava a tela dessa " +
                                      "pessoa. Com menos, vale o jeito original, em que todos esperam por todos. Vale a escolha do " +
                                      "dono da sala; 9 = nunca.",
                    new AcceptableValueRange<int>(2, Protocol.MaxPlayers + 1))).Value;

            FirstGuestPlayerId = Config.Bind("Debug", "FirstGuestPlayerId", 2,
                new ConfigDescription("Id do primeiro convidado quando você é o host. Deixe 2 para jogar. Num teste de 2 " +
                                      "pessoas, use 5 para o convidado virar o jogador 5 e testar o caminho dos jogadores 5 a 8.",
                    new AcceptableValueRange<int>(2, Protocol.MaxPlayers))).Value;

            IgnoreMembersWithoutMod = Config.Bind("Geral", "IgnoreMembersWithoutMod", true,
                $"Depois de {ModPresence.GracePeriodSeconds:F0} s, ignora quem está no lobby sem o {Name} (ou com outra versão). " +
                "Sem isso, um jogador assim nunca fica pronto e o START não libera.").Value;
        }

        // Patches que só funcionam juntos ficam no mesmo grupo, com um Harmony próprio. Se um deles falhar (por
        // exemplo, depois de uma atualização do jogo), o grupo inteiro é desfeito e essa parte do jogo segue
        // vanilla, em vez de ficar metade modificada.
        private static bool ApplyPatchGroup(string groupName, params Type[] patchClasses)
        {
            var harmony = new Harmony($"{Guid}.{groupName}");
            string current = null;
            try
            {
                foreach (Type patchClass in patchClasses)
                {
                    current = patchClass.Name;
                    harmony.PatchAll(patchClass);
                }

                Log.LogInfo($"Patches aplicados ({groupName}): {string.Join(", ", Array.ConvertAll(patchClasses, type => type.Name))}");
                return true;
            }
            catch (Exception exception)
            {
                harmony.UnpatchSelf();
                Log.LogError($"Falha ao aplicar {current}; os patches do grupo '{groupName}' foram desfeitos e essa parte " +
                             $"do jogo segue vanilla. {exception}");
                return false;
            }
        }

        // Sem esta linha no fim do LogOutput.log, o jogo não fechou normalmente.
        private static void OnApplicationQuitting()
        {
            applicationQuitting = true;
            DesyncMonitor.LogRoundSummary();
            Log.LogInfo("Jogo fechando normalmente.");

            // O BepInEx só grava o log no disco a cada 2 s; sem isto, as últimas linhas se perdem ao fechar.
            foreach (ILogListener listener in BepInEx.Logging.Logger.Listeners)
            {
                if (listener is DiskLogListener diskLog)
                {
                    diskLog.LogWriter?.Flush();
                }
            }
        }

        // Estático de propósito: o evento continua disparando mesmo que a Unity destrua este
        // componente, e é justamente isso que precisamos detectar (ANALISE.md, seção 2).
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A Unity sobrecarrega == para objetos destruídos, então "instance != null" é falso após Destroy.
            if (instance != null)
            {
                Log.LogInfo($"Cena '{scene.name}' carregada ({mode}); plugin ativo.");
            }
            else
            {
                Log.LogError($"Cena '{scene.name}' carregada, mas o GameObject do plugin foi destruído. " +
                             "Confira HideManagerGameObject = true no BepInEx.cfg.");
            }

            TeamPalette.ExtendLoaded();
            RuntimeProbe.OnSceneLoaded(scene);
        }

        private void OnDestroy()
        {
            if (applicationQuitting)
            {
                Log.LogInfo("Plugin encerrado junto com o jogo.");
                return;
            }

            // Sem UnpatchSelf() aqui: foi isso que desfez todos os patches do MoreBopl.
            Log.LogError("Plugin destruído com o jogo ainda rodando. Confira HideManagerGameObject = true no BepInEx.cfg.");
        }
    }
}
