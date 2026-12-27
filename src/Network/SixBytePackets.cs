using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace BoplMorePlayers.Network
{
    // Pacotes de 6 bytes, que o vanilla interpretaria errado para os jogadores 5 e 6: com o mod, o byte 0 vale
    // Protocol.LobbyPingByte (ping de lobby), Protocol.LobbyPongByte (resposta) ou um playerId (ack de partida).
    internal static class SixBytePackets
    {
        private static readonly byte[] message = new byte[NetworkTools.ackByteSize];
        private static byte[] pong = new byte[NetworkTools.ackByteSize];
        private static byte[] uintConversionArray = new byte[4];
        private static readonly HashSet<ulong> peersPingAnswered = new HashSet<ulong>();
        private static readonly HashSet<ulong> peersPongReceived = new HashSet<ulong>();

        // Devolve true se o pacote foi tratado aqui e o jogo não deve vê-lo.
        public static bool TryReceive(NetIdentity identity, IntPtr data, int size)
        {
            if (size != NetworkTools.ackByteSize)
            {
                return false;
            }

            // Se a validação falhar, o método vanilla registra e descarta.
            if (!Peers.IsLobbyMember(identity))
            {
                return false;
            }

            Marshal.Copy(data, message, 0, size);
            switch (message[0])
            {
                case Protocol.LobbyPingByte:
                    AnswerLobbyPing(identity.SteamId);
                    break;
                case Protocol.LobbyPongByte:
                    ReceiveLobbyPong(identity.SteamId);
                    break;
                default:
                    ForwardGameAck(size);
                    break;
            }

            return true;
        }

        private static void AnswerLobbyPing(SteamId sender)
        {
            SteamConnection connection = Peers.FindConnection(sender);
            if (connection == null)
            {
                return;
            }

            Ack ping = NetworkTools.ReadAck(message, ref uintConversionArray);
            NetworkTools.EncodeAckForNetwork(ref pong, new Ack
            {
                playerId = Protocol.LobbyPongByte,
                seqNumber = ping.seqNumber
            });
            connection.Connection.SendMessage(pong, SendType.NoNagle);
            LogFirstModPing(peersPingAnswered, connection, "respondido para");
        }

        private static void ReceiveLobbyPong(SteamId sender)
        {
            SteamConnection connection = Peers.FindConnection(sender);
            if (connection == null)
            {
                return;
            }

            connection.ReceiveAck(NetworkTools.ReadAck(message, ref uintConversionArray), Time.timeSinceLevelLoad);
            LogFirstModPing(peersPongReceived, connection, "recebido de");
        }

        private static void ForwardGameAck(int size)
        {
            Host host = SteamManager.networkClientHandle;
            if (host == null || !host.hasBeenInitialized || host.clients == null)
            {
                return;
            }

            // Host.ReadPacket atribui ids desconhecidos a clients[0]; descartar evita contaminar outro jogador.
            byte playerId = message[0];
            for (int i = 0; i < host.clients.Count; i++)
            {
                if (host.clients[i].PlayerId == playerId)
                {
                    host.ReadPacket(message, size);
                    return;
                }
            }
        }

        // Um conjunto por sentido: no teste T2, um conjunto só fazia cada lado registrar apenas o primeiro sentido.
        private static void LogFirstModPing(HashSet<ulong> alreadyLogged, SteamConnection connection, string direction)
        {
            if (alreadyLogged.Add(connection.id.Value))
            {
                Plugin.Log.LogInfo($"Primeiro ping de lobby do protocolo do mod {direction} {connection.steamName}.");
            }
        }
    }
}
