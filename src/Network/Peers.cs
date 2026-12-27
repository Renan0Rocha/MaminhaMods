using System.Collections.Generic;
using Steamworks;
using Steamworks.Data;

namespace BoplMorePlayers.Network
{
    internal static class Peers
    {
        // Mesmo critério de SteamSocket.OnMessage vanilla para aceitar uma mensagem.
        public static bool IsLobbyMember(NetIdentity identity)
        {
            return identity.SteamId.IsValid
                   && SteamManager.instance != null
                   && new Friend(identity.SteamId).IsIn(SteamManager.instance.currentLobby.Id);
        }

        // A conexão que este jogo abriu para o membro (SteamManager.AddMember); é por ela que se responde.
        public static SteamConnection FindConnection(SteamId steamId)
        {
            List<SteamConnection> connectedPlayers = SteamManager.instance.connectedPlayers;
            for (int i = 0; i < connectedPlayers.Count; i++)
            {
                if (connectedPlayers[i].id.Value == steamId.Value)
                {
                    return connectedPlayers[i];
                }
            }

            return null;
        }

        // Deixa de contar com este membro do lobby, como o jogo faz quando a Steam avisa que ele saiu.
        public static void Drop(SteamConnection connection)
        {
            connection.Close();
            connection.Connected = false;
            connection.Connecting = false;
            SteamManager.instance.connectedPlayers.Remove(connection);
        }

        public static string Describe(SteamId steamId)
        {
            if (SteamClient.IsValid && steamId.Value == SteamClient.SteamId.Value)
            {
                return SteamClient.Name;
            }

            return FindConnection(steamId)?.steamName ?? steamId.ToString();
        }
    }
}
