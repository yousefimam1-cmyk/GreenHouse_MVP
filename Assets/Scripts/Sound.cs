using System;
using UnityEngine;

namespace UnityRoom
{
    /// <summary>All game audio, synthesised once in code. Sound.Play(Sound.Id.Step, position).</summary>
    public class Sound : MonoBehaviour
    {
        public enum Id { Step, Pick, Place, Coin, Chime, Try, Click }

        const int Voices = 12;
        const float HumLevel = .5f, StreetLevel = .35f;

        static Sound _me;
        static float _volume = .8f;
        readonly AudioSource[] _pool = new AudioSource[Voices];
        readonly AudioClip[][] _clips = new AudioClip[7][];
        AudioSource _hum, _street;
        int _next, _lastStep;

        /// <summary>Master volume 0..1.</summary>
        public static float Volume
        {
            get => _volume;
            set { _volume = Mathf.Clamp01(value); if (_me) _me.Levels(); }
        }

        public static void Play(Id id, Vector3 at) { Boot(); if (_me) _me.Emit(id, at); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_me || !Application.isPlaying) return;
            var go = new GameObject("Sound");
            DontDestroyOnLoad(go);
            _me = go.AddComponent<Sound>();
            _me.Setup();
        }

        void Setup()
        {
            for (int i = 0; i < _clips.Length; i++)
            {
                _clips[i] = new AudioClip[i == (int)Id.Step ? 4 : 1];
                for (int v = 0; v < _clips[i].Length; v++) _clips[i][v] = Clip((Id)i + "" + v, Synth.Make(i, v));
            }
            for (int i = 0; i < Voices; i++) _pool[i] = Source("Voice", Vector3.zero, 1.5f, 16f);
            // room hum is everywhere; the street comes from the door in the front wall
            _hum = Source("Hum", Vector3.zero, 1f, 16f);
            _hum.spatialBlend = 0f;
            _street = Source("Street", new Vector3(0f, 1.5f, -.5f), 1.5f, 12f);
            _street.spatialBlend = .85f;
            Loop(_hum, Clip("hum", Synth.Hum()));
            Loop(_street, Clip("street", Synth.Street()));
            Levels();
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Synth.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioSource Source(string name, Vector3 at, float near, float far)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = near;
            s.maxDistance = far;
            return s;
        }

        static void Loop(AudioSource s, AudioClip clip) { s.clip = clip; s.loop = true; s.Play(); }

        void Levels() { _hum.volume = HumLevel * _volume; _street.volume = StreetLevel * _volume; }

        void Emit(Id id, Vector3 at)
        {
            var set = _clips[(int)id];
            int v = 0;
            if (set.Length > 1) v = _lastStep = (_lastStep + UnityEngine.Random.Range(1, set.Length)) % set.Length;

            int pick = _next;
            for (int i = 0; i < Voices; i++)
            {
                int k = (_next + i) % Voices;
                if (!_pool[k].isPlaying) { pick = k; break; }
            }
            _next = (pick + 1) % Voices;

            var s = _pool[pick];
            float wobble = id == Id.Chime ? .004f : id == Id.Coin ? .02f : .06f;
            s.transform.position = at;
            s.spatialBlend = id == Id.Click ? 0f : 1f;
            s.pitch = 1f + UnityEngine.Random.Range(-wobble, wobble);
            s.volume = _volume * (id == Id.Step ? .6f : .85f);
            s.clip = set[v];
            s.Play();
        }

        /// <summary>Pure maths, no Unity calls, so it can be measured outside the editor.</summary>
        public static class Synth
        {
            public const int Rate = 44100;
            const double Tau = Math.PI * 2;

            public static float[] Make(int id, int variant)
            {
                var r = new System.Random(31 + id * 17 + variant);
                switch ((Id)id)
                {
                    case Id.Step:
                    {
                        var d = Buf(.16);
                        Noise(d, r, 0, .022, 1600 + variant * 180, 1f);      // heel tap
                        Tone(d, 0, 95 + variant * 9, .025, .5f);             // body
                        Noise(d, r, .035 + variant * .004, .018, 2400, .3f); // sole
                        return Finish(d, .32f);
                    }
                    case Id.Pick:
                    {
                        var d = Buf(.18);
                        Noise(d, r, 0, .03, 3000, .5f);
                        Tone(d, .01, 880, .03, .5f);
                        Tone(d, .045, 1320, .035, .35f);
                        return Finish(d, .3f);
                    }
                    case Id.Place:
                    {
                        var d = Buf(.25);
                        Noise(d, r, 0, .012, 2200, .6f);
                        Tone(d, 0, 190, .045, .9f);
                        Tone(d, 0, 430, .028, .5f);
                        Tone(d, 0, 760, .016, .2f);
                        return Finish(d, .45f);
                    }
                    case Id.Coin:
                    {
                        var d = Buf(.55);
                        Tone(d, 0, 1318.5, .05, .6f);
                        Tone(d, .075, 1975.5, .13, .7f);
                        Tone(d, .075, 2637, .07, .15f);
                        return Finish(d, .35f);
                    }
                    case Id.Chime:
                    {
                        var d = Buf(1.6);
                        Bell(d, 0, 783.99);   // G5
                        Bell(d, .32, 622.25); // Eb5
                        return Finish(d, .4f);
                    }
                    case Id.Try:
                    {
                        var d = Buf(.14);
                        Noise(d, r, 0, .006, 3500, .8f);
                        Tone(d, 0, 1150, .012, .5f);
                        Noise(d, r, .06, .006, 2800, .6f); // second temple
                        Tone(d, .06, 900, .012, .4f);
                        return Finish(d, .33f);
                    }
                    default:
                    {
                        var d = Buf(.06);
                        Tone(d, 0, 700, .008, 1f);
                        Tone(d, 0, 1400, .004, .25f);
                        return Finish(d, .28f);
                    }
                }
            }

