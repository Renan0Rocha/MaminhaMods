using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using HarmonyLib;
using Steamworks;
using Steamworks.Data;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Estado da Steam simulada: identidade desta cópia, lobbies conhecidos e conexões abertas.
    internal static class FakeSteam
    {
        internal sealed class LobbyState
        {
            public ulong Id;
            public int MaxMembers;
            public bool Joinable = true;
            public readonly List<int> Members = new List<int>();
            public readonly Dictionary<int, float> ArrivedAt = new Dictionary<int, float>();
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
        }

        private enum LobbyMessage : byte
        {
            JoinRequest = 1,
            JoinAccepted = 2,
            JoinRefused = 3,
            MemberJoined = 4,
            MemberLeft = 5,
            Data = 6,
            Chat = 7,
            Invite = 8
        }

        private const ulong FirstAccount = 76561197960265728UL + 900001UL;
        private const ulong FirstLobby = 109775240000000000UL;
        private const float ConnectDelaySeconds = 0.25f;

        // Sem ouvir nada do outro lado, a Steam fecha a conexão depois deste tempo (é o padrão dela) e, mais tarde, tira a pessoa
        // da sala (este prazo é uma estimativa).
        public const float ConnectionTimeoutSeconds = 10f;
        private const float LobbyTimeoutSeconds = 25f;

        private static readonly string[] names =
        {
            "Ana", "Bruno", "Carla_Muito_Comprida_99", "Diego", "Eva", "Fábio", "Gi", "Hugo"
        };

        private static readonly Dictionary<ulong, LobbyState> lobbies = new Dictionary<ulong, LobbyState>();
        private static readonly Dictionary<ulong, TaskCompletionSource<RoomEnter>> joins =
            new Dictionary<ulong, TaskCompletionSource<RoomEnter>>();

        private static readonly List<SteamConnection> connections = new List<SteamConnection>();
        private static readonly List<KeyValuePair<float, SteamConnection>> connecting =
            new List<KeyValuePair<float, SteamConnection>>();

        private static readonly Dictionary<int, float> heardAt = new Dictionary<int, float>();
        private static int lobbiesCreated;

        public static SteamId MyId => IdOf(TestSettings.Index);

        // Sala do último convite recebido.
        public static ulong HostLobbyId { get; private set; } = FirstLobby + 1;

        public static SteamId IdOf(int index) => FirstAccount + (ulong)index;

        public static int IndexOf(SteamId id)
        {
            ulong index = id.Value - FirstAccount;
            return index < 64 ? (int)index : -1;
        }

        public static string NameOf(SteamId id)
        {
            int index = IndexOf(id);
            return index >= 0 ? names[index % names.Length] : $"desconhecido {id.Value}";
        }

        public static LobbyState Find(SteamId id) => lobbies.TryGetValue(id.Value, out LobbyState state) ? state : null;

        public static bool IsMember(LobbyState lobby, int index)
        {
            bool isRecent = lobby.ArrivedAt.TryGetValue(index, out float arrivedAt)
                && Time.realtimeSinceStartup - arrivedAt < TestSettings.LateMembersSeconds;
            return lobby.Members.Contains(index) && !isRecent;
        }

        public static SteamId OwnerOf(SteamId id)
        {
            LobbyState state = Find(id);
            return state != null && state.Members.Count > 0 ? IdOf(state.Members[0]) : default;
        }

        public static Lobby Create(int maxMembers)
        {
            // O primeiro lobby da cópia 0 tem id conhecido, para o convite; os outros só precisam ser únicos.
            ulong id = FirstLobby + (ulong)(TestSettings.Index * 1000) + (ulong)(++lobbiesCreated);
            var state = new LobbyState { Id = id, MaxMembers = maxMembers };
            state.Members.Add(TestSettings.Index);
            lobbies[id] = state;
            HarnessPlugin.Log.LogInfo($"[steam] lobby {id} criado com {maxMembers} vagas.");

            // A Steam avisa que entrou também quem cria a sala; é aí que o jogo esquece as conexões da sala anterior.
            pendingEvents.Add(() => Raise(nameof(SteamMatchmaking.OnLobbyEntered), typeof(SteamMatchmaking), new Lobby(id)));
            return new Lobby(id);
        }

        public static Task<RoomEnter> Join(SteamId lobbyId)
        {
            var completion = new TaskCompletionSource<RoomEnter>();
            joins[lobbyId.Value] = completion;
            SendLobby(OwnerIndexFromId(lobbyId.Value), LobbyMessage.JoinRequest, lobbyId.Value, writer => { });
            return completion.Task;
        }

        public static void Leave(SteamId lobbyId)
        {
            LobbyState state = Find(lobbyId);
            if (state == null)
            {
                return;
            }

            foreach (int member in state.Members)
            {
                if (member != TestSettings.Index)
                {
                    SendLobby(member, LobbyMessage.MemberLeft, state.Id, writer => writer.Write((byte)TestSettings.Index));
                }
            }

            lobbies.Remove(state.Id);
        }

        public static bool SetData(SteamId lobbyId, string key, string value)
        {
            LobbyState state = Find(lobbyId);
            if (state == null || state.Members.Count == 0 || state.Members[0] != TestSettings.Index)
            {
                return false;
            }

            state.Data[key] = value;
            foreach (int member in state.Members)
            {
                if (member != TestSettings.Index)
                {
                    SendLobby(member, LobbyMessage.Data, state.Id, writer =>
                    {
                        writer.Write(key);
                        writer.Write(value);
                    });
                }
            }

            pendingDataEvents.Add(state.Id);
            return true;
        }

        private static readonly List<ulong> pendingDataEvents = new List<ulong>();
        private static readonly List<Action> pendingEvents = new List<Action>();

        public static void SendChat(SteamId lobbyId, string text)
        {
            LobbyState state = Find(lobbyId);
            if (state == null)
            {
                return;
            }

            foreach (int member in state.Members)
            {
                if (member == TestSettings.Index)
                {
                    pendingEvents.Add(() => RaiseChat(state.Id, TestSettings.Index, text));
                }
                else
                {
                    SendLobby(member, LobbyMessage.Chat, state.Id, writer => writer.Write(text));
                }
            }
        }

        public static SteamConnection Connect(SteamId id)
        {
            var connection = new SteamConnection { Connection = (uint)(IndexOf(id) + 1) };
            connections.Add(connection);
            connecting.Add(new KeyValuePair<float, SteamConnection>(Time.realtimeSinceStartup + ConnectDelaySeconds, connection));
            return connection;
        }

        public static void HeardFrom(int index)
        {
            heardAt[index] = Time.realtimeSinceStartup;
        }

        // Quem fechou o jogo sem avisar ou ficou sem internet.
        private static void NoticeSilence()
        {
            float now = Time.realtimeSinceStartup;
            float lobbyTimeout = LobbyTimeoutSeconds + TestSettings.LateNoticeMs / 1000f;
            foreach (SteamConnection connection in connections.ToArray())
            {
                int index = (int)connection.Connection.Id - 1;
                if (connection.Connected && heardAt.TryGetValue(index, out float at) && now - at > ConnectionTimeoutSeconds)
                {
                    HarnessPlugin.Log.LogInfo($"[steam] conexão com {names[index % names.Length]} fechada: {ConnectionTimeoutSeconds:F0} s sem resposta.");
                    connection.OnDisconnected(default);
                }
            }

            foreach (LobbyState lobby in new List<LobbyState>(lobbies.Values))
            {
                foreach (int member in lobby.Members.ToArray())
                {
                    if (member != TestSettings.Index && heardAt.TryGetValue(member, out float at) && now - at > lobbyTimeout)
                    {
                        HarnessPlugin.Log.LogInfo($"[steam] {names[member % names.Length]} saiu da sala por falta de resposta.");
                        lobby.Members.Remove(member);
                        CloseConnectionsTo(member);
                        Raise(nameof(SteamMatchmaking.OnLobbyMemberDisconnected), typeof(SteamMatchmaking), new Lobby(lobby.Id), new Friend(IdOf(member)));
                    }
                }
            }
        }

        // Equivale a SteamClient.RunCallbacks: eventos represados e conexões que terminaram de abrir.
        public static void RunCallbacks()
        {
            NoticeSilence();
            foreach (ulong lobby in pendingDataEvents.ToArray())
            {
                Raise(nameof(SteamMatchmaking.OnLobbyDataChanged), typeof(SteamMatchmaking), new Lobby(lobby));
            }

            pendingDataEvents.Clear();
            foreach (Action pending in pendingEvents.ToArray())
            {
                pending();
            }

            pendingEvents.Clear();
            for (int i = connecting.Count - 1; i >= 0; i--)
            {
                if (Time.realtimeSinceStartup >= connecting[i].Key)
                {
                    SteamConnection connection = connecting[i].Value;
                    connecting.RemoveAt(i);

                    // Cada conexão tem o próprio relógio: quem fechou o jogo e voltou não herda o silêncio de antes.
                    HeardFrom((int)connection.Connection.Id - 1);
                    connection.OnConnected(default);
                }
            }
        }

        public static void InviteEveryone(SteamId lobbyId)
        {
            HostLobbyId = lobbyId.Value;
            for (int i = 0; i < TestSettings.Count; i++)
            {
                if (i != TestSettings.Index)
                {
                    SendLobby(i, LobbyMessage.Invite, lobbyId.Value, writer => { });
                }
            }
        }

        // Aceitar um convite pela Steam dispara exatamente este evento no jogo.
        public static void AcceptInvite()
        {
            Raise(nameof(SteamFriends.OnGameLobbyJoinRequested), typeof(SteamFriends), new Lobby(HostLobbyId), IdOf(TestSettings.HostIndex));
        }

        public static void OnLobbyPacket(int source, byte[] data)
        {
            using var reader = new BinaryReader(new MemoryStream(data));
            var type = (LobbyMessage)reader.ReadByte();
            ulong lobbyId = reader.ReadUInt64();
            LobbyState state = lobbies.TryGetValue(lobbyId, out LobbyState known) ? known : null;
            switch (type)
            {
                case LobbyMessage.Invite:
                    HostLobbyId = lobbyId;
                    break;
                case LobbyMessage.JoinRequest:
                    AnswerJoin(source, lobbyId, state);
                    break;
                case LobbyMessage.JoinRefused:
                    CompleteJoin(lobbyId, (RoomEnter)reader.ReadByte());
                    break;
                case LobbyMessage.JoinAccepted:
                {
                    state = new LobbyState { Id = lobbyId, MaxMembers = reader.ReadByte() };
                    int members = reader.ReadByte();
                    for (int i = 0; i < members; i++)
                    {
                        state.Members.Add(reader.ReadByte());
                    }

                    int entries = reader.ReadByte();
                    for (int i = 0; i < entries; i++)
                    {
                        string key = reader.ReadString();
                        state.Data[key] = reader.ReadString();
                    }

                    lobbies[lobbyId] = state;
                    CompleteJoin(lobbyId, RoomEnter.Success);
                    Raise(nameof(SteamMatchmaking.OnLobbyEntered), typeof(SteamMatchmaking), new Lobby(lobbyId));
                    break;
                }
                case LobbyMessage.MemberJoined:
                {
                    int member = reader.ReadByte();
                    if (state != null && !state.Members.Contains(member))
                    {
                        state.Members.Add(member);
                        state.ArrivedAt[member] = Time.realtimeSinceStartup;
                        Raise(nameof(SteamMatchmaking.OnLobbyMemberJoined), typeof(SteamMatchmaking), new Lobby(lobbyId), new Friend(IdOf(member)));
                    }

                    break;
                }
                case LobbyMessage.MemberLeft:
                {
                    int member = reader.ReadByte();
                    if (state != null && state.Members.Remove(member))
                    {
                        CloseConnectionsTo(member);
                        Raise(nameof(SteamMatchmaking.OnLobbyMemberLeave), typeof(SteamMatchmaking), new Lobby(lobbyId), new Friend(IdOf(member)));
                    }

                    break;
                }
                case LobbyMessage.Data:
                    if (state != null)
                    {
                        string key = reader.ReadString();
                        state.Data[key] = reader.ReadString();
                        Raise(nameof(SteamMatchmaking.OnLobbyDataChanged), typeof(SteamMatchmaking), new Lobby(lobbyId));
                    }

                    break;
                case LobbyMessage.Chat:
                    if (state != null)
                    {
                        RaiseChat(lobbyId, source, reader.ReadString());
                    }

                    break;
            }
        }

        private static void AnswerJoin(int source, ulong lobbyId, LobbyState state)
        {
            RoomEnter answer = state == null ? RoomEnter.DoesntExist
                : !state.Joinable ? RoomEnter.NotAllowed
                : state.Members.Count >= state.MaxMembers ? RoomEnter.Full
                : RoomEnter.Success;
            if (answer != RoomEnter.Success)
            {
                HarnessPlugin.Log.LogInfo($"[steam] entrada de {names[source % names.Length]} recusada: {answer}.");
                SendLobby(source, LobbyMessage.JoinRefused, lobbyId, writer => writer.Write((byte)answer));
                return;
            }

            if (!state.Members.Contains(source))
            {
                state.Members.Add(source);
                state.ArrivedAt[source] = Time.realtimeSinceStartup;
            }

            SendLobby(source, LobbyMessage.JoinAccepted, lobbyId, writer =>
            {
                writer.Write((byte)state.MaxMembers);
                writer.Write((byte)state.Members.Count);
                state.Members.ForEach(member => writer.Write((byte)member));
                writer.Write((byte)state.Data.Count);
                foreach (KeyValuePair<string, string> entry in state.Data)
                {
                    writer.Write(entry.Key);
                    writer.Write(entry.Value);
                }
            });

            foreach (int member in state.Members)
            {
                if (member != source && member != TestSettings.Index)
                {
                    SendLobby(member, LobbyMessage.MemberJoined, lobbyId, writer => writer.Write((byte)source));
                }
            }

            Raise(nameof(SteamMatchmaking.OnLobbyMemberJoined), typeof(SteamMatchmaking), new Lobby(lobbyId), new Friend(IdOf(source)));
        }

        private static void CompleteJoin(ulong lobbyId, RoomEnter result)
        {
            if (joins.TryGetValue(lobbyId, out TaskCompletionSource<RoomEnter> completion))
            {
                joins.Remove(lobbyId);
                completion.SetResult(result);
            }
        }

        private static void CloseConnectionsTo(int member)
        {
            for (int i = connections.Count - 1; i >= 0; i--)
            {
                if (connections[i].Connection.Id == member + 1)
                {
                    SteamConnection connection = connections[i];
                    connections.RemoveAt(i);
                    connecting.RemoveAll(entry => entry.Value == connection);
                    connection.OnDisconnected(default);
                }
            }
        }

        private static int OwnerIndexFromId(ulong lobbyId) => (int)((lobbyId - FirstLobby) / 1000);

        private static void RaiseChat(ulong lobbyId, int source, string text)
        {
            Raise(nameof(SteamMatchmaking.OnChatMessage), typeof(SteamMatchmaking), new Lobby(lobbyId), new Friend(IdOf(source)), text);
        }

        private static void SendLobby(int target, LobbyMessage type, ulong lobbyId, Action<BinaryWriter> write)
        {
            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)type);
                writer.Write(lobbyId);
                write(writer);
            }

            byte[] data = stream.ToArray();
            Wire.Send(target, WireKind.Lobby, true, data, data.Length);
        }

        // Eventos estáticos do Facepunch: o campo gerado tem o mesmo nome do evento.
        private static void Raise(string eventName, Type owner, params object[] arguments)
        {
            var handler = (Delegate)AccessTools.Field(owner, eventName).GetValue(null);
            if (handler == null)
            {
                return;
            }

            try
            {
                handler.DynamicInvoke(arguments);
            }
            catch (Exception exception)
            {
                HarnessPlugin.Log.LogError($"[steam] erro no evento {eventName}: {exception.InnerException ?? exception}");
            }
        }

        public static void DeliverGamePacket(SocketManager socket, int source, byte[] data)
        {
            NetIdentity identity = IdOf(source);
            GCHandle handle = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                socket.OnMessage((uint)(source + 1), identity, handle.AddrOfPinnedObject(), data.Length, 0, 0, 0);
            }
            finally
            {
                handle.Free();
            }
        }

        // Cada jogador ganha um avatar de cor própria com listras, para conferir quem está em qual quadrado.
        public static Steamworks.Data.Image Avatar(SteamId id)
        {
            const int size = 64;
            int index = Math.Max(IndexOf(id), 0);
            UnityEngine.Color color = UnityEngine.Color.HSVToRGB(index / 8f, 0.7f, 0.9f);
            var data = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool stripe = x / 7 % 2 == 1 && x / 14 < index + 1 && y > 20 && y < 44;
                    int offset = (y * size + x) * 4;
                    data[offset] = stripe ? (byte)255 : (byte)(color.r * 255);
                    data[offset + 1] = stripe ? (byte)255 : (byte)(color.g * 255);
                    data[offset + 2] = stripe ? (byte)255 : (byte)(color.b * 255);
                    data[offset + 3] = 255;
                }
            }

            return new Steamworks.Data.Image { Width = size, Height = size, Data = data };
        }
    }
}
