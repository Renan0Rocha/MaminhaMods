using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace BoplMorePlayers.Network
{
    // Tira de SteamManager.connectedPlayers quem está no lobby sem o mod. Um jogador vanilla que tenta entrar vê o erro
    // de versão, mas continua membro do lobby Steam até fechar o jogo (ANALISE.md, seção 9); enquanto estiver na lista,
    // ele nunca fica pronto e o START não libera.
    internal static class LobbyMemberFilter
    {
        private static readonly Dictionary<ulong, float> lastHelloAt = new Dictionary<ulong, float>();
        private static readonly Dictionary<SteamConnection, float> connectedSince = new Dictionary<SteamConnection, float>();

        public static void RecordHello(SteamId sender)
        {
            lastHelloAt[sender.Value] = Time.realtimeSinceStartup;
        }

        // Chamado a cada frame por Plugin.Update.
        public static void Update()
        {
            SteamManager steamManager = SteamManager.instance;
            if (steamManager == null)
            {
                return;
            }

            // Durante a partida a lista de jogadores já foi fixada pelo StartRequest; só mexe nela fora da partida.
            Host host = SteamManager.networkClientHandle;
            bool inMatch = host != null && host.hasBeenInitialized;

            List<SteamConnection> connectedPlayers = steamManager.connectedPlayers;
            float now = Time.realtimeSinceStartup;
            for (int i = connectedPlayers.Count - 1; i >= 0; i--)
            {
                SteamConnection connection = connectedPlayers[i];
                if (!connection.Connected)
                {
                    continue;
                }

                if (!connectedSince.TryGetValue(connection, out float since))
                {
                    connectedSince[connection] = now;
                    continue;
                }

                float? helloAt = lastHelloAt.TryGetValue(connection.id.Value, out float value) ? value : (float?)null;
                if (inMatch || !ModPresence.IsMissingMod(since, helloAt, now))
                {
                    continue;
                }

                Plugin.Log.LogWarning($"{connection.steamName} está no lobby há {ModPresence.GracePeriodSeconds:F0} s sem mandar " +
                                      $"o olá do mod: não tem o {Plugin.Name} ou usa outra versão. Ignorado neste lobby.");
                Peers.Drop(connection);
                connectedSince.Remove(connection);
            }

            if (connectedSince.Count > connectedPlayers.Count)
            {
                ForgetClosedConnections(connectedPlayers);
            }
        }

        private static void ForgetClosedConnections(List<SteamConnection> connectedPlayers)
        {
            var closed = new List<SteamConnection>();
            foreach (SteamConnection connection in connectedSince.Keys)
            {
                if (!connectedPlayers.Contains(connection))
                {
                    closed.Add(connection);
                }
            }

            foreach (SteamConnection connection in closed)
            {
                connectedSince.Remove(connection);
            }
        }
    }
}
