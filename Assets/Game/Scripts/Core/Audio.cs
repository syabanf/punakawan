using System;
using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    public enum Sfx { Swing, Hit, Heavy, Parry, Kill, Hurt, Step, Jump, Land, Pickup, Sync, Level, Click, Power, Alert, Heal, Draw, Loose, Whistle, Splash, Grunt, Quack }

    /// <summary>All sound is synthesised at start-up: a degung-like gamelan loop plus effects.</summary>
    public class Audio : MonoBehaviour
    {
        const int Rate = 44100;
        public static Audio I { get; private set; }

        public static float MusicVolume = 0.55f, SfxVolume = 0.8f;

        readonly Dictionary<Sfx, AudioClip> clips = new();
        AudioSource music, tension, rain;
        AudioSource[] voices;
        int next;

        void Awake()
        {
            I = this;
            voices = new AudioSource[12];
            for (int i = 0; i < voices.Length; i++) voices[i] = Source(false);
            foreach (Sfx s in Enum.GetValues(typeof(Sfx))) clips[s] = Make(s);
            music = Source(true);
            music.clip = Gamelan(false);
            tension = Source(true);
            tension.clip = Gamelan(true);
            music.volume = tension.volume = 0;
            rain = Source(true);
            // The fade at both ends of the clip is too short to hear in the hiss.
            rain.clip = Noise(4, _ => 0.6f, 0.45f);
            rain.volume = 0;
            rain.Play();
            music.Play();
            tension.Play();
        }

        AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            return s;
        }

        void Update()
        {
            bool fight = EnemyDirector.I && EnemyDirector.I.InCombat;
            float duck = GameManager.I.State is GameState.Paused or GameState.Upgrade ? 0.5f : 1;
            float step = Time.unscaledDeltaTime * 0.6f;
            music.volume = Mathf.MoveTowards(music.volume, MusicVolume * duck * (fight ? 0.35f : 1), step);
            rain.volume = Cuaca.I.Rain * (1 - 0.8f * Cave.Dark) * duck * SfxVolume * 0.4f;
            tension.volume = Mathf.MoveTowards(tension.volume, fight ? MusicVolume * duck : 0, step);
        }

        public static void Play(Sfx sfx, float volume = 1, float spread = 0.08f)
        {
            var v = I.voices[I.next = (I.next + 1) % I.voices.Length];
            v.pitch = 1 + UnityEngine.Random.Range(-spread, spread);
            v.volume = volume * SfxVolume;
            v.clip = I.clips[sfx];
            v.Play();
        }

        static AudioClip Make(Sfx s) => s switch
        {
            Sfx.Swing => Noise(0.16f, t => Mathf.Sin(Mathf.PI * t) * 0.5f, 0.25f),
            Sfx.Hit => Mix(0.18f, t => Tone(170 - 420 * t, t) * Decay(t, 22) + Rand() * Decay(t, 45) * 0.7f),
            Sfx.Heavy => Mix(0.35f, t => Tone(95 - 110 * t, t) * Decay(t, 10) + Rand() * Decay(t, 30) * 0.8f),
            Sfx.Parry => Mix(0.6f, t => (Tone(1450, t) + 0.6f * Tone(2330, t) + 0.4f * Tone(3710, t)) * Decay(t, 9) * 0.35f),
            Sfx.Kill => Mix(0.55f, t => (Tone(62, t) + 0.5f * Tone(220 - 180 * t, t)) * Decay(t, 7) + Rand() * Decay(t, 14) * 0.35f),
            Sfx.Hurt => Mix(0.25f, t => Tone(210 - 300 * t, t) * Decay(t, 13) * 0.8f),
            Sfx.Step => Noise(0.07f, t => Decay(t * 0.07f, 70) * 0.35f, 0.12f),
            Sfx.Jump => Noise(0.14f, t => Decay(t * 0.14f, 18) * 0.35f, 0.2f),
            Sfx.Land => Mix(0.2f, t => Tone(110 - 200 * t, t) * Decay(t, 22) * 0.7f + Rand() * Decay(t, 40) * 0.25f),
            Sfx.Pickup => Mix(0.3f, t => Bell(t < 0.08f ? 880 : 1320, t < 0.08f ? t : t - 0.08f) * 0.45f),
            Sfx.Sync => Chord(3.2f, 0.16f, 262, 330, 392, 494, 523, 784),
            Sfx.Level => Chord(1.5f, 0.12f, 523, 659, 784),
            Sfx.Click => Noise(0.03f, t => (1 - t) * 0.4f, 0.4f),
            Sfx.Power => Mix(0.9f, t => (Tone(130 + 520 * t, t) + 0.6f * Tone(196 + 780 * t, t)) * Decay(t, 3.5f) * 0.45f + Rand() * Decay(t, 6) * 0.2f),
            Sfx.Alert => Mix(0.4f, t => (Tone(392, t) + Tone(415, t)) * Decay(t, 8) * 0.4f),
            Sfx.Heal => Chord(1f, 0.09f, 392, 494, 587),
            Sfx.Draw => Noise(0.45f, t => (0.3f + 0.7f * Mathf.Abs(Mathf.Sin(t * 60))) * t * 0.5f, 0.08f),
            Sfx.Loose => Mix(0.3f, t => (Tone(150, t) + 0.5f * Tone(301, t)) * Decay(t, 16) * 0.6f + Rand() * Decay(t, 28) * 0.4f),
            Sfx.Whistle => Mix(0.7f, t => Tone(t < 0.3f ? 1250 + 900 * t : 1700 - 700 * (t - 0.3f), t) * Mathf.Sin(Mathf.PI * t / 0.7f) * 0.3f),
            Sfx.Splash => Noise(0.4f, t => Mathf.Sin(Mathf.PI * Mathf.Sqrt(t)) * (1 - t) * 0.6f, 0.35f),
            Sfx.Grunt => Mix(0.55f, t => (Tone(74 + 9 * Mathf.Sin(t * 40), t) + 0.6f * Tone(151, t) + Rand() * 0.35f) * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 46))) * Mathf.Sin(Mathf.PI * t / 0.55f) * 0.5f),
            Sfx.Quack => Mix(0.62f, t =>
            {
                float beat = t % 0.21f;
                return (Tone(430 - 500 * beat, t) + 0.8f * Tone(860 - 1000 * beat, t) + 0.6f * Tone(1290 - 1500 * beat, t)) * Mathf.Clamp01(beat * 60) * Decay(beat, 17) * 0.28f;
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(s)),
        };

        static readonly System.Random Rng = new(7);
        static float Rand() => (float)Rng.NextDouble() * 2 - 1;
        static float Tone(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);
        static float Decay(float t, float k) => Mathf.Exp(-k * t);

        /// <summary>Bronze key: inharmonic partials with a fast upper decay.</summary>
        static float Bell(float hz, float t) =>
            Tone(hz, t) * Decay(t, 3.2f) + 0.45f * Tone(hz * 2.76f, t) * Decay(t, 7) + 0.2f * Tone(hz * 5.4f, t) * Decay(t, 14);

        static AudioClip Mix(float seconds, Func<float, float> f)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(f((float)i / Rate), -1, 1);
            return Finish(data);
        }

        static AudioClip Noise(float seconds, Func<float, float> envelope, float smooth)
        {
            var data = new float[(int)(seconds * Rate)];
            float low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                low += (Rand() - low) * smooth;
                data[i] = low * 2 * envelope((float)i / data.Length);
            }
            return Finish(data);
        }

        static AudioClip Chord(float seconds, float gap, params float[] notes) => Mix(seconds, t =>
        {
            float v = 0;
            for (int i = 0; i < notes.Length; i++)
                if (t > i * gap)
                    v += Bell(notes[i], t - i * gap);
            return v * 0.28f;
        });

        /// <summary>Five-tone degung scale. The combat layer adds kendang and a driving bonang.</summary>
        static AudioClip Gamelan(bool fight)
        {
            const int steps = 64;
            const float beat = 0.27f;
            float[] scale = { 261.6f, 277.2f, 349.2f, 392f, 415.3f };
            int[] melody = { 4, -1, 3, -1, 2, -1, 3, 4, -1, 0, -1, 4, 3, -1, 2, -1, 1, -1, 2, 3, -1, 2, 1, -1, 0, -1, -1, 1, 2, -1, 0, -1 };
            var data = new float[(int)(steps * beat * Rate)];

            void Add(float at, float seconds, Func<float, float> f)
            {
                int start = (int)(at * Rate);
                for (int i = 0; i < (int)(seconds * Rate); i++) data[(start + i) % data.Length] += f((float)i / Rate);
            }

            for (int s = 0; s < steps; s++)
            {
                float at = s * beat;
                int n = melody[s % melody.Length];
                if (!fight)
                {
                    if (n >= 0) Add(at, 1.6f, t => Bell(scale[n] * (s < 32 ? 1 : 2), t) * 0.13f);
                    if (s % 4 == 0) Add(at, 2.2f, t => Bell(scale[melody[s % 32] < 0 ? 0 : melody[s % 32]] * 0.5f, t) * 0.10f);
                    if (s % 32 == 0) Add(at, 5, t => (Tone(65.4f, t) + 0.5f * Tone(131.5f, t)) * Decay(t, 0.9f) * 0.24f);
                }
                else
                {
                    Add(at, 0.5f, t => Bell(scale[(s * 2 + s / 8) % 5] * 2, t) * Decay(t, 6) * 0.10f);
                    if (s % 4 is 0 or 3) Add(at, 0.3f, t => Tone(92 - 90 * t, t) * Decay(t, 14) * 0.5f);
                    if (s % 8 is 2 or 5 or 6) Add(at, 0.12f, t => Tone(310 - 500 * t, t) * Decay(t, 32) * 0.28f);
                    if (s % 16 == 0) Add(at, 3, t => (Tone(58, t) + 0.5f * Tone(117, t)) * Decay(t, 1.4f) * 0.32f);
                }
            }
            for (int i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i]);
            return Clip(data);
        }

        static AudioClip Finish(float[] data)
        {
            int edge = Mathf.Min(220, data.Length / 4);
            for (int i = 0; i < edge; i++)
            {
                data[i] *= (float)i / edge;
                data[^(i + 1)] *= (float)i / edge;
            }
            return Clip(data);
        }

        static AudioClip Clip(float[] data)
        {
            var clip = AudioClip.Create("synth", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
