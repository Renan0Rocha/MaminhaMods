using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Toca os sons da tempestade (StormSound): um aviso e um impacto por vez, para oito raios juntos não ficarem oito vezes mais altos.
    internal sealed class StormSounds
    {
        // Em quanto tempo o aviso some quando quem estava na mira desce.
        private const float FadeSeconds = 0.3f;

        // Quanto o aviso pode se afastar da contagem antes de ser posto de novo no lugar. Bem no fim dele, não vale mais a pena.
        private const float Slack = 0.16f;

        // Montados uma vez só, para todas as rodadas.
        private static Task<SoundMix[]> mixing;
        private static AudioClip[] clips;
        private static bool failed;

        private AudioSource warning;
        private AudioSource hit;
        private float warningGain;
        private float hitGain;
        private float fade;
        private bool paused;

        // Chamado a cada quadro. closest: a contagem de quem está mais perto de levar um raio, ou nulo se ninguém está na mira.
        public void Update(Transform parent, StormClock closest, bool strike, bool lethal, bool finished)
        {
            if (!Prepare())
            {
                return;
            }

            if (warning == null)
            {
                var node = new GameObject("sons da tempestade");
                node.transform.SetParent(parent, false);
                warning = Add(node);
                hit = Add(node);
            }

            // Com o tempo parado ou o jogo em pausa, o som espera junto.
            bool freeze = !finished && (GameTime.IsTimeStopped() || GameSessionHandler.GameIsPaused);
            if (freeze != paused)
            {
                paused = freeze;
                Pause(warning);
                Pause(hit);
            }

            AudioManager audio = AudioManager.Get();
            float volume = audio.currentMasterVolume * audio.sfxVolume;
            if (strike)
            {
                StormSound sound = lethal ? StormSound.Deadly : StormSound.Bolt;
                hitGain = sound.Volume;
                hit.clip = Clip(sound);
                hit.Play();
            }

            if (!freeze)
            {
                Follow(closest);
            }

            hit.volume = volume * hitGain;
            warning.volume = volume * warningGain * fade;
        }

        // O aviso anda junto com a contagem: quem desce e volta a subir o ouve do ponto em que ela parou.
        private void Follow(StormClock closest)
        {
            if (closest == null)
            {
                fade = Mathf.MoveTowards(fade, 0f, Time.deltaTime / FadeSeconds);
                if (fade <= 0f)
                {
                    warning.Stop();
                }

                return;
            }

            StormSound sound = closest.Sparks ? StormSound.Charge : StormSound.Gather;
            float left = closest.TicksLeft / (float)StormClock.Second - (closest.Sparks ? 0f : StormMix.WarningSeconds);
            float place = StormMix.WarningSeconds - left;
            bool follows = warning.isPlaying && warning.clip == Clip(sound) && Mathf.Abs(warning.time - place) < Slack;
            if (!follows && left > Slack)
            {
                warning.clip = Clip(sound);
                warning.time = Mathf.Max(0f, place);
                warning.Play();
            }

            // O que vem antes do raio que mata pesa um pouco mais.
            warningGain = sound.Volume * (closest.NextIsLethal ? 1.18f : 1f);
            fade = 1f;
        }

        private void Pause(AudioSource source)
        {
            if (paused)
            {
                source.Pause();
            }
            else
            {
                source.UnPause();
            }
        }

        private static AudioSource Add(GameObject node)
        {
            AudioSource source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        private static AudioClip Clip(StormSound sound) => clips[Array.IndexOf(StormSound.All, sound)];

        // Na primeira vez, lê os sons do jogo, o que só pode ser feito na thread dele, e começa a misturar fora dela. Depois, quando a
        // mistura acaba, guarda os sons. Devolve se eles já podem tocar.
        public static bool Prepare()
        {
            if (clips != null || failed || AudioManager.instance == null || (mixing != null && !mixing.IsCompleted))
            {
                return clips != null;
            }

            try
            {
                if (mixing == null)
                {
                    Dictionary<string, Recording> game = SoundClips.Read(StormMix.Ingredients);
                    mixing = Task.Run(() => Mix(game));
                    return false;
                }

                clips = mixing.GetAwaiter().GetResult().Select((mix, i) => SoundClips.Create(StormSound.All[i].Name, mix)).ToArray();
                mixing = null;
            }
            catch (Exception exception)
            {
                failed = true;
                Plugin.Log.LogError($"A tempestade ficou sem os sons: {exception}");
            }

            return clips != null;
        }

        private static SoundMix[] Mix(Dictionary<string, Recording> game)
        {
            var watch = Stopwatch.StartNew();
            SoundMix[] mixes = StormSound.All.Select(sound => sound.Mix(name => game[name])).ToArray();
            Plugin.Log.LogInfo($"Sons da tempestade montados em {watch.ElapsedMilliseconds} ms.");
            return mixes;
        }
    }
}
