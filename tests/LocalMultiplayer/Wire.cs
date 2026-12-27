using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace BoplLocalMultiplayer
{
    internal enum WireKind : byte
    {
        Game = 0,
        Lobby = 1
    }

    // UDP em 127.0.0.1: a cópia i escuta em Port + i. Cada pacote leva a hora em que saiu; latência, variação e perda são
    // aplicadas na chegada, a partir dessa hora. A internet de cada um pode ser diferente: o caminho entre dois jogadores
    // soma o de um com o do outro.
    internal static class Wire
    {
        private struct Delayed
        {
            public double At;
            public int Source;
            public byte[] Data;
        }

        private const byte Magic = 0x5A;
        private const int TimeOffset = 4;
        private const int HeaderSize = TimeOffset + sizeof(long);
        private const int IgnoreConnectionReset = -1744830452;

        private static readonly double counterFrequency = CounterFrequency();
        private static readonly System.Random random = new System.Random(unchecked(TestSettings.Index * 7919 + 17));

        // Separado do sorteio de cada pacote: os engasgos caem nos mesmos instantes em qualquer versão do mod.
        private static readonly System.Random hiccups = new System.Random(unchecked(TestSettings.Index * 104729 + TestSettings.Seed * 7717 + 3));
        private static readonly List<Delayed> delayed = new List<Delayed>();
        private static readonly Queue<Delayed> delayedLobby = new Queue<Delayed>();
        private static readonly Dictionary<int, double> lastReliableAt = new Dictionary<int, double>();
        private static readonly byte[] receiveBuffer = new byte[65536];
        private static Socket socket;
        private static double hiccupStart = double.MaxValue;
        private static double hiccupEnd;
        private static double outageStart = double.MaxValue;
        private static double outageEnd;

        public static long GamePacketsSent { get; private set; }
        public static long GamePacketsReceived { get; private set; }
        public static long GameBytesSent { get; private set; }

        // O relógio do Windows que todas as cópias compartilham; o Stopwatch do Mono conta a partir de cada processo.
        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceCounter(out long value);

        [DllImport("kernel32.dll")]
        private static extern bool QueryPerformanceFrequency(out long value);

        public static void Open()
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
            {
                Blocking = false,
                ReceiveBufferSize = 8 << 20,
                SendBufferSize = 8 << 20
            };

            try
            {
                socket.IOControl(IgnoreConnectionReset, new byte[] { 0, 0, 0, 0 }, null);
            }
            catch (Exception)
            {
                // Só evita o erro 10054 quando a outra cópia fechou; Receive também o trata.
            }

            socket.Bind(new IPEndPoint(IPAddress.Loopback, TestSettings.Port + TestSettings.Index));
            if (TestSettings.HiccupMs > 0)
            {
                ScheduleHiccup(NowMs());
            }
        }

        // A internet desta cópia cai agora. O que ela mandaria ou receberia se perde; só as mensagens que a Steam repete até chegar
        // esperam a volta, se ela não demorar mais do que a conexão aguenta.
        public static void StartOutage(double seconds)
        {
            outageStart = NowMs();
            outageEnd = outageStart + seconds * 1000.0;
        }

        private static bool SurvivesOutage(ref double at, bool reliable)
        {
            if (at < outageStart || at >= outageEnd)
            {
                return true;
            }

            at = outageEnd;
            return reliable && outageEnd - outageStart < FakeSteam.ConnectionTimeoutSeconds * 1000.0;
        }

        public static double NowMs()
        {
            QueryPerformanceCounter(out long counter);
            return counter * 1000.0 / counterFrequency;
        }

        public static void Send(int target, WireKind kind, bool reliable, byte[] data, int size)
        {
            double leavesAt = HeldByHiccup(NowMs());
            if (!SurvivesOutage(ref leavesAt, reliable))
            {
                return;
            }

            var packet = new byte[HeaderSize + size];
            packet[0] = Magic;
            packet[1] = (byte)kind;
            packet[2] = (byte)TestSettings.Index;
            packet[3] = (byte)(reliable ? 1 : 0);
            Buffer.BlockCopy(BitConverter.GetBytes(leavesAt), 0, packet, TimeOffset, sizeof(double));
            Buffer.BlockCopy(data, 0, packet, HeaderSize, size);
            if (kind == WireKind.Game)
            {
                GamePacketsSent++;
                GameBytesSent += size;
            }

            try
            {
                socket.SendTo(packet, new IPEndPoint(IPAddress.Loopback, TestSettings.Port + target));
            }
            catch (SocketException)
            {
                // A outra cópia pode já ter fechado.
            }
        }

        public static void Pump(Action<int, byte[]> onGame, Action<int, byte[]> onLobby)
        {
            while (socket.Available > 0)
            {
                EndPoint from = new IPEndPoint(IPAddress.Loopback, 0);
                int size;
                try
                {
                    size = socket.ReceiveFrom(receiveBuffer, ref from);
                }
                catch (SocketException)
                {
                    continue;
                }

                if (size < HeaderSize || receiveBuffer[0] != Magic)
                {
                    continue;
                }

                var data = new byte[size - HeaderSize];
                Buffer.BlockCopy(receiveBuffer, HeaderSize, data, 0, data.Length);
                int source = receiveBuffer[2];
                double sentAt = BitConverter.ToDouble(receiveBuffer, TimeOffset);
                if (receiveBuffer[1] == (byte)WireKind.Lobby)
                {
                    double arrivesAt = sentAt + TestSettings.LobbyDelayMs;
                    if (SurvivesOutage(ref arrivesAt, reliable: true))
                    {
                        delayedLobby.Enqueue(new Delayed { At = arrivesAt, Source = source, Data = data });
                    }

                    continue;
                }

                Schedule(source, sentAt, data, receiveBuffer[3] == 1);
            }

            double now = NowMs();
            while (delayedLobby.Count > 0 && delayedLobby.Peek().At <= now)
            {
                Delayed item = delayedLobby.Dequeue();
                FakeSteam.HeardFrom(item.Source);
                onLobby(item.Source, item.Data);
            }

            // Tratar um pacote pode fazer o jogo ler a rede de novo, daqui mesmo; por isso cada um sai da lista antes.
            while (TryTakeArrived(now, out Delayed arrived))
            {
                GamePacketsReceived++;
                FakeSteam.HeardFrom(arrived.Source);
                onGame(arrived.Source, arrived.Data);
            }
        }

        private static bool TryTakeArrived(double now, out Delayed arrived)
        {
            int first = -1;
            for (int i = 0; i < delayed.Count; i++)
            {
                if (delayed[i].At <= now && (first < 0 || delayed[i].At < delayed[first].At))
                {
                    first = i;
                }
            }

            if (first < 0)
            {
                arrived = default;
                return false;
            }

            arrived = delayed[first];
            delayed.RemoveAt(first);
            return true;
        }

        private static void Schedule(int source, double sentAt, byte[] data, bool reliable)
        {
            if (!reliable && TestSettings.LossPercent > 0 && random.NextDouble() * 100 < TestSettings.LossPercent)
            {
                return;
            }

            double latency = TestSettings.LatencyMs + At(TestSettings.Latencies, source) + At(TestSettings.Latencies, TestSettings.Index);
            double jitter = TestSettings.JitterMs + At(TestSettings.Jitters, source) + At(TestSettings.Jitters, TestSettings.Index);
            double at = HeldByHiccup(sentAt + latency + random.NextDouble() * jitter);
            if (!SurvivesOutage(ref at, reliable))
            {
                return;
            }

            if (reliable)
            {
                if (lastReliableAt.TryGetValue(source, out double last) && last > at)
                {
                    at = last;
                }

                lastReliableAt[source] = at;
            }

            delayed.Add(new Delayed { At = at, Source = source, Data = data });
        }

        // Engasgo de Wi-Fi nesta cópia: o que ela mandaria ou receberia durante a janela sai todo junto no fim dela.
        private static double HeldByHiccup(double at)
        {
            if (TestSettings.HiccupMs <= 0)
            {
                return at;
            }

            while (at >= hiccupEnd && NowMs() >= hiccupEnd)
            {
                ScheduleHiccup(hiccupEnd);
            }

            return at >= hiccupStart && at < hiccupEnd ? hiccupEnd : at;
        }

        private static void ScheduleHiccup(double after)
        {
            // Intervalo exponencial: engasgos não vêm com hora marcada.
            hiccupStart = after - Math.Log(1.0 - hiccups.NextDouble()) * TestSettings.HiccupEverySeconds * 1000.0;
            hiccupEnd = hiccupStart + TestSettings.HiccupMs;
        }

        private static double At(int[] values, int index) => index < values.Length ? values[index] : 0;

        private static double CounterFrequency()
        {
            QueryPerformanceFrequency(out long frequency);
            return frequency;
        }
    }
}
