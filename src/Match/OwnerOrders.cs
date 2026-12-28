using System;
using System.Runtime.InteropServices;
using BoplMorePlayers.Central;
using BoplMorePlayers.Network;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace BoplMorePlayers.Match
{
    // Liga EarlyOrder ao jogo: por aqui passam as ordens que só o dono da sala pode dar.
    internal static class OwnerOrders
    {
        // O mesmo tanto que uma rodada espera por quem ainda está carregando o mapa.
        private static readonly EarlyOrder early = new EarlyOrder(CentralRound.StartPatience);

        private static ulong Owner => SteamManager.instance.currentLobby.Owner.Id.Value;

        private static ulong Room => SteamManager.instance.currentLobby.Id.Value;

        private static double Now => Time.realtimeSinceStartupAsDouble;

        // what diz para o log o que a ordem manda fazer.
        public static void Receive(SteamId sender, string what, Action follow)
        {
            bool wasWaiting = early.IsWaiting;
            early.Receive(sender.Value, Owner, Room, GameSession.inMenus, Now, follow);
            if (early.IsWaiting && !wasWaiting)
            {
                Plugin.Log.LogInfo($"{Peers.Describe(sender)} mandou {what}, mas ainda não é o dono da sala para este jogo. A ordem espera.");
            }
        }

        // SteamSocket.OnMessage, case 1. Só a volta para a sala é ordem do dono; o resto das mensagens de 1 byte segue para o original.
        public static bool TryReceive(NetIdentity identity, IntPtr data, int size)
        {
            if (size != 1 || Marshal.ReadByte(data) != (byte)UIPacketType.backToAbilitySelect || !Peers.IsLobbyMember(identity))
            {
                return false;
            }

            Receive(identity.SteamId, "voltar para a sala", SteamManager.ForceBacktoAbilitySelect);
            return true;
        }

        public static void Update()
        {
            if (early.IsWaiting)
            {
                early.Update(Owner, Room, GameSession.inMenus, Now);
            }
        }
    }
}
