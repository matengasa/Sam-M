using System;
using System.Collections.Generic;
using UnityEngine;

namespace FerryRush
{
    // The static gain layer: every source multiplies its base volume by Music or Sfx. Mixer
    // authoring needs the Editor UI, so this stands in until a mixer with MusicVol/SFXVol exists.
    public static class AudioGain
    {
        const string MusicKey = "ferryrush.musicVol", SfxKey = "ferryrush.sfxVol";
        static float s_Music = -1f, s_Sfx = -1f;
        public static event Action Changed;

        public static float Music
        {
            get { if (s_Music < 0f) s_Music = PlayerPrefs.GetFloat(MusicKey, 0.8f); return s_Music; }
            set { s_Music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, s_Music); Changed?.Invoke(); }
        }

        public static float Sfx
        {
            get { if (s_Sfx < 0f) s_Sfx = PlayerPrefs.GetFloat(SfxKey, 1f); return s_Sfx; }
            set { s_Sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, s_Sfx); Changed?.Invoke(); }
        }
    }

    // Placeholder sound, synthesized at startup: no assets, no downloads.
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        [Range(0f, 1f)] public float bedVolume = 0.35f;
        [Range(0f, 1f)] public float sfxVolume = 0.7f;
        public float pauseDuckDb = -6f;

        AudioSource m_Bed;
        readonly List<AudioSource> m_Sfx = new();
        int m_Next;
        float m_Duck = 1f;

        public AudioClip Blip, Sting, Lose, Click, Thud, Horn, Vroom, Park, Bed;
        public AudioSource BedSource => m_Bed;
        public IReadOnlyList<AudioSource> SfxSources => m_Sfx;

        const int Rate = 44100;

        void Awake()
        {
            Instance = this;
            Blip = Synth.Make("Blip", 0.09f, (t, d) => Synth.Sine(t, Mathf.Lerp(880f, 1320f, t / d)) * Synth.Decay(t, d, 6f));
            Sting = Synth.Make("Sting", 0.55f, (t, d) => Synth.Triad(t, new[] { 523.25f, 659.25f, 783.99f }, 0.12f, 0.2f));
            Lose = Synth.Make("Lose", 0.6f, (t, d) => Synth.Triad(t, new[] { 392f, 311.13f, 261.63f }, 0.14f, 0.22f));
            Click = Synth.MakeNoise("Click", 0.02f, 0.25f);
            Thud = Synth.Make("Thud", 0.14f, (t, d) => Synth.Sine(t, Mathf.Lerp(150f, 60f, t / d)) * Synth.Decay(t, d, 5f));
            Horn = Synth.Make("Horn", 0.7f, (t, d) =>
                (Synth.SoftSquare(t, 220f) + Synth.SoftSquare(t, 277.18f)) * 0.35f * Mathf.Min(1f, t / 0.06f) * Mathf.Min(1f, (d - t) / 0.15f));
            Vroom = Synth.Make("Vroom", 0.26f, (t, d) => Synth.SoftSquare(t, Mathf.Lerp(90f, 170f, t / d)) * 0.4f * Synth.Decay(t, d, 2f));
            Park = Synth.Make("Park", 0.07f, (t, d) => Synth.Sine(t, Mathf.Lerp(660f, 520f, t / d)) * Synth.Decay(t, d, 5f));
            Bed = Synth.MakeSeaBed("HarborBed", 8f);

            m_Bed = gameObject.AddComponent<AudioSource>();
            m_Bed.clip = Bed;
            m_Bed.loop = true;
            m_Bed.playOnAwake = false;
            m_Bed.spatialBlend = 0f;
            for (int i = 0; i < 8; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                m_Sfx.Add(s);
            }
            AudioGain.Changed += ApplyGain;
            ApplyGain();
            m_Bed.Play();
        }

        void Start()
        {
            GameLoop.Instance.StateChanged += OnState;
        }

        void OnDestroy()
        {
            AudioGain.Changed -= ApplyGain;
            if (GameLoop.Instance) GameLoop.Instance.StateChanged -= OnState;
        }

        void OnState(RunState s)
        {
            m_Duck = s == RunState.Paused ? Mathf.Pow(10f, pauseDuckDb / 20f) : 1f;
            ApplyGain();
        }

        // Effective volumes: base x gain layer (x pause duck for the bed).
        public float BedEffective => bedVolume * AudioGain.Music * m_Duck;

        void ApplyGain()
        {
            if (m_Bed) m_Bed.volume = BedEffective;
        }

        public void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0f, float pitch = 1f)
        {
            if (!clip) return;
            var s = m_Sfx[m_Next];
            m_Next = (m_Next + 1) % m_Sfx.Count;
            s.pitch = pitch * (1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter));
            s.volume = sfxVolume * volume * AudioGain.Sfx * m_Duck;
            s.clip = clip;
            s.Play();
        }
    }

    static class Synth
    {
        const int Rate = 44100;

        public static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
        public static float SoftSquare(float t, float f) => (float)Math.Tanh(Mathf.Sin(2f * Mathf.PI * f * t) * 3f);
        public static float Decay(float t, float d, float k) => Mathf.Exp(-k * t / d);

        // Three notes, each `len` long, starting `step` apart.
        public static float Triad(float t, float[] notes, float step, float len)
        {
            float v = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float lt = t - i * step;
                if (lt < 0f || lt > len + 0.15f) continue;
                v += (Sine(lt, notes[i]) * 0.7f + SoftSquare(lt, notes[i]) * 0.15f) * Decay(lt, len + 0.15f, 3f);
            }
            return v * 0.5f;
        }

        public static AudioClip Make(string name, float seconds, Func<float, float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)Rate, seconds);
            Envelope(data);
            return Build(name, data);
        }

        public static AudioClip MakeNoise(string name, float seconds, float gain)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.35f; // gentle low-pass so it clicks rather than hisses
                data[i] = lp * gain * 3f;
            }
            Envelope(data);
            return Build(name, data);
        }

        // Harbor room tone: brown noise with a slow swell (one wave per 4 s) and a soft low hum.
        public static AudioClip MakeSeaBed(string name, float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var rng = new System.Random(11);
            float brown = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.02f, -1f, 1f);
                lp += (brown - lp) * 0.08f;
                float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / 4f);
                float hum = Sine(t, 55f) * 0.05f + Sine(t, 82.5f) * 0.03f;
                data[i] = lp * 2.2f * swell + hum;
            }
            // Crossfade the tail into the head so the loop is seamless.
            int xf = Rate / 2;
            for (int i = 0; i < xf; i++)
            {
                float k = i / (float)xf;
                data[i] = data[i] * k + data[n - xf + i] * (1f - k);
            }
            var trimmed = new float[n - xf];
            Array.Copy(data, trimmed, trimmed.Length);
            return Build(name, trimmed);
        }

        // 5 ms fade in/out: raw edges click.
        static void Envelope(float[] d)
        {
            int f = Mathf.Min(Rate / 200, d.Length / 2);
            for (int i = 0; i < f; i++)
            {
                float k = i / (float)f;
                d[i] *= k;
                d[d.Length - 1 - i] *= k;
            }
        }

        static AudioClip Build(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
