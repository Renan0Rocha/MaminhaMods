using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BoplMorePlayers.Diagnostics;
using BoplMorePlayers.Match;
using BoplMorePlayers.Network;
using HarmonyLib;
using Steamworks.Data;

namespace BoplMorePlayers.Patches
{
    // Porta de entrada de todos os pacotes recebidos. Roda antes do despacho vanilla, que é
    // pelo tamanho do pacote; retornar false impede o método original de ver o pacote.
    [HarmonyPatch(typeof(SteamSocket), nameof(SteamSocket.OnMessage))]
    internal static class SteamSocketReceivePatch
    {
        private static bool Prefix(NetIdentity identity, IntPtr data, int size)
        {
            try
            {
                bool handled = ModNetwork.TryReceive(identity, data, size)
                               || SixBytePackets.TryReceive(identity, data, size)
                               || OwnerOrders.TryReceive(identity, data, size);
                return !handled;
            }
            catch (Exception exception)
            {
                LogOnce.Error($"receive:{size}",
                    $"Erro ao tratar pacote de {size} bytes de {identity.SteamId} (repetições omitidas): {exception}");
                return false;
            }
        }
    }

    // SteamConnection é a conexão que este jogo abriu para outro membro do lobby (SteamManager.AddMember).
    // Assim que ela fica pronta, avisa o outro lado de que este jogo tem o mod.
    [HarmonyPatch(typeof(SteamConnection), nameof(SteamConnection.OnConnected))]
    internal static class SendHelloOnConnectPatch
    {
        private static void Postfix(SteamConnection __instance)
        {
            try
            {
                Hello.SendTo(__instance);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Falha ao enviar o olá do mod para {__instance.steamName}: {exception}");
            }
        }
    }

    // Move o ping de lobby de 5 para Protocol.LobbyPingByte, liberando o byte 5 para o ack de partida do jogador 5.
    [HarmonyPatch(typeof(SteamConnection), nameof(SteamConnection.SendPing))]
    internal static class SendPingPatch
    {
        private const int VanillaPingByte = 5;

        // Troca só a constante de "new Ack { playerId = 5, ... }". Transpiler em vez de reescrever o
        // método para não duplicar a lógica vanilla; se o padrão sumir numa atualização, falha na hora.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo playerIdField = AccessTools.Field(typeof(Ack), nameof(Ack.playerId));
            List<CodeInstruction> codes = instructions.ToList();

            int replaced = 0;
            for (int i = 1; i < codes.Count; i++)
            {
                if (codes[i].StoresField(playerIdField) && codes[i - 1].LoadsConstant(VanillaPingByte))
                {
                    codes[i - 1].opcode = OpCodes.Ldc_I4;
                    codes[i - 1].operand = (int)Protocol.LobbyPingByte;
                    replaced++;
                }
            }

            if (replaced != 1)
            {
                throw new InvalidOperationException(
                    $"SteamConnection.SendPing mudou: esperava 1 'playerId = {VanillaPingByte}', encontrei {replaced}.");
            }

            return codes;
        }
    }
}