            /// <summary>8 s loop: whole cycles of mains-like sines plus soft air noise.</summary>
            public static float[] Hum()
            {
                var d = Loopable(new System.Random(5), 8, 320);
                Scale(d, .03f);
                for (int i = 0; i < d.Length; i++)
                {
                    double t = (double)i / Rate;
                    d[i] += (float)(.018 * Math.Sin(Tau * 100 * t) + .008 * Math.Sin(Tau * 150 * t) + .004 * Math.Sin(Tau * 200 * t));
                }
                return d;
            }

            /// <summary>12 s loop: low traffic wash that swells slowly.</summary>
            public static float[] Street()
            {
                var d = Loopable(new System.Random(9), 12, 600);
                for (int i = 0; i < d.Length; i++)
                {
                    double p = Tau * i / d.Length;
                    d[i] *= (float)(.65 + .25 * Math.Sin(p * 2) + .1 * Math.Sin(p * 5 + 1));
                }
                Scale(d, .14f);
                return d;
            }

            static float[] Buf(double seconds) => new float[(int)(seconds * Rate)];

            static void Tone(float[] d, double start, double hz, double decay, float amp)
            {
                int from = (int)(start * Rate);
                for (int i = from; i < d.Length; i++)
                {
                    double t = (double)(i - from) / Rate;
                    d[i] += (float)(amp * Math.Min(1, t / .002) * Math.Exp(-t / decay) * Math.Sin(Tau * hz * t));
                }
            }

            static void Bell(float[] d, double start, double hz)
            {
                Tone(d, start, hz, .35, .6f);
                Tone(d, start, hz * 2, .18, .18f);
                Tone(d, start, hz * 3.01, .08, .06f);
            }

            // decaying noise through two one-pole low-passes
            static void Noise(float[] d, System.Random r, double start, double decay, double cutoff, float amp)
            {
                int from = (int)(start * Rate);
                double k = 1 - Math.Exp(-Tau * cutoff / Rate), a = 0, b = 0;
                for (int i = from; i < d.Length; i++)
                {
                    double t = (double)(i - from) / Rate;
                    a += k * (r.NextDouble() * 2 - 1 - a);
                    b += k * (a - b);
                    d[i] += (float)(2 * amp * b * Math.Min(1, t / .001) * Math.Exp(-t / decay));
                }
            }

            // low-passed noise, peak 1, whose tail is cross-faded into its head so it loops without a seam
            static float[] Loopable(System.Random r, int seconds, double cutoff)
            {
                int n = seconds * Rate, fade = Rate / 2;
                var raw = new float[n + fade];
                double k = 1 - Math.Exp(-Tau * cutoff / Rate), a = 0, b = 0, slow = 0;
                for (int i = -Rate; i < raw.Length; i++)
                {
                    a += k * (r.NextDouble() * 2 - 1 - a);
                    b += k * (a - b);
                    slow += .005 * (b - slow); // removes rumble and DC
                    if (i >= 0) raw[i] = (float)(b - slow);
                }
                var d = new float[n];
                Array.Copy(raw, d, n);
                for (int i = 0; i < fade; i++)
                {
                    double x = (double)i / fade * Math.PI / 2;
                    d[i] = (float)(raw[i] * Math.Sin(x) + raw[n + i] * Math.Cos(x));
                }
                Scale(d, 1f);
                return d;
            }

            static void Scale(float[] d, float peak)
            {
                float max = 0;
                foreach (var x in d) max = Math.Max(max, Math.Abs(x));
                if (max > 0) for (int i = 0; i < d.Length; i++) d[i] *= peak / max;
            }

            // fade both ends to exactly zero, then set the peak
            static float[] Finish(float[] d, float peak)
            {
                int a = Rate / 1000, z = Math.Min(d.Length / 4, Rate / 50);
                for (int i = 0; i < a; i++) d[i] *= (float)i / a;
                for (int i = 0; i < z; i++) d[d.Length - 1 - i] *= (float)i / z;
                Scale(d, peak);
                return d;
            }
        }
    }
}
