using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Toca os sons da lava (LavaSound). Eles entram na lista de sons do jogo: assim, o volume das opções vale para eles também.
    internal static class LavaSounds
    {
        private static Task<(SoundMix[] Mixes, long Milliseconds)> mixing;
        private static bool ready;

        // Chamado quando a lava abre, e só trabalha na primeira vez. Ler os sons do jogo só pode ser aqui, na thread dele; a mistura
        // é feita fora dela e acaba antes de alguém ter tempo de cair.
        public static void Prepare()
        {
            if (ready || mixing != null)
            {
                return;
            }

            Sound[] sounds = AudioManager.Get().sounds;
            Dictionary<string, Recording> game = LavaMix.Ingredients.ToDictionary(name => name, name => Read(sounds.First(sound => sound.name == name).clip));
            mixing = Task.Run(() =>
            {
                var watch = Stopwatch.StartNew();
                SoundMix[] mixes = LavaSound.All.Select(sound => sound.Mix(name => game[name])).ToArray();
                return (mixes, watch.ElapsedMilliseconds);
            });
        }

        // Enquanto não estão, ou se algo falhou, quem cai faz o som da água e o gêiser fica mudo.
        public static bool AreReady()
        {
            if (mixing == null || !mixing.IsCompleted)
            {
                return ready;
            }

            var done = mixing;
            mixing = null;
            try
            {
                (SoundMix[] mixes, long milliseconds) = done.GetAwaiter().GetResult();
                Install(AudioManager.Get(), mixes);
                ready = true;
                Plugin.Log.LogInfo($"Sons da lava montados em {milliseconds} ms.");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"O mapa de lava ficou sem os sons: {exception}");
            }

            return ready;
        }

        public static InterruptableAudio Play(LavaSound sound)
        {
            return AreReady() ? AudioManager.Get().PlayInterruptable(sound.Name) : default;
        }

        public static void Stop(InterruptableAudio playing)
        {
            if (playing.source != null)
            {
                playing.source.Stop();
            }
        }

        private static Recording Read(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            return clip.GetData(samples, 0)
                ? new Recording(samples, clip.channels, clip.frequency)
                : throw new InvalidOperationException($"O som {clip.name} do jogo não pôde ser lido.");
        }

        // O mesmo que AudioManager.Awake faz com os do jogo.
        private static void Install(AudioManager audio, SoundMix[] mixes)
        {
            Sound[] added = LavaSound.All.Select((sound, i) =>
            {
                AudioClip clip = AudioClip.Create(sound.Name, mixes[i].Left.Length, 2, SoundMix.Rate, false);
                clip.SetData(mixes[i].Interleave(), 0);

                // Como o AudioManager, fica de uma fase para a outra.
                clip.hideFlags = HideFlags.HideAndDontSave;
                AudioSource source = audio.gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.volume = sound.Volume * audio.currentMasterVolume * audio.sfxVolume;
                return new Sound { name = sound.Name, clip = clip, volume = sound.Volume, pitch = 1f, source = source };
            }).ToArray();

            // As três listas andam juntas: o jogo usa em todas o lugar do som na primeira.
            audio.sounds = audio.sounds.Concat(added).ToArray();
            Array.Resize(ref audio.timesSoundPlayed, audio.sounds.Length);
            Array.Resize(ref audio.isSoundLooping, audio.sounds.Length);
        }
    }
}
