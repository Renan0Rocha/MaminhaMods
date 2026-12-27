using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using HarmonyLib;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Troca as chamadas à Steam pelas de FakeSteam. O código do jogo e o do mod não sabem da diferença.
    [HarmonyPatch]
    internal static class SteamPatches
    {
        [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.Init)), HarmonyPrefix]
        private static bool Init(uint appid)
        {
            SteamClient.AppId = appid;
            SteamClient.initialized = true;
            HarnessPlugin.Log.LogInfo($"[steam] simulada: {FakeSteam.NameOf(FakeSteam.MyId)} ({FakeSteam.MyId}).");
            return false;
        }

        [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.Shutdown)), HarmonyPrefix]
        private static bool Shutdown()
        {
            SteamClient.initialized = false;
            return false;
        }

        [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.RunCallbacks)), HarmonyPrefix]
        private static bool RunCallbacks()
        {
            FakeSteam.RunCallbacks();
            return false;
        }

        [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.RestartAppIfNecessary)), HarmonyPrefix]
        private static bool Restart(ref bool __result)
        {
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.SteamId), MethodType.Getter), HarmonyPrefix]
        private static bool MyId(ref SteamId __result)
        {
            __result = FakeSteam.MyId;
            return false;
        }

        [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.Name), MethodType.Getter), HarmonyPrefix]
        private static bool MyName(ref string __result)
        {
            __result = FakeSteam.NameOf(FakeSteam.MyId);
            return false;
        }

        [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.IsLoggedOn), MethodType.Getter), HarmonyPrefix]
        private static bool IsLoggedOn(ref bool __result)
        {
            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(SteamApps), nameof(SteamApps.GameLanguage), MethodType.Getter), HarmonyPrefix]
        private static bool Language(ref string __result)
        {
            __result = "brazilian";
            return false;
        }

        [HarmonyPatch(typeof(SteamFriends), nameof(SteamFriends.OpenOverlay)), HarmonyPrefix]
        private static bool OpenOverlay() => false;

        [HarmonyPatch(typeof(SteamFriends), nameof(SteamFriends.GetMediumAvatarAsync)), HarmonyPrefix]
        private static bool MediumAvatar(SteamId steamid, ref Task<Steamworks.Data.Image?> __result)
        {
            __result = Task.FromResult<Steamworks.Data.Image?>(FakeSteam.Avatar(steamid));
            return false;
        }

        [HarmonyPatch(typeof(Friend), nameof(Friend.Name), MethodType.Getter), HarmonyPrefix]
        private static bool FriendName(ref Friend __instance, ref string __result)
        {
            __result = FakeSteam.NameOf(__instance.Id);
            return false;
        }

        [HarmonyPatch(typeof(Friend), nameof(Friend.IsIn)), HarmonyPrefix]
        private static bool FriendIsIn(ref Friend __instance, SteamId group_or_room, ref bool __result)
        {
            FakeSteam.LobbyState lobby = FakeSteam.Find(group_or_room);
            __result = lobby != null && FakeSteam.IsMember(lobby, FakeSteam.IndexOf(__instance.Id));
            return false;
        }

        [HarmonyPatch(typeof(SteamMatchmaking), nameof(SteamMatchmaking.CreateLobbyAsync)), HarmonyPrefix]
        private static bool CreateLobby(int maxMembers, ref Task<Lobby?> __result)
        {
            __result = CreateLater(maxMembers);
            return false;
        }

        // A Steam de verdade demora a responder; responder na hora chegaria antes de Settings existir.
        private static async Task<Lobby?> CreateLater(int maxMembers)
        {
            await Task.Delay(300);
            return FakeSteam.Create(maxMembers);
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.Join)), HarmonyPrefix]
        private static bool Join(ref Lobby __instance, ref Task<RoomEnter> __result)
        {
            __result = FakeSteam.Join(__instance.Id);
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.Leave)), HarmonyPrefix]
        private static bool Leave(ref Lobby __instance)
        {
            FakeSteam.Leave(__instance.Id);
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.MemberCount), MethodType.Getter), HarmonyPrefix]
        private static bool MemberCount(ref Lobby __instance, ref int __result)
        {
            __result = FakeSteam.Find(__instance.Id)?.Members.Count ?? 0;
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.MaxMembers), MethodType.Getter), HarmonyPrefix]
        private static bool MaxMembers(ref Lobby __instance, ref int __result)
        {
            __result = FakeSteam.Find(__instance.Id)?.MaxMembers ?? 0;
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.Members), MethodType.Getter), HarmonyPrefix]
        private static bool Members(ref Lobby __instance, ref IEnumerable<Friend> __result)
        {
            var members = new List<Friend>();
            FakeSteam.LobbyState lobby = FakeSteam.Find(__instance.Id);
            if (lobby != null)
            {
                lobby.Members.ForEach(member => members.Add(new Friend(FakeSteam.IdOf(member))));
            }

            __result = members;
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.Owner), MethodType.Getter), HarmonyPrefix]
        private static bool Owner(ref Lobby __instance, ref Friend __result)
        {
            __result = new Friend(FakeSteam.OwnerOf(__instance.Id));
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.GetData)), HarmonyPrefix]
        private static bool GetData(ref Lobby __instance, string key, ref string __result)
        {
            FakeSteam.LobbyState lobby = FakeSteam.Find(__instance.Id);
            __result = lobby != null && lobby.Data.TryGetValue(key, out string value) ? value : "";
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.SetData)), HarmonyPrefix]
        private static bool SetData(ref Lobby __instance, string key, string value, ref bool __result)
        {
            __result = FakeSteam.SetData(__instance.Id, key, value);
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.SetJoinable)), HarmonyPrefix]
        private static bool SetJoinable(ref Lobby __instance, bool b, ref bool __result)
        {
            FakeSteam.LobbyState lobby = FakeSteam.Find(__instance.Id);
            if (lobby != null)
            {
                lobby.Joinable = b;
            }

            __result = lobby != null;
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.SetFriendsOnly)), HarmonyPrefix]
        private static bool SetFriendsOnly(ref bool __result)
        {
            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.SetPublic)), HarmonyPrefix]
        private static bool SetPublic(ref bool __result)
        {
            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(Lobby), nameof(Lobby.SendChatString)), HarmonyPrefix]
        private static bool SendChat(ref Lobby __instance, string message, ref bool __result)
        {
            FakeSteam.SendChat(__instance.Id, message);
            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(SocketManager), nameof(SocketManager.Receive)), HarmonyPrefix]
        private static bool Receive(SocketManager __instance)
        {
            Wire.Pump((source, data) => FakeSteam.DeliverGamePacket(__instance, source, data), FakeSteam.OnLobbyPacket);
            return false;
        }

        [HarmonyPatch(typeof(SocketManager), nameof(SocketManager.Close)), HarmonyPrefix]
        private static bool CloseSocket(ref bool __result)
        {
            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(Connection), nameof(Connection.Close)), HarmonyPrefix]
        private static bool CloseConnection(ref bool __result)
        {
            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(Connection), nameof(Connection.ConnectionName), MethodType.Getter), HarmonyPrefix]
        private static bool ConnectionName(ref string __result)
        {
            __result = "local";
            return false;
        }

        // Todas as outras sobrecargas de SendMessage terminam nesta.
        [HarmonyPatch(typeof(Connection), nameof(Connection.SendMessage), typeof(IntPtr), typeof(int), typeof(SendType)), HarmonyPrefix]
        private static bool SendMessage(ref Connection __instance, IntPtr ptr, int size, SendType sendType, ref Result __result)
        {
            if (__instance.Id == 0)
            {
                __result = Result.NoConnection;
                return false;
            }

            var data = new byte[size];
            Marshal.Copy(ptr, data, 0, size);
            Wire.Send((int)__instance.Id - 1, WireKind.Game, (sendType & SendType.Reliable) != 0, data, size);
            __result = Result.OK;
            return false;
        }

        [HarmonyPatch(typeof(AchievementHandler), nameof(AchievementHandler.InitializeAchievements)), HarmonyPrefix]
        private static bool NoAchievements() => false;

        [HarmonyPatch(typeof(AchievementHandler), nameof(AchievementHandler.TryAwardAchievement)), HarmonyPrefix]
        private static bool NoAward() => false;
    }

    // CreateRelaySocket<T> e ConnectRelay<T> são genéricos: em vez de corrigi-los, troca as chamadas a eles.
    [HarmonyPatch]
    internal static class RelayCallsPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SteamManager), nameof(SteamManager.Awake));
            yield return AccessTools.Method(typeof(SteamManager), nameof(SteamManager.AddMember));
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            int replaced = 0;
            foreach (CodeInstruction code in instructions)
            {
                if (code.operand is MethodInfo method && method.DeclaringType == typeof(SteamNetworkingSockets))
                {
                    if (method.Name == nameof(SteamNetworkingSockets.CreateRelaySocket))
                    {
                        code.opcode = OpCodes.Call;
                        code.operand = AccessTools.Method(typeof(RelayCallsPatch), nameof(CreateSocket));
                        replaced++;
                    }
                    else if (method.Name == nameof(SteamNetworkingSockets.ConnectRelay))
                    {
                        code.opcode = OpCodes.Call;
                        code.operand = AccessTools.Method(typeof(RelayCallsPatch), nameof(Connect));
                        replaced++;
                    }
                }

                yield return code;
            }

            if (replaced != 1)
            {
                throw new InvalidOperationException($"{original.Name}: esperava 1 chamada de relay, encontrei {replaced}.");
            }
        }

        public static SteamSocket CreateSocket(int virtualPort) => new SteamSocket();

        public static SteamConnection Connect(SteamId id, int virtualPort) => FakeSteam.Connect(id);
    }

    // As cópias de teste não podem gravar as preferências nem mudar a resolução do jogo instalado.
    [HarmonyPatch]
    internal static class KeepUserSettingsPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PlayerPrefs), nameof(PlayerPrefs.SetInt));
            yield return AccessTools.Method(typeof(PlayerPrefs), nameof(PlayerPrefs.SetFloat));
            yield return AccessTools.Method(typeof(PlayerPrefs), nameof(PlayerPrefs.SetString));
            yield return AccessTools.Method(typeof(Screen), nameof(Screen.SetResolution), new[] { typeof(int), typeof(int), typeof(FullScreenMode) });
        }

        private static bool Prefix() => false;
    }

    // Ao abrir, o jogo apaga os replays além dos 1000 mais recentes; os testes não podem gravar nem apagar os do usuário.
    [HarmonyPatch(typeof(Host), nameof(Host.PrepareReplaySaving))]
    internal static class KeepUserReplaysPatch
    {
        private static bool Prefix()
        {
            return false;
        }
    }

    // O replay que o jogo gravaria na pasta do usuário vai para a pasta do teste.
    [HarmonyPatch(typeof(Host), nameof(Host.SaveReplay))]
    internal static class ReplaysInTestFolderPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo write = AccessTools.Method(typeof(File), nameof(File.WriteAllBytes));
            List<CodeInstruction> codes = instructions.ToList();
            CodeInstruction call = codes.Single(code => code.Calls(write));
            call.operand = AccessTools.Method(typeof(ReplaysInTestFolderPatch), nameof(Save));
            return codes;
        }

        public static void Save(string path, byte[] replay)
        {
            string name = $"replay-{TestSettings.Index}-{Path.GetFileName(path)}";
            File.WriteAllBytes(Path.Combine(TestSettings.OutputDir, name), replay);
            int frames = NetworkTools.ReadCompressedReplay(replay, out StartRequestPacket start).Count;
            HarnessPlugin.Log.LogInfo($"[replay] gravado em {name}: {start.nrOfPlayers} jogadores, nível {start.currentLevel}, {frames} quadros.");
        }
    }
}
