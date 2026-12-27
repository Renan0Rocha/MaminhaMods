using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BoplMorePlayers.Central;
using BoplMorePlayers.Diagnostics;
using BoplMorePlayers.Match;
using HarmonyLib;
using Steamworks;

namespace BoplMorePlayers.Patches
{
    // Lobby Steam com Plugin.MaxPlayers vagas em vez de 4.
    [HarmonyPatch]
    internal static class LobbySizePatch
    {
        private const int VanillaLobbySize = 4;

        // CreateFriendLobby é async: o código fica no MoveNext da máquina de estados gerada pelo compilador.
        private static MethodBase TargetMethod()
        {
            MethodInfo createFriendLobby = AccessTools.Method(typeof(SteamManager), nameof(SteamManager.CreateFriendLobby));
            Type stateMachine = createFriendLobby.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType;
            return AccessTools.Method(stateMachine, "MoveNext");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo createLobby = AccessTools.Method(typeof(SteamMatchmaking), nameof(SteamMatchmaking.CreateLobbyAsync));
            List<CodeInstruction> codes = instructions.ToList();

            int replaced = 0;
            for (int i = 1; i < codes.Count; i++)
            {
                if (codes[i].Calls(createLobby) && codes[i - 1].LoadsConstant(VanillaLobbySize))
                {
                    codes[i - 1].opcode = OpCodes.Call;
                    codes[i - 1].operand = AccessTools.PropertyGetter(typeof(Plugin), nameof(Plugin.MaxPlayers));
                    replaced++;
                }
            }

            PatchGuard.ExpectOnce(replaced, "CreateLobbyAsync(4) em SteamManager.CreateFriendLobby");
            return codes;
        }
    }

