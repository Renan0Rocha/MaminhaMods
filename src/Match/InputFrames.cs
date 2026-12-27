using System;
using System.Collections.Generic;
using UnityEngine;

namespace BoplMorePlayers.Match
{
    // O frame vanilla (InputPacketQuad) só tem p1..p4. Os inputs dos jogadores 5..8 vão numa segunda fila
    // paralela a Host.InputBuffer: as duas são preenchidas juntas em ProcessNetworkPackets e consumidas
    // juntas em Host.Update, então o frame N desta fila é sempre o do InputPacketQuad N da vanilla.
    internal static class InputFrames
    {
        // Reaproveita InputPacketQuad: aqui p1..p4 são os jogadores 5..8.
        private static readonly Queue<InputPacketQuad> extraFrames = new Queue<InputPacketQuad>();
        private static InputPacketQuad currentExtraFrame;
        private static bool reportedMismatch;

        // Chamado depois de Host.Init, que limpa a fila vanilla. Sem isto, cada máquina começaria a rodada
        // seguinte com um número diferente de frames sobrando, e o placar deixaria de ser o mesmo em todas as telas.
        public static void Reset()
        {
            extraFrames.Clear();
            currentExtraFrame = default;
            reportedMismatch = false;
        }

        // As duas filas andam sempre juntas.
        public static void Enqueue(Host host, InputPacketQuad frame, InputPacketQuad extraFrame)
        {
            host.InputBuffer.Enqueue(frame);
            extraFrames.Enqueue(extraFrame);
            host.UpdatesPlacedInDelayBuffer++;
        }

        // Equivalente de Host.ProcessNetworkPackets (Host.cs:588), montando também o frame dos jogadores 5..8.
        public static void ProcessNetworkPackets(Host host)
        {
            List<Client> clients = host.clients;
            if (clients.Count == 0)
            {
                MonoBehaviour.print("There are no clients");
            }

            for (int i = 0; i < clients.Count; i++)
            {
                if (!clients[i].steamConnection.Connected && !clients[i].steamConnection.Connecting)
                {
                    MonoBehaviour.print(" a client is not connected nor connecting");
                }
            }

            bool allSynced = true;
            for (int i = 0; i < clients.Count; i++)
            {
                clients[i].ProcessNetworkPackets(Time.unscaledTime, host.inputHistory, host.AdaptiveInputDelayBuffer, (byte)host.localPlayerId);
                allSynced &= clients[i].HasReceivedSyncAck;
                allSynced &= clients[i].HasSentSyncAck;
            }

            if (allSynced && !host.allClientsSynced)
            {
                host.allClientsSynced = true;
                for (int i = 0; i < Host.delayBufferSize; i++)
                {
                    host.InputBuffer.Enqueue(default);
                    extraFrames.Enqueue(default);
                }
            }

            if (!host.allClientsSynced)
            {
                return;
            }

            uint framesReadyForEveryone = uint.MaxValue;
            for (int i = 0; i < clients.Count; i++)
            {
                framesReadyForEveryone = Math.Min(framesReadyForEveryone, clients[i].InputPacketsReceived);
            }

            framesReadyForEveryone = Math.Min(framesReadyForEveryone, host.inputPacketsSent);

            int newFrames = (int)framesReadyForEveryone - host.UpdatesPlacedInDelayBuffer;
            for (int frameIndex = 0; frameIndex < newFrames; frameIndex++)
            {
                InputPacketQuad frame = default;
                InputPacketQuad extraFrame = default;
                for (int i = 0; i < clients.Count; i++)
                {
                    Assign(ref frame, ref extraFrame, clients[i].PlayerId, clients[i].inputHistory.Dequeue());
                }

                Assign(ref frame, ref extraFrame, host.localPlayerId, host.sentPacketHistory.Dequeue());
                Enqueue(host, frame, extraFrame);
            }

            try
            {
                if (host.localPlayerId == 1)
                {
                    for (int i = 0; i < clients.Count; i++)
                    {
                        clients[i].CheckForDesyncs();
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("Desync occured, ending game " + exception);
                GameSessionHandler.EndGameImmediately();
            }
        }

        // Substitui a chamada InputBuffer.Dequeue() dentro de Host.Update.
        public static InputPacketQuad DequeueFrame(Queue<InputPacketQuad> inputBuffer)
        {
            InputPacketQuad frame = inputBuffer.Dequeue();

            if (extraFrames.Count > 0)
            {
                currentExtraFrame = extraFrames.Dequeue();
            }
            else
            {
                currentExtraFrame = default;
                if (!reportedMismatch)
                {
                    reportedMismatch = true;
                    Plugin.Log.LogError("A fila de inputs dos jogadores 5-8 ficou menor que a vanilla; os inputs deles serão perdidos.");
                }
            }

            // Host.Update calcula o atraso do buffer só com p1..p4. Embutir em p1 o maior pedido dos jogadores
            // 5..8 faz a conta considerá-los; o campo não entra na simulação (Player.OverrideInputWithNetworkInput).
            int largestRequest = Math.Max(currentExtraFrame.p1.targetDelayBufferSize, currentExtraFrame.p2.targetDelayBufferSize);
            largestRequest = Math.Max(largestRequest, currentExtraFrame.p3.targetDelayBufferSize);
            largestRequest = Math.Max(largestRequest, currentExtraFrame.p4.targetDelayBufferSize);
            frame.p1.targetDelayBufferSize = (byte)Math.Max(frame.p1.targetDelayBufferSize, largestRequest);

            return frame;
        }

        // Inserido em Host.Update logo depois de aplicar os inputs de p1..p4 e antes de Updater.TickSimulation.
        public static void ApplyCurrentFrame()
        {
            PlayerHandler players = PlayerHandler.Get();
            players.GetPlayer(5)?.OverrideInputWithNetworkInput(currentExtraFrame.p1);
            players.GetPlayer(6)?.OverrideInputWithNetworkInput(currentExtraFrame.p2);
            players.GetPlayer(7)?.OverrideInputWithNetworkInput(currentExtraFrame.p3);
            players.GetPlayer(8)?.OverrideInputWithNetworkInput(currentExtraFrame.p4);
        }

        public static void Assign(ref InputPacketQuad frame, ref InputPacketQuad extraFrame, int playerId, InputPacket input)
        {
            switch (playerId)
            {
                case 1: frame.p1 = input; break;
                case 2: frame.p2 = input; break;
                case 3: frame.p3 = input; break;
                case 4: frame.p4 = input; break;
                case 5: extraFrame.p1 = input; break;
                case 6: extraFrame.p2 = input; break;
                case 7: extraFrame.p3 = input; break;
                case 8: extraFrame.p4 = input; break;
            }
        }
    }
}
