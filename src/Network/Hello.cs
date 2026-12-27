using BoplMorePlayers.Diagnostics;
using Steamworks;
using UnityEngine;

namespace BoplMorePlayers.Network
{
    // Avisa cada membro do lobby de que este jogo tem o mod e fala o mesmo protocolo. Sai assim que a conexão fica pronta
    // e se repete sempre: o outro jogo descarta mensagens até a Steam avisá-lo de que este jogador entrou no lobby, e quem
    // não recebe nenhum olá para de contar com este jogador (LobbyMemberFilter).
    internal static class Hello
    {
        private const float RepeatSeconds = 3f;

        private static float nextRepeat;

        public static void Register()
        {
            ModNetwork.RegisterHandler(ModMessageType.Hello, OnReceived);
        }

        public static void SendTo(SteamConnection connection)
        {
            ModNetwork.Send(connection, CreatePacket());
        }

        // Chamado a cada frame por Plugin.Update.
        public static void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < nextRepeat || SteamManager.instance == null)
            {
                return;
            }

            nextRepeat = now + RepeatSeconds;
            ModNetwork.Broadcast(CreatePacket());
        }

        private static PacketWriter CreatePacket()
        {
            PacketWriter packet = ModPacket.Create(ModMessageType.Hello);
            packet.WriteString(Plugin.Version);
            return packet;
        }

        private static void OnReceived(SteamId sender, PacketReader payload)
        {
            string pluginVersion = payload.ReadString();
            LobbyMemberFilter.RecordHello(sender);
            LogOnce.Info($"hello:{sender}",
                $"Olá do mod recebido de {Peers.Describe(sender)}: {Plugin.Name} {pluginVersion}, protocolo {Protocol.Version}.");
        }
    }
}
