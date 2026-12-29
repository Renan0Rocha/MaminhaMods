using System;
using System.IO;
using UnityEngine;

namespace BoplMorePlayers.Maps
{
    // Os WAVs vão dentro da DLL. A atualização automática e o Thunderstore distribuem o mesmo áudio.
    internal static class StormSamples
    {
        public const int Rate = 24000;

        // Formato dos quatro efeitos do mod: PCM mono de 16 bits, cabeçalho WAV de 44 bytes.
        public static float[] Read(string name)
        {
            using var stream = typeof(StormSamples).Assembly.GetManifestResourceStream("Thunder." + name + ".wav")
                ?? throw new InvalidDataException(name);
            using var reader = new BinaryReader(stream);
            stream.Position = 20;
            if (reader.ReadInt16() != 1 || reader.ReadInt16() != 1 || reader.ReadInt32() != Rate)
                throw new InvalidDataException(name);
            stream.Position = 34;
            if (reader.ReadInt16() != 16 || reader.ReadUInt32() != 0x61746164 || reader.ReadInt32() != stream.Length - 44)
                throw new InvalidDataException(name);
            float[] samples = new float[(stream.Length - 44) / 2];
            for (int i = 0; i < samples.Length; i++) samples[i] = reader.ReadInt16() / 32768f;
            return samples;
        }
    }

    internal sealed class StormSounds
    {
        private AudioSource buildup;
        private AudioSource hit;
        private AudioClip rumble, charge, snap, crash;
        private bool paused;
        private bool failed;
        private float hitGain;

        private static AudioClip Clip(string name)
        {
            float[] samples = StormSamples.Read(name);
            var clip = AudioClip.Create(name, samples.Length, 1, StormSamples.Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void Prepare(Transform parent)
        {
            var node = new GameObject("sons da tempestade");
            node.transform.SetParent(parent, false);
            buildup = node.AddComponent<AudioSource>();
            hit = node.AddComponent<AudioSource>();
            buildup.playOnAwake = hit.playOnAwake = false;
            rumble = Clip("Rumble");
            charge = Clip("Charge");
            snap = Clip("Snap");
            crash = Clip("Crash");
        }

        // Um aviso e um impacto por vez. Oito nuvens simultâneas não multiplicam o volume por oito.
        public void Update(Transform parent, StormClock closest, bool strike, bool lethal, bool finished)
        {
            if (failed || (buildup == null && closest == null && !strike)) return;
            if (buildup == null)
            {
                try { Prepare(parent); }
                catch (Exception e)
                {
                    failed = true;
                    Plugin.Log.LogWarning($"Som da tempestade indisponível: {e.Message}");
                    return;
                }
            }
            var audio = AudioManager.Get();
            float volume = audio.currentMasterVolume * audio.sfxVolume;
            bool freeze = !finished && (GameTime.IsTimeStopped() || GameSessionHandler.GameIsPaused);
            if (freeze != paused)
            {
                paused = freeze;
                if (paused) { buildup.Pause(); hit.Pause(); }
                else { buildup.UnPause(); hit.UnPause(); }
            }
            if (strike)
            {
                hitGain = lethal ? .61f : .48f;
                hit.clip = lethal ? crash : snap;
                hit.volume = volume * hitGain;
                hit.Play();
            }
            hit.volume = volume * hitGain;
            if (closest == null)
            {
                if (buildup.clip != null)
                {
                    buildup.Stop();
                    buildup.clip = null;
                }
                return;
            }
            if (freeze) return;

            // Ao descer, a exposição pausa. Ao voltar, o som retoma no ponto correspondente da contagem.
            bool charging = closest.Sparks;
            var clip = charging ? charge : rumble;
            int ticks = (charging ? 2 : 4) * StormClock.Second - closest.TicksLeft;
            float offset = ticks / (float)StormClock.Second;
            buildup.volume = volume * (charging ? .31f : .14f) * (closest.NextIsLethal ? 1.18f : 1f);
            if (buildup.clip != clip || !buildup.isPlaying || Mathf.Abs(buildup.time - offset) > .16f)
            {
                buildup.clip = clip;
                buildup.time = offset;
                buildup.Play();
            }
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(rumble);
            UnityEngine.Object.Destroy(charge);
            UnityEngine.Object.Destroy(snap);
            UnityEngine.Object.Destroy(crash);
        }
    }
}
