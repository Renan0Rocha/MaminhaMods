using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BoplMorePlayers.Central;
using BoplMorePlayers.Diagnostics;
using BoplMorePlayers.Guard;
using BoplMorePlayers.Maps;
using BoplMorePlayers.Match;
using BoplMorePlayers.Network;
using BoplMorePlayers.Patches;
using BoplMorePlayers.Room;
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
        public const string Version = "0.12.0";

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
        private static bool reportedLobbyError;

        private void Awake()
        {
            instance = this;
            Log = Logger;

            // Sem isto, o objeto do BepInEx é destruído quando a primeira cena abre, e este componente vai junto. É o que faz a
            // opção HideManagerGameObject do BepInEx, que vem desligada no pacote do Thunderstore.
            gameObject.hideFlags = HideFlags.HideAndDontSave;

            Application.quitting += OnApplicationQuitting;
            BindConfig();

            // Antes do resto e à parte dele: se uma atualização do jogo quebrar o mod, é por aqui que o conserto chega.
            StartUpdates();
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartMod();
        }

        // As regras do Thunderstore não aceitam mod que se atualiza sozinho: a DLL de lá não leva a pasta Updates.
        private void StartUpdates()
        {
#if !THUNDERSTORE
            bool checkForUpdates = Config.Bind("General", "CheckForUpdates", true,
                "Checks GitHub for a new version of the mod when the menu opens. Nothing is downloaded unless you click.").Value;
            try
            {
                Updates.ModUpdate.Start(this, Info.Location, checkForUpdates);
            }
            catch (Exception exception)
            {
                Log.LogError($"O mod não vai procurar atualizações: {exception}");
            }
#endif
        }

        // Quando uma sala recusa a pessoa por estar em outra versão, pode ter acabado de sair uma nova.
        internal static void LookForUpdates()
        {
#if !THUNDERSTORE
            Updates.ModUpdate.Look();
#endif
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

            if (ApplyPatchGroup("tempestade", typeof(StormStartPatch), typeof(StormStepPatch), typeof(StormRevivePatch)))
            {
                SceneManager.sceneLoaded += (_, __) => StormLook.Prepare();
            }

            ApplyPatchGroup("escudão", typeof(ShieldLabel), typeof(ShieldCast), typeof(ShieldRaise),
                typeof(ShieldTick), typeof(ShieldHit), typeof(ShieldCatalog));

            ApplyPatchGroup("placar",
                typeof(AbilityRowPatch),
                typeof(DrawWinnersSlotsPatch));

            if (ApplyPatchGroup("mapas",
                    typeof(LevelDrawPatch),
                    typeof(LavaDrawnPatch),
                    typeof(LavaCamePatch),
                    typeof(LevelScenePatch),
                    typeof(BuildLavaLevelPatch)))
            {
                LavaLook.Prepare();
            }

            ApplyPatchGroup("condições de mapa", typeof(ConditionStartPatch), typeof(GravityPatch));

            // Só cores: à parte, para uma falha aqui não tirar a fase do sorteio.
            ApplyPatchGroup("respingo da lava",
                typeof(LavaSplashPatch),
                typeof(LavaRingPatch));

            Log.LogInfo($"{Name} {Version} carregado. MaxPlayers = {MaxPlayers}, CentralFrom = {CentralFrom}, " +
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
                OwnerOrders.Update();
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

        // Em inglês, porque o arquivo de configuração é o mesmo para quem baixa pelo Thunderstore.
        private void BindConfig()
        {
            MaxPlayers = Config.Bind("General", "MaxPlayers", Protocol.MaxPlayers,
                new ConfigDescription("Online lobby size when you are the host (4 in the original game).",
                    new AcceptableValueRange<int>(2, Protocol.MaxPlayers))).Value;

            IgnoreMembersWithoutMod = Config.Bind("General", "IgnoreMembersWithoutMod", true,
                $"After {ModPresence.GracePeriodSeconds:F0} s, ignores anyone in the lobby who doesn't have {Name}, or has another " +
                "version of it. Otherwise that person never gets ready and the host can't start.").Value;

            CentralFrom = Config.Bind("Network", "CentralFrom", 5,
                new ConfigDescription("With this many players or more, one of the games (at first, the host's) gathers everyone's inputs " +
                                      "and sends them back together, so a hiccup in a guest's connection only freezes that guest's " +
                                      "screen. With fewer players, everyone waits for everyone, as in the original game. The host's " +
                                      "value applies to the whole lobby; 9 = never.",
                    new AcceptableValueRange<int>(2, Protocol.MaxPlayers + 1))).Value;

            FirstGuestPlayerId = Config.Bind("Debug", "FirstGuestPlayerId", 2,
                new ConfigDescription("Player number of the first guest when you are the host. Leave it at 2 to play. In a test with 2 " +
                                      "people, 5 turns the guest into player 5.",
                    new AcceptableValueRange<int>(2, Protocol.MaxPlayers))).Value;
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
        // componente, e é justamente isso que precisamos detectar.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A Unity sobrecarrega == para objetos destruídos, então "instance != null" é falso após Destroy.
            if (instance != null)
            {
                Log.LogInfo($"Cena '{scene.name}' carregada ({mode}); plugin ativo.");
            }
            else
            {
                Log.LogError($"Cena '{scene.name}' carregada, mas o GameObject do plugin foi destruído.");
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

            // Sem UnpatchSelf() aqui: os patches têm de continuar valendo mesmo sem este componente.
            Log.LogError("Plugin destruído com o jogo ainda rodando.");
        }
    }
}
