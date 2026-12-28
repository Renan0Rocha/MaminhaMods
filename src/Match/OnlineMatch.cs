using System;
using System.Collections.Generic;
using BoplMorePlayers.Central;
using BoplMorePlayers.Network;
using BoplMorePlayers.Room;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoplMorePlayers.Match
{
    // Versões para até 8 jogadores dos métodos vanilla que montam, enviam e aplicam o StartRequestPacket.
    // Cada método espelha o original citado; a diferença é usar MatchSetup e mapear jogadores por PlayerId.
    internal static class OnlineMatch
    {
        // Quem deve ser o central (CentralRound.NextHub). Vale até para a próxima partida, se a pessoa ainda estiver na sala.
        private static ulong preferredHub;

        public static MatchSetup Setup { get; private set; }

        public static void Register()
        {
            ModNetwork.RegisterHandler(ModMessageType.StartRequest, OnStartRequestReceived);
        }

        // SteamManager.HostGame(PlayerInit)
        public static void HostGame(SteamManager steamManager, PlayerInit hostPlayer)
        {
            steamManager.currentLobby.SetData("LFM", "0");
            steamManager.currentLobby.SetFriendsOnly();
            steamManager.currentLobby.SetJoinable(b: false);

            List<SteamConnection> connectedPlayers = steamManager.connectedPlayers;
            int playerCount = Math.Min(connectedPlayers.Count + 1, Plugin.MaxPlayers);
            if (connectedPlayers.Count + 1 > playerCount)
            {
                Plugin.Log.LogWarning($"{connectedPlayers.Count + 1} jogadores no lobby; só os {playerCount} primeiros entram na partida.");
            }

            var setup = new MatchSetup();
            setup.SeqNum = steamManager.nextStartGameSeq++;
            setup.NrOfPlayers = (byte)playerCount;
            setup.NrOfAbilities = (byte)Settings.Get().NumberOfAbilities;
            setup.Seed = (uint)Environment.TickCount;

            // Toda partida abre na primeira fase. GameSession ainda guarda a que sairia a seguir na partida anterior.
            setup.CurrentLevel = 0;

            setup.Players.Add(new PlayerSetup
            {
                PlayerId = 1,
                SteamId = SteamClient.SteamId.Value,
                Team = (byte)hostPlayer.team,
                Color = (byte)hostPlayer.color,
                Ability1 = (byte)hostPlayer.ability0,
                Ability2 = (byte)hostPlayer.ability1,
                Ability3 = (byte)hostPlayer.ability2
            });

            List<byte> guestIds = GuestPlayerIds();
            byte isDemoMask = (byte)(steamManager.dlc.HasDLC() ? 1 : 0);
            for (int i = 0; i < playerCount - 1; i++)
            {
                SteamConnection guest = connectedPlayers[i];
                setup.Players.Add(new PlayerSetup
                {
                    PlayerId = guestIds[i],
                    SteamId = guest.id.Value,
                    Team = guest.lobby_team,
                    Color = (byte)guest.lobby_color,
                    Ability1 = guest.lobby_ability1,
                    Ability2 = guest.lobby_ability2,
                    Ability3 = guest.lobby_ability3
                });

                if (guest.ownsFullGame)
                {
                    isDemoMask |= (byte)(1 << (i + 1));
                }
            }

            setup.IsDemoMask = isDemoMask;
            setup.Players.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));
            setup.HubPlayerId = ChooseHub(setup);

            Apply(setup);
            Broadcast(setup);
            Plugin.Log.LogInfo($"Partida iniciada como host: {Describe(setup)}");
        }

        // SteamManager.HostNextLevel(Player, NamedSpriteList)
        public static void HostNextLevel(SteamManager steamManager, Player hostPlayer, NamedSpriteList abilityIcons)
        {
            MatchSetup setup = Setup;

            // Quem saiu durante a rodada não joga a próxima. A lista do dono da sala vale para todos: no original, cada jogo olhava
            // a própria, e quem ainda não soubesse da saída teria um personagem a mais no mapa.
            ulong ownerId = SteamClient.SteamId.Value;
            setup.Players.RemoveAll(slot => slot.SteamId != ownerId && Peers.FindConnection(slot.SteamId) == null);

            // O atraso com que a rodada começa é o da anterior, que só serve se ela também foi sem central.
            setup.FrameBufferSize = (byte)(setup.HubPlayerId == 0 ? Host.CurrentDelayBufferSize : steamManager.startFrameBuffer);
            setup.HubPlayerId = ChooseHub(setup);
            setup.Seed = (uint)Environment.TickCount;
            setup.NrOfPlayers = (byte)(steamManager.connectedPlayers.Count + 1);

            // Quem sorteia a próxima fase é o dono da sala, assim que a rodada acaba. Quem virou dono depois disso ainda não sorteou, e a
            // fase que acabou de sair se repetiria.
            if (GameSessionHandler.GameIsPaused && GameSession.CurrentLevel() == setup.CurrentLevel)
            {
                GameSession.RandomBagLevel();
            }

            setup.CurrentLevel = GameSession.CurrentLevel();

            int numberOfAbilities = Settings.Get().NumberOfAbilities;
            foreach (Player player in PlayerHandler.Get().PlayerList())
            {
                PlayerSetup slot = setup.FindByPlayerId(player.Id);
                if (slot == null)
                {
                    continue;
                }

                if (player.Id == hostPlayer.Id)
                {
                    slot.Ability1 = (byte)abilityIcons.IndexOf(hostPlayer.Abilities[0].name);
                    if (numberOfAbilities > 1)
                    {
                        slot.Ability2 = (byte)abilityIcons.IndexOf(hostPlayer.Abilities[1].name);
                    }

                    if (numberOfAbilities > 2)
                    {
                        slot.Ability3 = (byte)abilityIcons.IndexOf(hostPlayer.Abilities[2].name);
                    }

                    continue;
                }

                SteamConnection guest = Peers.FindConnection(player.steamId);
                if (guest != null)
                {
                    slot.Ability1 = guest.lobby_ability1;
                    slot.Ability2 = guest.lobby_ability2;
                    slot.Ability3 = guest.lobby_ability3;
                }
            }

            Apply(setup);
            Broadcast(setup);
        }

        // SteamManager.InitNetworkClient()
        public static void InitNetworkClient(SteamManager steamManager)
        {
            MatchSetup setup = Setup;
            int localPlayerId = setup.FindBySteamId(SteamClient.SteamId.Value)?.PlayerId ?? 0;

            var clients = new List<Client>();
            foreach (SteamConnection connection in steamManager.connectedPlayers)
            {
                PlayerSetup slot = setup.FindBySteamId(connection.id.Value);
                if (slot != null)
                {
                    clients.Add(new Client(slot.PlayerId, connection));
                }
            }

            steamManager.networkClient.Init(clients, localPlayerId, setup.CurrentLevel, steamManager.startFrameBuffer, steamManager.checkForDesyncs);
            SteamManager.networkClientHandle = steamManager.networkClient;
        }

        // CharacterSelectHandler_online.ForceStartGame(PlayerColors)
        public static void ForceStartGame(PlayerColors playerColors)
        {
            MatchSetup setup = Setup;
            if (playerColors == null)
            {
                playerColors = CharacterSelectHandler_online.selfRef.playerColors;
            }

            Updater.ReInit();
            var players = new List<Player>();
            Updater.InitSeed(setup.Seed);
            foreach (PlayerSetup slot in setup.Players)
            {
                // Mesmo critério do vanilla: slot sem habilidade não vira jogador.
                if (slot.Ability1 == 0)
                {
                    continue;
                }

                Player player = CharacterSelectHandler_online.InitPlayer(slot.PlayerId, slot.Color, slot.Team,
                    slot.Ability1, slot.Ability2, slot.Ability3, setup.NrOfAbilities, playerColors);
                player.steamId = slot.SteamId;
                players.Add(player);
            }

            Player localPlayer = players.Find(player => player.steamId.Value == SteamClient.SteamId.Value);
            if (localPlayer == null)
            {
                Plugin.Log.LogError($"Este jogador não está no StartRequest recebido; a partida não foi iniciada. {Describe(setup)}");
                return;
            }

            localPlayer.IsLocalPlayer = true;
            localPlayer.inputDevice = CharacterSelectHandler_online.localPlayerInit.inputDevice;
            localPlayer.UsesKeyboardAndMouse = CharacterSelectHandler_online.localPlayerInit.usesKeyboardMouse;
            localPlayer.CustomKeyBinding = CharacterSelectHandler_online.localPlayerInit.keybindOverride;
            CharacterSelectHandler_online.startButtonAvailable = false;
            ApplyTeamsToConnections(setup);
            PlayerHandler.Get().SetPlayerList(players);
            SteamManager.instance.StartHostedGame();
            AudioManager.Get()?.Play("startGame");
            GameSession.Init();
            SceneManager.LoadScene("Level1");
            if (!WinnerTriangleCanvas.HasBeenSpawned)
            {
                SceneManager.LoadScene("winnerTriangle", LoadSceneMode.Additive);
            }

            Plugin.Log.LogInfo($"Partida online com {players.Count} jogadores; jogador local = {localPlayer.Id}.");
        }

        // A tela entre rodadas pinta os outros jogadores com lobby_team, que ainda pode ser um palpite (InitialTeam).
        private static void ApplyTeamsToConnections(MatchSetup setup)
        {
            foreach (PlayerSetup slot in setup.Players)
            {
                SteamConnection connection = Peers.FindConnection(slot.SteamId);
                if (connection != null)
                {
                    connection.lobby_team = slot.Team;
                }
            }
        }

        // SteamManager.ForceLoadNextLevel()
        public static void ForceLoadNextLevel()
        {
            SteamManager.networkClientHandle.DeInit();
            MatchSetup setup = Setup;
            if (setup.NrOfPlayers <= 1)
            {
                GameSessionHandler.LeaveGame(abandonLobbyEntirely: true);
                return;
            }

            List<Player> players = PlayerHandler.Get().PlayerList();
            players.RemoveAll(player => setup.FindByPlayerId(player.Id) == null);
            SteamManager.networkClientHandle.clients.RemoveAll(client => setup.FindByPlayerId(client.PlayerId) == null);
            foreach (Player player in players)
            {
                PlayerSetup slot = setup.FindByPlayerId(player.Id);
                SteamManager.ChangePlayerAbilites(player, slot.Ability1, slot.Ability2, slot.Ability3,
                    setup.NrOfAbilities, SteamManager.instance.abilityIcons);
            }

            GameSession.SetCurrentLevel(setup.CurrentLevel);
            if (!GameSessionHandler.GameIsPaused)
            {
                CharacterStatsList.ForceNextLevelImmediately();
            }
            else
            {
                CharacterStatsList.ForceNextLevelLoad();
            }
        }

        // SteamSocket.OnMessage, case 105
        private static void OnStartRequestReceived(SteamId sender, PacketReader payload)
        {
            // Lido já: se a ordem tiver de esperar, a próxima mensagem ocupa a memória desta.
            MatchSetup setup = MatchSetup.Read(payload);
            string what = GameSession.inMenus ? "começar a partida" : "começar a próxima rodada";
            OwnerOrders.Receive(sender, what, () => Follow(sender, setup));
        }

        private static void Follow(SteamId sender, MatchSetup setup)
        {
            string moment = GameSession.inMenus ? "começo da partida" : $"próximo nível {setup.CurrentLevel}";
            Plugin.Log.LogInfo($"StartRequest recebido de {Peers.Describe(sender)} ({moment}): {Describe(setup)}");

            if (GameSession.inMenus)
            {
                Apply(setup);
                CharacterSelectHandler_online.ForceStartGame();
            }
            else if (CentralMode.IsRoundUnfinished)
            {
                Plugin.Log.LogInfo("Esta tela ainda não chegou ao fim da rodada; a próxima começa depois dele.");
                CentralMode.FinishRoundThen(() => LoadNextLevel(setup));
            }
            else
            {
                LoadNextLevel(setup);
            }
        }

        private static void LoadNextLevel(MatchSetup setup)
        {
            Apply(setup);
            SteamManager.ForceLoadNextLevel();
        }

        // Todos guardam a indicação: o dono da sala, que é quem monta a próxima rodada, pode já ser outro.
        public static void PreferHub(int playerId)
        {
            PlayerSetup player = Setup?.FindByPlayerId(playerId);
            if (player == null || player.SteamId == preferredHub)
            {
                return;
            }

            if (playerId != Setup.HubPlayerId)
            {
                Plugin.Log.LogInfo($"O central da próxima rodada será {Peers.Describe(player.SteamId)}.");
            }

            preferredHub = player.SteamId;
        }

        // Até alguém se mostrar melhor, o central é o dono da sala.
        private static byte ChooseHub(MatchSetup setup)
        {
            PlayerSetup hub = setup.FindBySteamId(preferredHub) ?? setup.FindBySteamId(SteamClient.SteamId.Value);
            return setup.Players.Count < Plugin.CentralFrom ? (byte)0 : hub.PlayerId;
        }

        private static void Apply(MatchSetup setup)
        {
            Setup = setup;
            SteamManager.startParameters = ToVanilla(setup);
        }

        // O código vanilla que não foi substituído lê só os campos comuns de SteamManager.startParameters
        // (GameSessionHandler.LoadNextLevelScene, Host.Start, Host.ReInit); p1..p4 ficam preenchidos por coerência.
        private static StartRequestPacket ToVanilla(MatchSetup setup)
        {
            var packet = new StartRequestPacket
            {
                seqNum = setup.SeqNum,
                seed = setup.Seed,
                nrOfPlayers = setup.NrOfPlayers,
                nrOfAbilites = setup.NrOfAbilities,
                currentLevel = setup.CurrentLevel,
                frameBufferSize = setup.FrameBufferSize,
                isDemoMask = setup.IsDemoMask
            };

            foreach (PlayerSetup slot in setup.Players)
            {
                switch (slot.PlayerId)
                {
                    case 1:
                        packet.p1_id = slot.SteamId;
                        packet.p1_color = slot.Color;
                        packet.p1_team = slot.Team;
                        packet.p1_ability1 = slot.Ability1;
                        packet.p1_ability2 = slot.Ability2;
                        packet.p1_ability3 = slot.Ability3;
                        break;
                    case 2:
                        packet.p2_id = slot.SteamId;
                        packet.p2_color = slot.Color;
                        packet.p2_team = slot.Team;
                        packet.p2_ability1 = slot.Ability1;
                        packet.p2_ability2 = slot.Ability2;
                        packet.p2_ability3 = slot.Ability3;
                        break;
                    case 3:
                        packet.p3_id = slot.SteamId;
                        packet.p3_color = slot.Color;
                        packet.p3_team = slot.Team;
                        packet.p3_ability1 = slot.Ability1;
                        packet.p3_ability2 = slot.Ability2;
                        packet.p3_ability3 = slot.Ability3;
                        break;
                    case 4:
                        packet.p4_id = slot.SteamId;
                        packet.p4_color = slot.Color;
                        packet.p4_team = slot.Team;
                        packet.p4_ability1 = slot.Ability1;
                        packet.p4_ability2 = slot.Ability2;
                        packet.p4_ability3 = slot.Ability3;
                        break;
                }
            }

            return packet;
        }

        private static void Broadcast(MatchSetup setup)
        {
            PacketWriter packet = ModPacket.Create(ModMessageType.StartRequest);
            setup.Write(packet);
            ModNetwork.Broadcast(packet);
        }

        // Ids dos convidados na ordem de connectedPlayers. Normalmente 2, 3, 4...; com FirstGuestPlayerId = 5 num
        // teste de 2 pessoas, o convidado vira o jogador 5 e exercita o caminho dos jogadores 5..8.
        private static List<byte> GuestPlayerIds()
        {
            var ids = new List<byte>();
            for (int id = Plugin.FirstGuestPlayerId; id <= Protocol.MaxPlayers; id++)
            {
                ids.Add((byte)id);
            }

            for (int id = 2; id < Plugin.FirstGuestPlayerId; id++)
            {
                ids.Add((byte)id);
            }

            return ids;
        }

        private static string Describe(MatchSetup setup)
        {
            var players = new List<string>();
            foreach (PlayerSetup slot in setup.Players)
            {
                players.Add($"id {slot.PlayerId} = {Peers.Describe(slot.SteamId)} (time {slot.Team}, cor {slot.Color})");
            }

            string hub = setup.HubPlayerId == 0 ? "sem central" : $"central: id {setup.HubPlayerId}";
            return $"seed {setup.Seed}, {setup.Players.Count} jogadores, {hub}: {string.Join("; ", players)}";
        }
    }
}
