using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BoplMorePlayers.Diagnostics;
using Steamworks;
using Steamworks.Data;

namespace BoplMorePlayers.Network
{
    internal delegate void ModMessageHandler(SteamId sender, PacketReader payload);

    // Envio e recebimento dos pacotes do mod (formato em ModPacket).
    internal static class ModNetwork
    {
        private static readonly Dictionary<ModMessageType, ModMessageHandler> handlers =
            new Dictionary<ModMessageType, ModMessageHandler>();

        private static byte[] receiveBuffer = new byte[1024];

        public static void RegisterHandler(ModMessageType type, ModMessageHandler handler)
        {
            handlers[type] = handler;
        }

        public static void Send(SteamConnection connection, PacketWriter packet, SendType sendType = SendType.Reliable)
        {
            int length = ModPacket.Seal(packet);
            Result result = connection.Connection.SendMessage(packet.Buffer, 0, length, sendType);
            if (result != Result.OK)
            {
                // Os checksums saem a cada segundo: uma conexão com problema geraria uma linha por segundo.
                LogOnce.Warning($"send:{connection.id.Value}:{ModPacket.TypeOf(packet)}:{result}",
                    $"Falha ao enviar {ModPacket.TypeOf(packet)} para {connection.steamName}: {result} (repetições omitidas).");
            }
        }

        public static void Broadcast(PacketWriter packet, SendType sendType = SendType.Reliable)
        {
            List<SteamConnection> connectedPlayers = SteamManager.instance.connectedPlayers;
            for (int i = 0; i < connectedPlayers.Count; i++)
            {
                if (connectedPlayers[i].Connected)
                {
                    Send(connectedPlayers[i], packet, sendType);
                }
            }
        }

        // Chamado antes do despacho vanilla por tamanho. Devolve true se o pacote é do mod: nesse caso ele foi
        // tratado ou descartado aqui, e o jogo não deve vê-lo.
        public static bool TryReceive(NetIdentity identity, IntPtr data, int size)
        {
            if (!ModPacket.HasMagic(data, size))
            {
                return false;
            }

            if (!Peers.IsLobbyMember(identity))
            {
                LogOnce.Debug($"outsider:{identity.SteamId}",
                    $"Pacotes do mod de {identity.SteamId} ignorados: não está no lobby atual (repetições omitidas).");
                return true;
            }

            if (receiveBuffer.Length < size)
            {
                receiveBuffer = new byte[size];
            }

            Marshal.Copy(data, receiveBuffer, 0, size);

            if (!ModPacket.TryReadHeader(receiveBuffer, size, out byte protocol, out ModMessageType type, out int payloadLength))
            {
                LogOnce.Warning($"header:{identity.SteamId}",
                    $"Pacote do mod malformado de {Peers.Describe(identity.SteamId)} ({size} bytes).");
                return true;
            }

            if (protocol != Protocol.Version)
            {
                LogOnce.Warning($"protocol:{identity.SteamId}",
                    $"{Peers.Describe(identity.SteamId)} usa o protocolo {protocol} do mod; este jogo usa o {Protocol.Version}.");
                return true;
            }

            if (!handlers.TryGetValue(type, out ModMessageHandler handler))
            {
                LogOnce.Warning($"type:{(byte)type}", $"Tipo de pacote do mod desconhecido: {(byte)type}.");
                return true;
            }

            try
            {
                handler(identity.SteamId, new PacketReader(receiveBuffer, ModPacket.HeaderSize, payloadLength));
            }
            catch (Exception exception)
            {
                LogOnce.Error($"handler:{type}:{identity.SteamId}",
                    $"Erro ao tratar {type} de {Peers.Describe(identity.SteamId)} (repetições omitidas): {exception}");
            }

            return true;
        }
    }
}
