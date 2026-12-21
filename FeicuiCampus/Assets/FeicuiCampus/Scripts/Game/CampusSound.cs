using System;
using UnityEngine;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    public sealed class CampusSound
    {
        private const int Rate = 22050;
        private const float Tau = Mathf.PI * 2;
        private readonly AudioSource _effects, _motor;
        private readonly AudioClip[] _footsteps;
        private readonly AudioClip _enter, _success, _shutter, _splash;
        private int _step;

        public CampusSound(Transform parent)
        {
            var host = CampusGeometry.Child(parent, "Original campus audio");
            _effects = host.AddComponent<AudioSource>();
            _effects.playOnAwake = false;
            _effects.spatialBlend = 0;
            var wind = Loop(host, Ambience(), .105f); // synth bed, quieter under real ambience
            var music = Loop(host, Theme(), .24f);

            // Optional CC0 ambience: real crowd chatter, leaves/wind and park birds as a 2D bed.
            // Each is independent; a missing recording simply leaves the synth ambience intact.
            RealLoop(host, CampusRealAudio.AmbCrowd, .085f, .96f);
            RealLoop(host, CampusRealAudio.AmbWind, .12f, 1f);
            RealLoop(host, CampusRealAudio.AmbPark, .055f, 1.03f);
            _motor = Loop(host, Synthesize("Electric shuttle · quiet motor", 1, (t, _) =>
                (.65f * Mathf.Sin(Tau * 56 * t) + .25f * Mathf.Sin(Tau * 112 * t) + .10f * Mathf.Sin(Tau * 168 * t)) * .24f), 0);
            wind.priority = 135;
            music.priority = 160;
            _motor.priority = 150;
            _footsteps = new AudioClip[4];
            for (int i = 0; i < _footsteps.Length; ++i)
            {
                float pitch = 57f + i * 6.1f;
                _footsteps[i] = Synthesize("Footstep " + (i + 1), .12f, (t, noise) =>
                    (Mathf.Sin(Tau * (pitch - t * 56) * t) * .33f + noise * .32f) * Mathf.Exp(-t * 31) * Mathf.Min(1, t * 245));
            }
            _enter = Synthesize("Action cue", .22f, (t, _) => Note(523.25f, t, .22f) * .46f);
            _success = Synthesize("Festival progress chord", .83f, (t, _) =>
                Note(523.25f, t, .50f) * .35f + Note(659.25f, t - .11f, .60f) * .32f + Note(783.99f, t - .23f, .60f) * .31f);
            _splash = Synthesize("Water entry · splash", .69f, (t, noise) =>
            {
                float burst = (.7f * noise + .2f * Mathf.Sin(Tau * (132f - 85f * t) * t)) * Mathf.Exp(-t * 5.9f);
                float droplets = (1f + Mathf.Sin(Tau * (13f + 32f * t) * t)) * .11f * noise * Mathf.Exp(-t * 3.8f);
                return (burst + droplets) * Mathf.Min(1f, t * 81f);
            });
            _shutter = Synthesize("Camera shutter sound", .19f, (t, noise) => noise * .45f *
                (Mathf.Exp(-t * 75) + (t > .063f ? Mathf.Exp(-(t - .063f) * 93) * .72f : 0)) * Mathf.Min(1, t * 270));
        }

        public void Cue(bool success) => _effects.PlayOneShot(success ? _success : _enter, success ? .45f : .27f);
        internal void Splash(float strength) => _effects.PlayOneShot(_splash, Mathf.Lerp(.32f, .8f, strength));
        public void Shutter() => _effects.PlayOneShot(_shutter, .56f);
        public void Footstep() => _effects.PlayOneShot(_footsteps[_step++ % _footsteps.Length], .14f);
        public void Drive(bool driving, float speedKph)
        {
            float moving = Mathf.Sqrt(Mathf.InverseLerp(0, CampusVehicle.VelaTopSpeedKph, speedKph));
            _motor.pitch = Mathf.Lerp(.81f, 1.94f, moving);
            _motor.volume = Mathf.MoveTowards(_motor.volume, driving ? .115f + .093f * moving : 0, Time.unscaledDeltaTime * .85f);
        }

        private static AudioSource Loop(GameObject parent, AudioClip clip, float volume)
        {
            var a = parent.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0;
            a.clip = clip;
            a.loop = true;
            a.volume = volume;
            a.Play();
            return a;
        }

        private static void RealLoop(GameObject parent, string key, float volume, float pitch)
        {
            AudioClip clip = CampusRealAudio.Get(key);
            if (!clip) return;
            var a = parent.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0;
            a.clip = clip;
            a.loop = true;
            a.volume = volume;
            a.pitch = pitch;
            a.priority = 140;
            a.Play();
        }

        internal static AudioClip Synthesize(string name, float duration, Func<float, float, float> sample)
        {
            int count = Mathf.RoundToInt(duration * Rate);
            var data = new float[count];
            uint seed = 792413;
            for (int i = 0; i < data.Length; i++)
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                float noise = (seed >> 8) / 8388608f - 1f;
                data[i] = Mathf.Clamp(sample(i / (float)Rate, noise), -1, 1);
            }
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Ambience()
        {
            float slow = 0, breeze = 0;
            return Synthesize("Camphor leaves, distant birds, shore", 18f, (t, noise) =>
            {
                slow += (noise - slow) * .021f;
                breeze += (noise - breeze) * .095f;
                float fade = Mathf.Clamp01(Mathf.Min(t, 18 - t) * 1.6f);
                float wind = (slow * 1.73f + breeze * .28f) * (.45f + .17f * Mathf.Sin(t * 1.01f));
                float a = t - 2.8f, b = t - 9.58f, c = t - 14.9f;
                return fade * (wind * .53f + Bird(a, 2370) * .19f + Bird(b, 1830) * .14f + Bird(c, 2110) * .15f);
            });
        }

        private static AudioClip Theme()
        {
            float[,] chords = { { 146.83f, 220, 293.66f, 349.23f }, { 130.81f, 196, 261.63f, 329.63f },
                { 116.54f, 174.61f, 233.08f, 293.66f }, { 98, 146.83f, 196, 261.63f } };
            int[] pattern = { 0, 1, 2, 3, 2, 1 };
            return Synthesize("Afterlight · original electric piano", 16f, (t, _) =>
            {
                const float bar = 4;
                int chord = Mathf.Min(3, (int)(t / bar));
                float u = t % bar;
                float pad = 0;
                for (int i = 0; i < 4; ++i)
                {
                    float f = chords[chord, i];
                    pad += (Mathf.Sin(Tau * f * u) + .18f * Mathf.Sin(Tau * f * 2 * u + Mathf.Sin(Tau * .41f * u))) * .036f;
                }
                pad *= Mathf.Sin(Mathf.PI * u / bar);
                float piano = 0;
                for (int i = 0; i < pattern.Length; ++i)
                    piano += Note(chords[chord, pattern[i]] * 2, u - .56f * i - .21f, .94f) * .055f;
                return pad + piano;
            });
        }

        private static float Bird(float t, float pitch)
        {
            if (t < 0 || t > .62f) return 0;
            float release = t % .19f;
            if (release > .105f) return 0;
            return Mathf.Sin(Tau * (pitch * release + 1320 * release * release)) * Mathf.Sin(Mathf.PI * release / .105f);
        }

        private static float Note(float pitch, float t, float duration)
        {
            if (t <= 0 || t >= duration) return 0;
            float envelope = Mathf.Min(t * 94f, 1) * Mathf.Exp(-4.8f * t) * Mathf.Min((duration - t) * 12f, 1);
            return envelope * (Mathf.Sin(Tau * pitch * t) + .27f * Mathf.Sin(Tau * pitch * 2.01f * t) + .10f * Mathf.Sin(Tau * pitch * 3.01f * t));
        }
    }
}
