using System.Collections.Generic;
using System.IO;
using BoplMorePlayers.Network;

namespace BoplMorePlayers.Match
{
    internal sealed class PlayerSetup
    {
        public byte PlayerId;
        public ulong SteamId;
        public byte Color;
        public byte Team;
        public byte Ability1;
        public byte Ability2;
        public byte Ability3;
    }

    // Equivalente de StartRequestPacket (fixo em p1..p4 e 105 bytes) para até Protocol.MaxPlayers jogadores.
    // O host envia no início da partida e a cada nova rodada, como ModMessageType.StartRequest.
    internal sealed class MatchSetup
    {
        public ushort SeqNum;
        public uint Seed;

        // Como no vanilla: jogadores no lobby quando o pacote foi montado, não necessariamente Players.Count.
        public byte NrOfPlayers;

        public byte NrOfAbilities;
        public byte CurrentLevel;
        public byte FrameBufferSize;
        public byte IsDemoMask;

        // Quem junta os comandos de todos nesta rodada (CentralRound); 0 é cada um trocar comandos com cada um, como no original.
        public byte HubPlayerId;

        // Sempre ordenados por PlayerId: a ordem da lista de jogadores precisa ser igual em todas as máquinas.
        public List<PlayerSetup> Players { get; } = new List<PlayerSetup>();

        public PlayerSetup FindByPlayerId(int playerId)
        {
            return Players.Find(player => player.PlayerId == playerId);
        }

        public PlayerSetup FindBySteamId(ulong steamId)
        {
            return Players.Find(player => player.SteamId == steamId);
        }

        public void Write(PacketWriter writer)
        {
            writer.WriteUInt16(SeqNum);
            writer.WriteUInt32(Seed);
            writer.WriteByte(NrOfPlayers);
            writer.WriteByte(NrOfAbilities);
            writer.WriteByte(CurrentLevel);
            writer.WriteByte(FrameBufferSize);
            writer.WriteByte(IsDemoMask);
            writer.WriteByte(HubPlayerId);

            writer.WriteByte((byte)Players.Count);
            foreach (PlayerSetup player in Players)
            {
                writer.WriteByte(player.PlayerId);
                writer.WriteUInt64(player.SteamId);
                writer.WriteByte(player.Color);
                writer.WriteByte(player.Team);
                writer.WriteByte(player.Ability1);
                writer.WriteByte(player.Ability2);
                writer.WriteByte(player.Ability3);
            }
        }

        public static MatchSetup Read(PacketReader reader)
        {
            var setup = new MatchSetup();
            setup.SeqNum = reader.ReadUInt16();
            setup.Seed = reader.ReadUInt32();
            setup.NrOfPlayers = reader.ReadByte();
            setup.NrOfAbilities = reader.ReadByte();
            setup.CurrentLevel = reader.ReadByte();
            setup.FrameBufferSize = reader.ReadByte();
            setup.IsDemoMask = reader.ReadByte();
            setup.HubPlayerId = reader.ReadByte();

            int playerCount = reader.ReadByte();
            if (playerCount > Protocol.MaxPlayers)
            {
                throw new InvalidDataException($"StartRequest com {playerCount} jogadores; o máximo é {Protocol.MaxPlayers}.");
            }

            for (int i = 0; i < playerCount; i++)
            {
                var player = new PlayerSetup();
                player.PlayerId = reader.ReadByte();
                player.SteamId = reader.ReadUInt64();
                player.Color = reader.ReadByte();
                player.Team = reader.ReadByte();
                player.Ability1 = reader.ReadByte();
                player.Ability2 = reader.ReadByte();
                player.Ability3 = reader.ReadByte();

                if (player.PlayerId < 1 || player.PlayerId > Protocol.MaxPlayers)
                {
                    throw new InvalidDataException($"PlayerId {player.PlayerId} fora de 1..{Protocol.MaxPlayers}.");
                }

                if (setup.FindByPlayerId(player.PlayerId) != null)
                {
                    throw new InvalidDataException($"PlayerId {player.PlayerId} repetido.");
                }

                setup.Players.Add(player);
            }

            if (setup.HubPlayerId != 0 && setup.FindByPlayerId(setup.HubPlayerId) == null)
            {
                throw new InvalidDataException($"O central seria o jogador {setup.HubPlayerId}, que não está na partida.");
            }

            setup.Players.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));
            return setup;
        }
    }
}
