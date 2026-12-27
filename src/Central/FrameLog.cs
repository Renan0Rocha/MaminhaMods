using System;
using System.IO;
using BoplMorePlayers.Network;

namespace BoplMorePlayers.Central
{
    // Os comandos de todos os jogadores, quadro a quadro, desde o começo da rodada (o primeiro quadro é o 1). Cabe na memória
    // sem esforço (menos de 2 KB por segundo) e permite mandar de novo qualquer trecho a quem ficou para trás.
    internal sealed class FrameLog
    {
        private const int Players = Protocol.MaxPlayers;
        private const int MaxFramesPerPacket = byte.MaxValue;
        private const int InitialFrames = 4096;

        private readonly PlayerCommand[] lastRead = new PlayerCommand[Players];
        private PlayerCommand[] commands = new PlayerCommand[InitialFrames * Players];

        public int Count { get; private set; }

        public PlayerCommand Get(int frame, int playerId) => commands[Index(frame) + playerId - 1];

        // frame[i] é o jogador de id i + 1.
        public void Append(PlayerCommand[] frame)
        {
            if ((Count + 1) * Players > commands.Length)
            {
                Array.Resize(ref commands, commands.Length * 2);
            }

            Array.Copy(frame, 0, commands, Count * Players, Players);
            Count++;
        }

        // Escreve, a partir do quadro first, os que couberem em maxBytes. Cada quadro leva só os jogadores que mudaram em
        // relação ao anterior do mesmo pacote; o primeiro é comparado com "ninguém apertando nada".
        public void Write(PacketWriter packet, int first, int maxBytes)
        {
            packet.WriteUInt32((uint)first);
            int countOffset = packet.Length;
            packet.WriteByte(0);

            int count = 0;
            for (int frame = first; frame <= Count && count < MaxFramesPerPacket; frame++)
            {
                int changed = 0;
                int size = 1;
                for (int player = 0; player < Players; player++)
                {
                    PlayerCommand before = count == 0 ? default : commands[Index(frame - 1) + player];
                    if (!commands[Index(frame) + player].SameAs(before))
                    {
                        changed |= 1 << player;
                        size += 3;
                    }
                }

                if (packet.Length + size > maxBytes)
                {
                    break;
                }

                packet.WriteByte((byte)changed);
                for (int player = 0; player < Players; player++)
                {
                    if ((changed & (1 << player)) != 0)
                    {
                        PlayerCommand command = commands[Index(frame) + player];
                        packet.WriteByte(command.Angle);
                        packet.WriteUInt16(command.Buttons);
                    }
                }

                count++;
            }

            packet.SetByteAt(countOffset, (byte)count);
        }

        // Acrescenta os quadros do pacote que ainda não estavam aqui. Um pacote que comece depois do próximo esperado não serve:
        // faltaria um pedaço no meio, e quem o mandou ainda vai repetir a partir do que falta.
        public void Read(PacketReader packet)
        {
            int first = (int)packet.ReadUInt32();
            int count = packet.ReadByte();
            if (first < 1)
            {
                throw new InvalidDataException($"Pacote de quadros começa no {first}.");
            }

            if (first > Count + 1)
            {
                return;
            }

            Array.Clear(lastRead, 0, lastRead.Length);
            for (int frame = first; frame < first + count; frame++)
            {
                int changed = packet.ReadByte();
                for (int player = 0; player < Players; player++)
                {
                    if ((changed & (1 << player)) != 0)
                    {
                        byte angle = packet.ReadByte();
                        lastRead[player] = new PlayerCommand(angle, packet.ReadUInt16());
                    }
                }

                if (frame == Count + 1)
                {
                    Append(lastRead);
                }
            }
        }

        private static int Index(int frame) => (frame - 1) * Players;
    }
}
