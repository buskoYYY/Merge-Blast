using System;
using UnityEngine;

namespace MergeBlast
{
    /// <summary>Procedurally synthesized sound effects.</summary>
    public static class Sfx
    {
        const int Rate = 44100;
        static AudioSource[] _src;
        static int _next;
        static readonly System.Random Rng = new(7);

        public static AudioClip Shoot, Hit, Split, Pop, Merge, Coin, Buy, Win, Lose, Click, Boom, Deny, Whoosh, Bounce;

        public static void Init(GameObject host)
        {
            _src = new AudioSource[20];
            for (int i = 0; i < _src.Length; i++)
            {
                _src[i] = host.AddComponent<AudioSource>();
                _src[i].playOnAwake = false;
            }

            Shoot = Make(0.07f, (t, d) => Sweep(t, 1300f, 500f, d) * Mathf.Exp(-t * 45f) * 0.35f);
            Hit = Make(0.04f, (t, d) => (Sine(t, 1700f) * 0.6f + Noise() * 0.4f) * Mathf.Exp(-t * 110f) * 0.5f);
            Split = MakeFiltered(0.18f, 0.35f, (t, d, n) => (Sweep(t, 520f, 160f, d) * 0.8f + n * 0.6f) * Mathf.Exp(-t * 16f));
            Pop = Make(0.12f, (t, d) => (Sweep(t, 420f, 1500f, d) * 0.9f + Noise() * 0.15f) * Mathf.Pow(1f - t / d, 2f));
            Merge = Make(0.45f, (t, d) =>
            {
                float f = Mathf.Lerp(80f, 190f, t / d);
                float s = Saw(t, f) * 0.5f + Saw(t, f * 1.01f) * 0.5f + Sine(t, 55f) * 0.6f;
                return s * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 60f) * 0.55f;
            });
            Coin = Make(0.2f, (t, d) =>
            {
                float f = t < 0.055f ? 1318f : 1975f;
                return (Sine(t, f) * 0.7f + Square(t, f) * 0.12f) * Mathf.Exp(-t * 18f) * 0.45f;
            });
            Buy = Arp(new[] { 523f, 659f, 784f, 1046f }, 0.065f, 0.5f);
            Win = Arp(new[] { 523f, 659f, 784f, 1046f, 1318f, 1568f }, 0.09f, 0.5f);
            Lose = Arp(new[] { 392f, 330f, 262f, 196f }, 0.16f, 0.5f);
            Click = Make(0.04f, (t, d) => Sine(t, 950f) * Mathf.Exp(-t * 120f) * 0.6f);
            Boom = MakeFiltered(0.8f, 0.12f, (t, d, n) => (n * 1.4f + Sine(t, 50f) * 0.8f) * Mathf.Exp(-t * 5f));
            Deny = Make(0.14f, (t, d) => Square(t, 150f) * 0.25f * (1f - t / d));
            Whoosh = MakeFiltered(0.3f, 0.2f, (t, d, n) => n * Mathf.Sin(Mathf.PI * t / d) * 0.6f);
            Bounce = Make(0.08f, (t, d) => Sine(t, Mathf.Lerp(140f, 60f, t / d)) * Mathf.Exp(-t * 40f) * 0.5f);
        }

        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null || _src == null) return;
            var s = _src[_next];
            _next = (_next + 1) % _src.Length;
            s.clip = clip;
            s.volume = volume;
            s.pitch = pitch;
            s.Play();
        }

        public static void PlayVar(AudioClip clip, float volume = 1f, float pitchSpread = 0.08f)
        {
            Play(clip, volume, 1f + ((float)Rng.NextDouble() * 2f - 1f) * pitchSpread);
        }

        static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Square(float t, float f) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
        static float Saw(float t, float f) => 2f * (t * f - Mathf.Floor(t * f + 0.5f));
        static float Tri(float t, float f) => 2f * Mathf.Abs(Saw(t, f)) - 1f;
        static float Noise() => (float)Rng.NextDouble() * 2f - 1f;

        static float Sweep(float t, float f0, float f1, float d)
        {
            // Integrated phase of a linear frequency sweep.
            float k = (f1 - f0) / d;
            return Mathf.Sin(2f * Mathf.PI * (f0 * t + 0.5f * k * t * t));
        }

        static AudioClip Make(float dur, Func<float, float, float> f)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float fade = Mathf.Clamp01((n - i) / (Rate * 0.004f));
                data[i] = Mathf.Clamp(f(t, dur) * fade, -1f, 1f);
            }
            var clip = AudioClip.Create("sfx", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeFiltered(float dur, float cutoff, Func<float, float, float, float> f)
        {
            float lp = 0f;
            return Make(dur, (t, d) =>
            {
                lp += (Noise() - lp) * cutoff;
                return f(t, d, lp);
            });
        }

        static AudioClip Arp(float[] notes, float step, float vol)
        {
            float dur = notes.Length * step + 0.25f;
            return Make(dur, (t, d) =>
            {
                float s = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float lt = t - i * step;
                    if (lt < 0f) continue;
                    s += (Tri(lt, notes[i]) * 0.6f + Sine(lt, notes[i] * 2f) * 0.2f) * Mathf.Exp(-lt * 9f);
                }
                return s * vol;
            });
        }
    }
}
