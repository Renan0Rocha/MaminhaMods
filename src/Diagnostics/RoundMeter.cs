using System;
using System.Globalization;
using BoplMorePlayers.Network;

namespace BoplMorePlayers.Diagnostics
{
    // O que uma pessoa sente da rede em uma rodada: quantas vezes a tela parou esperando comandos, e quanto os dela demoram a valer.
    internal sealed class RoundMeter
    {
        private const double StepSeconds = 1.0 / 60.0;

        // Uma parada mais curta que isto, quase ninguém nota.
        private const double NoticeableSeconds = 0.05;

        private double currentStall;
        private double delaySteps;

        public int Frames { get; private set; }
        public double Seconds { get; private set; }
        public int Stalls { get; private set; }
        public int LongStalls { get; private set; }
        public double StalledSeconds { get; private set; }
        public double WorstStall { get; private set; }
        public double DelaySeconds => Frames == 0 ? 0 : delaySteps / Frames * StepSeconds;

        // Ida e volta até o central ou, sem central, até o jogador mais distante.
        public double RoundTrip { get; set; }

        // Um quadro da tela. stalled: estava na hora de a simulação andar, e faltou o comando de alguém.
        public void Add(double seconds, bool stalled, int delay)
        {
            Frames++;
            Seconds += seconds;
            delaySteps += delay;
            if (!stalled)
            {
                currentStall = 0;
                return;
            }

            double before = currentStall;
            currentStall += seconds;
            StalledSeconds += seconds;
            WorstStall = Math.Max(WorstStall, currentStall);
            Stalls += before == 0 ? 1 : 0;
            LongStalls += before < NoticeableSeconds && currentStall >= NoticeableSeconds ? 1 : 0;
        }

        public void Write(PacketWriter writer)
        {
            writer.WriteUInt32((uint)Frames);
            writer.WriteUInt32(Milliseconds(Seconds));
            writer.WriteUInt32((uint)Stalls);
            writer.WriteUInt32((uint)LongStalls);
            writer.WriteUInt32(Milliseconds(StalledSeconds));
            writer.WriteUInt32(Milliseconds(WorstStall));
            writer.WriteUInt32(Milliseconds(DelaySeconds));
            writer.WriteUInt32(Milliseconds(RoundTrip));
        }

        public static RoundMeter Read(PacketReader reader)
        {
            var meter = new RoundMeter
            {
                Frames = (int)reader.ReadUInt32(),
                Seconds = reader.ReadUInt32() / 1000.0,
                Stalls = (int)reader.ReadUInt32(),
                LongStalls = (int)reader.ReadUInt32(),
                StalledSeconds = reader.ReadUInt32() / 1000.0,
                WorstStall = reader.ReadUInt32() / 1000.0
            };
            meter.delaySteps = reader.ReadUInt32() / 1000.0 / StepSeconds * meter.Frames;
            meter.RoundTrip = reader.ReadUInt32() / 1000.0;
            return meter;
        }

        public override string ToString()
        {
            double fps = Seconds <= 0 ? 0 : Frames / Seconds;
            return string.Format(CultureInfo.InvariantCulture,
                "{0:F0} s a {1:F0} quadros/s; parou {2} vezes ({3} de {4:F0} ms ou mais), {5:F0} ms ao todo, a maior de {6:F0} ms; " +
                "comandos valem em {7:F0} ms; ida e volta {8:F0} ms",
                Seconds, fps, Stalls, LongStalls, NoticeableSeconds * 1000, StalledSeconds * 1000, WorstStall * 1000, DelaySeconds * 1000, RoundTrip * 1000);
        }

        private static uint Milliseconds(double seconds) => (uint)Math.Round(Math.Max(0, seconds) * 1000);
    }
}
