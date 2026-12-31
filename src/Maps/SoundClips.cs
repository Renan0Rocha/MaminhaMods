using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // A ponte entre as receitas (SoundMix) e a Unity: os sons do jogo entram como ingredientes, e a mistura sai como um som que dá para
    // tocar. Só pode ser usada na thread do jogo.
    internal static class SoundClips
    {
        // Os sons do jogo, pelo nome que ele dá a cada um.
        public static Dictionary<string, Recording> Read(IEnumerable<string> names)
        {
            Sound[] sounds = AudioManager.Get().sounds;
            return names.ToDictionary(name => name, name => Read(sounds.First(sound => sound.name == name).clip));
        }

        // Fica de uma fase para a outra, como os do jogo.
        public static AudioClip Create(string name, SoundMix mix)
        {
            AudioClip clip = AudioClip.Create(name, mix.Left.Length, 2, SoundMix.Rate, false);
            clip.SetData(mix.Interleave(), 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return clip;
        }

        private static Recording Read(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            return clip.GetData(samples, 0)
                ? new Recording(samples, clip.channels, clip.frequency)
                : throw new InvalidOperationException($"O som {clip.name} do jogo não pôde ser lido.");
        }
    }
}