    [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.HostGame))]
    internal static class HostGamePatch
    {
        private static bool Prefix(SteamManager __instance, PlayerInit hostPlayer)
        {
            OnlineMatch.HostGame(__instance, hostPlayer);
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.HostNextLevel))]
    internal static class HostNextLevelPatch
    {
        private static bool Prefix(SteamManager __instance, Player hostPlayer, NamedSpriteList abilityIcons)
        {
            if (OnlineMatch.Setup == null)
            {
                return true;
            }

            OnlineMatch.HostNextLevel(__instance, hostPlayer, abilityIcons);
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.InitNetworkClient))]
    internal static class InitNetworkClientPatch
    {
        private static bool Prefix(SteamManager __instance)
        {
            if (OnlineMatch.Setup == null)
            {
                return true;
            }

            OnlineMatch.InitNetworkClient(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.ForceLoadNextLevel))]
    internal static class ForceLoadNextLevelPatch
    {
        private static bool Prefix()
        {
            if (OnlineMatch.Setup == null)
            {
                return true;
            }

            OnlineMatch.ForceLoadNextLevel();
            return false;
        }
    }

    [HarmonyPatch(typeof(CharacterSelectHandler_online), nameof(CharacterSelectHandler_online.ForceStartGame))]
    internal static class ForceStartGamePatch
    {
        // Replays continuam no caminho vanilla, que lê o StartRequestPacket gravado no arquivo.
        private static bool Prefix(PlayerColors pcs)
        {
            if (GameLobby.isPlayingAReplay || OnlineMatch.Setup == null)
            {
                return true;
            }

            OnlineMatch.ForceStartGame(pcs);
            return false;
        }
    }

    [HarmonyPatch(typeof(Host), nameof(Host.Init))]
    internal static class HostInitPatch
    {
        private static void Postfix(Host __instance)
        {
            InputFrames.Reset();
            CentralMode.BeginRound(__instance);
        }
    }

    [HarmonyPatch(typeof(Host), nameof(Host.ProcessNetworkPackets))]
    internal static class ProcessNetworkPacketsPatch
    {
        private static bool Prefix(Host __instance)
        {
            if (CentralMode.IsActive)
            {
                CentralMode.Process(__instance);
            }
            else
            {
                InputFrames.ProcessNetworkPackets(__instance);
            }

            return false;
        }
    }

    // Em Host.Update, só duas coisas mudam: o Dequeue do frame passa a consumir também a fila dos jogadores 5..8,
    // e os inputs deles são aplicados logo depois dos de p1..p4. O resto do método (atraso adaptativo, espera
    // por inputs, desconexão, replays) continua vanilla.
    [HarmonyPatch(typeof(Host), nameof(Host.Update))]
    internal static class HostUpdatePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo vanillaDequeue = AccessTools.Method(typeof(Queue<InputPacketQuad>), nameof(Queue<InputPacketQuad>.Dequeue));
            FieldInfo previousInputQuad = AccessTools.Field(typeof(Host), nameof(Host.previousInputQuad));
            List<CodeInstruction> codes = instructions.ToList();

            int dequeues = 0;
            int applies = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].Calls(vanillaDequeue))
                {
                    codes[i].opcode = OpCodes.Call;
                    codes[i].operand = AccessTools.Method(typeof(InputFrames), nameof(InputFrames.DequeueFrame));
                    dequeues++;
                }
                else if (codes[i].StoresField(previousInputQuad))
                {
                    // "previousInputQuad = item;" vem logo depois dos quatro OverrideInputWithNetworkInput e antes
                    // do try que chama Updater.TickSimulation (conferido no IL da 2.5.1).
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Call,
                        AccessTools.Method(typeof(InputFrames), nameof(InputFrames.ApplyCurrentFrame))));
                    i++;
                    applies++;
                }
            }

            PatchGuard.ExpectOnce(dequeues, "InputBuffer.Dequeue() em Host.Update");
            PatchGuard.ExpectOnce(applies, "previousInputQuad = item em Host.Update");
            return codes;
        }
    }

    // O jogo continua vigiando as conexões da partida online que acabou: se um daqueles amigos sai depois, Host.Update trata
    // como queda no meio dela. Na sala, cada um que ficou iria para uma sala só dele, e o grupo se desfaria; numa partida no
    // mesmo PC, ela fecharia quando o último saísse. De volta à sala, essas conexões não valem mais: a próxima partida monta
    // a própria lista.
    [HarmonyPatch(typeof(CharacterSelectHandler_online), nameof(CharacterSelectHandler_online.Awake))]
    internal static class ForgetFinishedMatchPatch
    {
        private static void Postfix()
        {
            SteamManager.networkClientHandle?.ClearClients();
            CentralMode.ForgetMatch();
        }
    }

    // Quando o dono da sala sai no meio da partida, o dono novo manda a configuração da sala aos outros, e o original procura a
    // tela de escolha de personagem, que já foi destruída. A exceção descartava o resto das mensagens que chegaram junto.
    [HarmonyPatch(typeof(CharacterSelectHandler_online), nameof(CharacterSelectHandler_online.OnLobbyInit))]
    internal static class LobbyInitDuringMatchPatch
    {
        private static void Prefix()
        {
            // Para a Unity, um objeto destruído é igual a null; para o "?." do original, não.
            if (CharacterSelectHandler_online.selfRef == null)
            {
                CharacterSelectHandler_online.selfRef = null;
            }
        }
    }

    // Fim de cada frame da simulação: momento em que todas as máquinas estão no mesmo estado (DesyncMonitor).
    [HarmonyPatch(typeof(Updater), nameof(Updater.TickSimulation))]
    internal static class SimulationTickPatch
    {
        private static void Postfix()
        {
            DesyncMonitor.OnSimulationTick();
        }
    }

    [HarmonyPatch(typeof(Host), nameof(Host.Update))]
    internal static class RoundReportPatch
    {
        private static void Prefix(Host __instance) => RoundReport.BeforeHostUpdate(__instance);

        private static void Postfix(Host __instance) => RoundReport.AfterHostUpdate(__instance);
    }

    internal static class PatchGuard
    {
        // Transpilers só alteram o padrão exato conferido no IL. Se uma atualização do jogo mudar o método,
        // a exceção faz o Harmony desistir do patch e o Plugin registra qual falhou.
        public static void ExpectOnce(int matches, string pattern)
        {
            if (matches != 1)
            {
                throw new InvalidOperationException($"Padrão '{pattern}' encontrado {matches} vezes; esperava 1.");
            }
        }
    }
}
