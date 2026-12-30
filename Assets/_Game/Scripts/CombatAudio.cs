using UnityEngine;

namespace TowerTrials
{
    public enum CombatSound { Swing, Hit, Power, Collapse, Failure, Surge }

    // Short original synthesized cues; no downloads, network access or external samples.
    public sealed class CombatAudio : MonoBehaviour
    {
        private AudioSource source;
        private readonly AudioClip[] clips = new AudioClip[(int)CombatSound.Surge + 1];
        public void Configure(float volume)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = volume;
            for (int i = 0; i < clips.Length; i++) clips[i] = Create((CombatSound)i);
        }

        public void Play(CombatSound sound)
        { if (GamePreferences.Sound && source != null && clips[(int)sound] != null) source.PlayOneShot(clips[(int)sound]); }

        private static AudioClip Create(CombatSound sound)
        {
            const int sampleRate = 22050;
            float duration = sound == CombatSound.Collapse ? 0.55f : sound == CombatSound.Power ? 0.33f : 0.19f;
            var samples = new float[Mathf.CeilToInt(sampleRate * duration)];
            uint noiseState = 7321;
            float filtered = 0, low = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / sampleRate, t = time / duration;
                noiseState = noiseState * 1664525u + 1013904223u;
                float noise = (noiseState & 65535) / 32768f - 1;
                filtered = Mathf.Lerp(filtered, noise, 0.12f);
                low = Mathf.Lerp(low, filtered, 0.044f);
                float value;
                switch (sound)
                {
                    case CombatSound.Swing:
                    case CombatSound.Surge:
                        float sweep = Mathf.Sin(Mathf.PI * t);
                        value = (filtered - low) * 1.6f * sweep + (noise - filtered) * 0.2f * sweep;
                        if (sound == CombatSound.Surge)
                            value += Mathf.Sin(2 * Mathf.PI * time * (210 + 310 * t)) * 0.22f * sweep;
                        break;
                    case CombatSound.Hit:
                        // Short metallic transient over a falling low-frequency thump.
                        float phase = 2 * Mathf.PI * (86 * time + 3.1f * (1 - Mathf.Exp(-62 * time)));
                        value = Mathf.Sin(phase) * 0.63f + noise * 0.34f * Mathf.Exp(-84 * time)
                            + Mathf.Sin(time * 1253 * Mathf.PI * 2) * 0.14f;
                        break;
                    case CombatSound.Power: value = Mathf.Sin(time * 1046.5f * Mathf.PI * 2) * 0.23f + Mathf.Sin(time * 1568 * Mathf.PI * 2) * 0.12f; break;
                    case CombatSound.Collapse: value = filtered * 0.7f + Mathf.Sin(time * 65 * Mathf.PI * 2) * 0.22f; break;
                    default:
                        value = filtered * 1.2f + Mathf.Sin(time * (355 - 116 * t) * Mathf.PI * 2) * 0.32f
                            + Mathf.Sin(time * 1683 * Mathf.PI * 2) * 0.19f;
                        break;
                }
                float attack = sound == CombatSound.Hit ? 0.0015f : 0.008f;
                float envelope = Mathf.Min(1, time / attack) * Mathf.Pow(1 - t,
                    sound == CombatSound.Swing || sound == CombatSound.Surge ? 1 : 2.8f);
                samples[i] = value * envelope;
            }
            var clip = AudioClip.Create("Synth_" + sound, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in clips)
                if (clip != null) { if (Application.isPlaying) Destroy(clip); else DestroyImmediate(clip); }
        }
    }
}
