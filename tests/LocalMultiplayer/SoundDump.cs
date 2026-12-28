using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Os sons que o jogo tem carregados, em números e em WAV: é como se compara o volume, a duração e o timbre de um som novo com
    // os de lá sem depender de ninguém ouvindo.
    internal static class SoundDump
    {
        private const float LoudWindowSeconds = 0.05f;

        public static void WriteTable()
        {
            var lines = new List<string> { "som\tclipe\tvolume\ttom\trepete\tsegundos\thz\tcanais\tcarga\tpico\tforte\tmedio" };
            foreach (Sound sound in AudioManager.Get().sounds)
            {
                AudioClip clip = sound.clip;
                if (clip == null)
                {
                    lines.Add($"{sound.name}\t-");
                    continue;
                }

                float[] samples = Read(clip);
                lines.Add(string.Join("\t", sound.name, clip.name, N(sound.volume), N(sound.pitch), sound.loop, N(clip.length), clip.frequency, clip.channels,
                    clip.loadType, samples == null ? "-\t-\t-" : Measure(samples, clip.frequency * clip.channels)));
            }

            // Os que tocam sozinhos quando um objeto do jogo aparece.
            lines.Add("\nobjeto\tsom\tinterrompe");
            lines.AddRange(Resources.FindObjectsOfTypeAll<PlaySound>()
                .Select(part => $"{part.transform.root.name}/{part.name}\t{part.soundName}\t{part.playWithInterrupts}")
                .Distinct()
                .OrderBy(line => line, StringComparer.Ordinal));
            File.WriteAllLines(Path.Combine(TestSettings.OutputDir, $"sons-{TestSettings.Index}.tsv"), lines, Encoding.UTF8);
        }

        public static void Save(string name)
        {
            foreach (Sound sound in AudioManager.Get().sounds.Where(sound => sound.clip != null && (name == "todos" || sound.name == name)))
            {
                float[] samples = Read(sound.clip);
                if (samples != null)
                {
                    WriteWave(Path.Combine(TestSettings.OutputDir, $"som-{sound.name}.wav"), samples, sound.clip.frequency, sound.clip.channels, sound.volume);
                }
            }
        }

        // Quantas vezes cada som já tocou desde que o jogo abriu e, se ainda toca, em que segundo dele está.
        public static void WritePlayed(string name)
        {
            AudioManager audio = AudioManager.Get();
            IEnumerable<string> lines = audio.sounds
                .Select((sound, i) => (sound, times: audio.timesSoundPlayed[i]))
                .Where(played => played.times > 0)
                .Select(played => $"{played.sound.name}\t{played.times}\t{(played.sound.source.isPlaying ? N(played.sound.source.time) : "-")}");
            File.WriteAllLines(Path.Combine(TestSettings.OutputDir, $"tocados-{name}.tsv"), lines.Prepend("som\tvezes\tsegundo"), Encoding.UTF8);
        }

        // Nulo quando o clipe fica comprimido na memória: aí a Unity não entrega as amostras.
        private static float[] Read(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            return clip.LoadAudioData() && clip.GetData(samples, 0) ? samples : null;
        }

        // Pico, a média do trecho mais forte e a média do som inteiro, sem o volume que o jogo dá a ele.
        private static string Measure(float[] samples, int perSecond)
        {
            int window = Math.Max(1, (int)(perSecond * LoudWindowSeconds));
            float peak = 0f;
            double all = 0.0;
            double loudest = 0.0;
            double sum = 0.0;
            for (int i = 0; i < samples.Length; i++)
            {
                double square = samples[i] * samples[i];
                peak = Math.Max(peak, Math.Abs(samples[i]));
                all += square;
                sum += square - (i >= window ? samples[i - window] * samples[i - window] : 0.0);
                loudest = Math.Max(loudest, sum);
            }

            return $"{N(peak)}\t{N(Math.Sqrt(loudest / window))}\t{N(Math.Sqrt(all / Math.Max(1, samples.Length)))}";
        }

        // PCM de 16 bits, já com o volume que o jogo dá ao som.
        internal static void WriteWave(string path, float[] samples, int frequency, int channels, float volume)
        {
            using var file = new BinaryWriter(File.Create(path));
            file.Write(Encoding.ASCII.GetBytes("RIFF"));
            file.Write(36 + samples.Length * 2);
            file.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            file.Write(16);
            file.Write((short)1);
            file.Write((short)channels);
            file.Write(frequency);
            file.Write(frequency * channels * 2);
            file.Write((short)(channels * 2));
            file.Write((short)16);
            file.Write(Encoding.ASCII.GetBytes("data"));
            file.Write(samples.Length * 2);
            foreach (float sample in samples)
            {
                file.Write((short)(Math.Max(-1f, Math.Min(1f, sample * volume)) * short.MaxValue));
            }
        }

        private static string N(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
