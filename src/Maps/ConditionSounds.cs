using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Toca os sons de uma condição. A conta é feita fora da thread do jogo, para a fase não engasgar ao abrir.
    internal sealed class ConditionSounds : MonoBehaviour
    {
        private Task<SoundMix[]> mixing;
        private AudioClip[] clips;
        private AudioSource source;
        private bool paused;
        private bool failed;

        public static ConditionSounds Create(GameObject node, params Func<SoundMix>[] recipes)
        {
            ConditionSounds sounds = node.AddComponent<ConditionSounds>();
            sounds.source = node.AddComponent<AudioSource>();
            sounds.source.playOnAwake = false;
            sounds.mixing = Task.Run(() => recipes.Select(recipe => recipe()).ToArray());
            return sounds;
        }

        // Falso enquanto o som não ficou pronto. gain foi medido contra os sons do mod.
        public bool Play(int index, float gain)
        {
            if (!AreReady())
            {
                return false;
            }

            AudioManager audio = AudioManager.Get();
            source.PlayOneShot(clips[index], audio.currentMasterVolume * audio.sfxVolume * gain);
            return true;
        }

        private bool AreReady()
        {
            if (clips != null || failed || !mixing.IsCompleted)
            {
                return clips != null;
            }

            try
            {
                var made = new List<AudioClip>();
                foreach (SoundMix mix in mixing.GetAwaiter().GetResult())
                {
                    AudioClip clip = AudioClip.Create("condição", mix.Left.Length, 2, SoundMix.Rate, false);
                    clip.SetData(mix.Interleave(), 0);
                    made.Add(clip);
                }

                clips = made.ToArray();
                Plugin.Log.LogInfo($"Sons da condição prontos {Time.timeSinceLevelLoad:0.00} s depois de a fase abrir.");
            }
            catch (Exception exception)
            {
                failed = true;
                Plugin.Log.LogError($"A condição da rodada ficou sem som: {exception}");
            }

            return clips != null;
        }

        // Com o tempo parado ou o jogo em pausa, o som espera, para não chegar antes do que ele acompanha.
        private void Update()
        {
            bool freeze = GameSessionHandler.GameIsPaused || (GameTime.IsTimeStopped() && !GameSessionHandler.HasGameEnded());
            if (freeze == paused)
            {
                return;
            }

            paused = freeze;
            if (paused)
            {
                source.Pause();
            }
            else
            {
                source.UnPause();
            }
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in clips ?? new AudioClip[0])
            {
                Destroy(clip);
            }
        }
    }
}
