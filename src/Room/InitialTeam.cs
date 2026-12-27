using System.Collections.Generic;
using BoplMorePlayers.Match;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace BoplMorePlayers.Room
{
    // Quem entra na sala começa em um time que ninguém está usando. A partir daí a escolha é livre, como no original: quem
    // escolhe o mesmo time joga junto.
    internal static class InitialTeam
    {
        // Ao entrar, o time dos outros ainda está chegando pela rede, e dois podem entrar juntos. Só neste começo um time igual é
        // coincidência, e quem acabou de entrar sai dele; depois, foi alguém que escolheu.
        private const float ArrivalSeconds = 5f;

        // Tempo para a mudança de um chegar aos outros (cada um anuncia o time 5 a 10 vezes por segundo).
        private const float SettleSeconds = 0.6f;

        private static ulong lobbyId;
        private static float arrivedAt;
        private static float movedAt;
        private static bool chosen;

        // Ao abrir a tela da sala. O original só procura entre 3 times e, sem achar, deixa o convidado no time do dono.
        public static void OnRoomOpened(CharacterSelectHandler_online handler)
        {
            Arrive();

            // Na volta de uma partida online, cada um continua no time em que estava. O jogo guarda também os jogadores de uma
            // partida no mesmo PC que foi abandonada, mas o time dela não vale aqui: todos entrariam na cor do primeiro jogador.
            chosen = PlayerHandler.Get().PlayerList().Exists(player => player.steamId.Value == SteamClient.SteamId.Value);
            TeamSelector selector = Selector(handler);
            if (!chosen && IsGuest && TeamPalette.IsExtended && IsTakenByOther(selector.selectedIndex))
            {
                Select(selector, Teams.NthFree(1, TeamPalette.TeamCount, IsTakenByOther));
            }
        }

        // O jogador mexeu na seta do time.
        public static void OnChosen()
        {
            chosen = true;
        }

        // A cada frame na sala.
        public static void Update(CharacterSelectHandler_online handler)
        {
            // Aceitar um convite sem sair desta tela também é entrar em uma sala.
            if (lobbyId != SteamManager.instance.currentLobby.Id.Value)
            {
                Arrive();
            }

            CharSelectMenu menu = handler.characterSelectBox.menuState;
            float now = Time.realtimeSinceStartup;
            if (chosen || !IsGuest || !TeamPalette.IsExtended || menu == CharSelectMenu.ready || menu == CharSelectMenu.trueReady
                || now - arrivedAt > ArrivalSeconds || now - movedAt < SettleSeconds)
            {
                return;
            }

            TeamSelector selector = Selector(handler);
            if (IsTakenByOther(selector.selectedIndex))
            {
                // Se dois entraram juntos no mesmo time, cada um vai para um time livre diferente.
                Select(selector, Teams.NthFree(1 + CountTeammatesBefore(SteamClient.SteamId, selector.selectedIndex), TeamPalette.TeamCount, IsTakenByOther));
                movedAt = now;
            }
        }

        // Palpite mostrado até o convidado anunciar o time dele. O original só conhece 3 e repete a partir do 5º jogador.
        public static void GuessFor(SteamConnection newcomer)
        {
            if (!TeamPalette.IsExtended || SteamManager.instance.currentLobby.IsOwnedBy(newcomer.id))
            {
                return;
            }

            TeamSelector selector = CharacterSelectHandler_online.selfRef == null ? null : Selector(CharacterSelectHandler_online.selfRef);
            bool IsTaken(int team) => (selector != null && selector.selectedIndex == team) || IsTakenBy(team, newcomer);
            if (IsTaken(newcomer.lobby_team))
            {
                int free = Teams.NthFree(1, TeamPalette.TeamCount, IsTaken);
                newcomer.lobby_team = free < 0 ? newcomer.lobby_team : (byte)free;
            }
        }

        // O dono da sala fica com o time dele: quem ainda não anunciou o seu aparece como time 0, o mesmo em que o dono começa.
        private static bool IsGuest => !SteamManager.instance.currentLobby.IsOwnedBy(SteamClient.SteamId);

        private static void Arrive()
        {
            lobbyId = SteamManager.instance.currentLobby.Id.Value;
            arrivedAt = Time.realtimeSinceStartup;
            movedAt = 0f;
            chosen = false;
        }

        private static int CountTeammatesBefore(SteamId me, int team)
        {
            int count = 0;
            foreach (SteamConnection other in SteamManager.instance.connectedPlayers)
            {
                count += other.Connected && other.lobby_team == team && other.id.Value < me.Value ? 1 : 0;
            }

            return count;
        }

        private static bool IsTakenByOther(int team) => IsTakenBy(team, null);

        private static bool IsTakenBy(int team, SteamConnection except)
        {
            List<SteamConnection> others = SteamManager.instance.connectedPlayers;
            for (int i = 0; i < others.Count; i++)
            {
                if (others[i] != except && others[i].Connected && others[i].lobby_team == team)
                {
                    return true;
                }
            }

            return false;
        }

        // Mesmo caminho de CharacterSelectHandler_online.SetTeamColor.
        private static TeamSelector Selector(CharacterSelectHandler_online handler) => handler.characterSelectBox.selectables[1].GetComponent<TeamSelector>();

        private static void Select(TeamSelector selector, int team)
        {
            if (team >= 0)
            {
                selector.Select(team);
            }
        }
    }
}
