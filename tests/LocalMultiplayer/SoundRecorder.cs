using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace BoplLocalMultiplayer
{
    // Grava em WAV o que o jogo tocaria na caixa de som, com a música e tudo: é como se confere se um som saiu, na hora certa e na
    // altura certa. Quem usa o computador não ouve nada: cada pedaço é apagado depois de guardado.
    internal sealed class SoundRecorder : MonoBehaviour
    {
        private const int QuietFrames = 5;

        private AudioListener gameEar;
        private string file;
        private float[] samples;
        private int channels;
        private int quietFrames;
        private volatile bool listening;
        private volatile bool recording;
        private volatile int filled;

        public static void Begin(string name, float seconds)
        {
            // A Unity só deixa gravar em um objeto que não toca nada, e o ouvido do jogo fica junto dos sons dele.
            AudioListener gameEar = FindObjectOfType<AudioListener>();
            var node = new GameObject("gravador");
            SoundRecorder recorder = node.AddComponent<SoundRecorder>();
            recorder.file = Path.Combine(TestSettings.OutputDir, $"gravacao-{name}.wav");
            recorder.samples = new float[(int)(seconds * AudioSettings.outputSampleRate) * 2];
            recorder.gameEar = gameEar;
            gameEar.enabled = false;
            node.AddComponent<AudioListener>();
        }

        // Na thread do som, a cada pedaço que ele mistura.
        private void OnAudioFilterRead(float[] data, int channelCount)
        {
            channels = channelCount;
            if (recording)
            {
                int count = Math.Min(data.Length, samples.Length - filled);
                Array.Copy(data, 0, samples, filled, count);
                filled += count;
            }

            Array.Clear(data, 0, data.Length);
            listening = true;
        }

        private void Update()
        {
            if (listening && !recording)
            {
                // Mudo, o jogo nem mistura os sons. Só agora, que nada mais passa daqui, dá para ligar o volume.
                AudioListener.volume = 1f;
                recording = true;
            }

            if (filled < samples.Length)
            {
                return;
            }

            AudioListener.volume = 0f;
            if (++quietFrames < QuietFrames)
            {
                return;
            }

            SoundDump.WriteWave(file, samples, AudioSettings.outputSampleRate, channels, 1f);
            HarnessPlugin.Log.LogInfo($"[teste] gravei {Path.GetFileName(file)}: {channels} canais, pico {samples.Max(Math.Abs):F3}.");
            DestroyImmediate(gameObject);
            gameEar.enabled = true;
        }
    }
}
