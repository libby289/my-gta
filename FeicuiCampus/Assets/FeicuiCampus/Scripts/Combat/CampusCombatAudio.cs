using System;
using UnityEngine;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// Runtime-synthesised audio for the player's weapons and vehicles: shell launch, explosions
    /// wherever a round lands (ground, water or building), nuke layers, plus the engine loops
    /// shared by the fighter jet and the Vela GT sports car. Every clip is generated once on
    /// first demand; nothing is loaded from disk.
    /// </summary>
    public static class CampusCombatAudio
    {
        private const int Rate = 44100;
        private const float Tau = Mathf.PI * 2f;
        private const int VoiceCount = 16;

        private static GameObject host;
        private static AudioSource[] voices;
        private static int nextVoice;

        private static AudioClip explosionClip, nukeCrackClip, shellLaunchClip, nukeDropClip, bombWhistleClip, boostIgniteClip;
        private static AudioClip jetTurbineClip, jetRoarClip, jetBurnerClip, jetWindClip;
        private static AudioClip velaEngineClip, velaRoadClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            host = null;
            voices = null;
            nextVoice = 0;
            explosionClip = nukeCrackClip = shellLaunchClip = nukeDropClip = bombWhistleClip = boostIgniteClip = null;
            jetTurbineClip = jetRoarClip = jetBurnerClip = jetWindClip = null;
            velaEngineClip = velaRoadClip = null;
        }

        // ------------------------------------------------------------------ one-shot pool

        private static void EnsureHost()
        {
            if (host == null)
            {
                host = new GameObject("Campus combat audio");
                UnityEngine.Object.DontDestroyOnLoad(host);
            }
            if (voices != null && voices.Length == VoiceCount && voices[0] != null) return;
            voices = new AudioSource[VoiceCount];
            AudioSource[] existing = host.GetComponents<AudioSource>();
            int reused = Mathf.Min(existing.Length, VoiceCount);
            for (int i = 0; i < reused; i++) voices[i] = existing[i];
            for (int i = reused; i < VoiceCount; i++) voices[i] = host.AddComponent<AudioSource>();
            for (int i = 0; i < VoiceCount; i++)
            {
                AudioSource source = voices[i];
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 8f;
                source.maxDistance = 260f;
                source.dopplerLevel = 0f;
                source.priority = 60;
            }
            nextVoice = 0;
        }

        private static void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch,
            float minDistance, float maxDistance, float spatial = 1f)
        {
            if (!clip) return;
            EnsureHost();
            AudioSource source = voices[nextVoice];
            nextVoice = (nextVoice + 1) % VoiceCount;
            source.Stop();
            source.transform.position = position;
            source.spatialBlend = spatial;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = volume;
            source.Play();
        }

        // Real recording as the audible body, synth kept as a quiet low-frequency bed underneath.
        // Both share the same position so they pan together; two voices are consumed per event.
        private static void PlayLayered(AudioClip real, AudioClip synth, Vector3 position,
            float realVolume, float synthVolume, float pitch, float minDistance, float maxDistance)
        {
            AudioClip body = real ? real : synth;
            PlayAt(body, position, body == real ? realVolume : synthVolume * 2.2f, pitch, minDistance, maxDistance);
            if (real && synth && synthVolume > 0f)
                PlayAt(synth, position, synthVolume, pitch, minDistance, maxDistance);
        }

        // Straight shell leaving a wing hardpoint: real artillery recording over the synth thump.
        public static void PlayShellLaunch(Vector3 position)
        {
            if (!shellLaunchClip) shellLaunchClip = BuildShellLaunch();
            AudioClip real = CampusRealAudio.Get(CampusRealAudio.GunArtillery);
            float pitch = UnityEngine.Random.Range(.94f, 1.06f);
            PlayLayered(real, shellLaunchClip, position, .92f, .30f, pitch, 6f, 320f);
        }

        // Any round detonating anywhere: radius sets weight (shell 9 m, shoulder rocket 7.2 m).
        // Two real takes alternate so repeated hits never sound like the same sample.
        private static int explosionTake;
        public static void PlayExplosion(Vector3 position, float radius)
        {
            if (!explosionClip) explosionClip = BuildExplosion();
            float scale = Mathf.Clamp(radius / 9f, .55f, 2.4f);
            float pitch = Mathf.Clamp(1.12f - .12f * scale, .74f, 1.08f) * UnityEngine.Random.Range(.93f, 1.07f);
            float volume = Mathf.Clamp(.62f + .16f * scale, .62f, .98f);
            string key = (explosionTake++ & 1) == 0 ? CampusRealAudio.ExpCannon : CampusRealAudio.ExpLarge;
            AudioClip real = CampusRealAudio.Get(key);
            PlayLayered(real, explosionClip, position, volume, .28f, pitch, 10f, 140f + 110f * scale);
        }

        // Belly release: real rocket-launch whoosh over the synth latch clunk.
        public static void PlayNukeDrop(Vector3 position)
        {
            if (!nukeDropClip) nukeDropClip = BuildNukeDrop();
            AudioClip real = CampusRealAudio.Get(CampusRealAudio.GunRocket);
            PlayLayered(real, nukeDropClip, position, .78f, .32f, UnityEngine.Random.Range(.96f, 1.04f), 5f, 300f);
        }

        // Nuke pressure front: real astronomical blast + shockwave over the deep synth crack.
        // Non-spatial bed so the whole campus hears it, matching the flash.
        public static void PlayNukeCrack(Vector3 position)
        {
            if (!nukeCrackClip) nukeCrackClip = BuildNukeCrack();
            AudioClip nuke = CampusRealAudio.Get(CampusRealAudio.ExpNuke);
            AudioClip shock = CampusRealAudio.Get(CampusRealAudio.ExpShockwave);
            PlayAt(nuke ? nuke : nukeCrackClip, position, .82f, UnityEngine.Random.Range(.97f, 1.03f), 40f, 6000f, .06f);
            if (shock) PlayAt(shock, position, .58f, 1f, 40f, 6000f, .06f);
            if (nuke) PlayAt(nukeCrackClip, position, .32f, 1f, 40f, 6000f, .06f); // synth sub bed
        }

        // ------------------------------------------------------------------ shared clips

        public static AudioClip JetTurbine
        {
            get
            {
                if (!jetTurbineClip) jetTurbineClip = BuildJetTurbine();
                return jetTurbineClip;
            }
        }

        public static AudioClip JetRoar
        {
            get
            {
                if (!jetRoarClip) jetRoarClip = BuildJetRoar();
                return jetRoarClip;
            }
        }

        public static AudioClip JetBurner
        {
            get
            {
                if (!jetBurnerClip) jetBurnerClip = BuildJetBurner();
                return jetBurnerClip;
            }
        }

        public static AudioClip JetWind
        {
            get
            {
                if (!jetWindClip) jetWindClip = BuildJetWind();
                return jetWindClip;
            }
        }

        public static AudioClip BoostIgnite
        {
            get
            {
                if (!boostIgniteClip) boostIgniteClip = BuildBoostIgnite();
                return boostIgniteClip;
            }
        }

        public static AudioClip BombWhistle
        {
            get
            {
                if (!bombWhistleClip) bombWhistleClip = BuildBombWhistle();
                return bombWhistleClip;
            }
        }

        public static AudioClip VelaEngine
        {
            get
            {
                if (!velaEngineClip) velaEngineClip = BuildVelaEngine();
                return velaEngineClip;
            }
        }

        public static AudioClip VelaRoad
        {
            get
            {
                if (!velaRoadClip) velaRoadClip = BuildVelaRoad();
                return velaRoadClip;
            }
        }

        // ------------------------------------------------------------------ real CC0 layers
        // These may all be null when the optional recording pack is absent.

        public static AudioClip RealJetCockpit => CampusRealAudio.Get(CampusRealAudio.EngJetCockpit);
        public static AudioClip RealJetCruise => CampusRealAudio.Get(CampusRealAudio.EngJetCruise);
        public static AudioClip RealJetBurner => CampusRealAudio.Get(CampusRealAudio.EngJetBurner);
        public static AudioClip RealV8Rev => CampusRealAudio.Get(CampusRealAudio.EngV8Rev);
        public static AudioClip RealV8Idle => CampusRealAudio.Get(CampusRealAudio.EngV8Idle);

        // ------------------------------------------------------------------ synthesis core

        private static float NextNoise(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (seed & 0xFFFFFF) / 8388607.5f - 1f; // [-1, 1)
        }

        // One-shot: 2 ms fades at both ends stop start/stop clicks.
        private static AudioClip Synth(string name, float seconds, Func<float, float, float> sample)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
            var data = new float[count];
            uint seed = 0x9E3779B9u ^ (uint)(name.Length * 2654435761u);
            float edgeFade = Rate * .002f;
            for (int i = 0; i < count; i++)
            {
                float noise = NextNoise(ref seed);
                float v = sample(i / (float)Rate, noise);
                float edge = Mathf.Min(1f, Mathf.Min(i, count - 1 - i) / edgeFade);
                data[i] = Mathf.Clamp(v * edge, -1f, 1f);
            }
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Seamless loop: render n + fade samples, then equal-power blend the extra tail into
        // the head so the wrap point is continuous for both tones and filtered noise.
        private static AudioClip SynthLoop(string name, float seconds, float fadeSeconds, Func<float, float, float> sample)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
            int f = Mathf.Clamp(Mathf.RoundToInt(fadeSeconds * Rate), 1, n / 2);
            var raw = new float[n + f];
            uint seed = 0x85EBCA6Bu ^ (uint)(name.Length * 2654435761u);
            for (int i = 0; i < raw.Length; i++)
                raw[i] = sample(i / (float)Rate, NextNoise(ref seed));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = raw[i];
                if (i < f)
                {
                    float w = i / (float)f;
                    v = raw[i] * Mathf.Sin(w * Mathf.PI * .5f) + raw[n + i] * Mathf.Cos(w * Mathf.PI * .5f);
                }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float SoftClip(float v, float drive)
        {
            return v / (1f + Mathf.Abs(v) * drive) * (1f + drive * .55f);
        }

        // ------------------------------------------------------------------ weapon clips

        // Explosion for any impact: fast pressure crack, rolled-off blast body, low thump sweep,
        // trailing rumble and late debris crackle.
        private static AudioClip BuildExplosion()
        {
            float lp = 0f, lp2 = 0f, brown = 0f, slow = 0f, phase = 0f;
            return Synth("Combat explosion", 2.4f, (t, noise) =>
            {
                float crack = noise * Mathf.Exp(-t * 46f) * 1.05f;
                lp += .20f * (noise - lp);
                lp2 += .045f * (noise - lp2);
                brown = brown * .995f + noise * .045f;
                slow += .004f * (noise - slow);
                float attack = 1f - Mathf.Exp(-t * 260f);
                float body = (lp * 1.4f + lp2 * 3.6f) * attack * Mathf.Exp(-t * 4.4f);
                float rumble = (brown * 3.2f + slow * 5.5f) * attack * Mathf.Exp(-t * 1.55f);
                float hz = 36f + 78f * Mathf.Exp(-t * 5.2f);
                phase += Tau * hz / Rate;
                float thump = Mathf.Sin(phase) * attack * Mathf.Exp(-t * 4.8f) * 1.05f;
                float debris = t > .12f ? noise * Mathf.Exp(-(t - .12f) * 2.6f) * .22f * lp : 0f;
                return SoftClip(crack + body + rumble + thump + debris, .55f);
            });
        }

        // Hardpoint release: sub thump sweeping down, sharp crack, short air blast and hiss.
        private static AudioClip BuildShellLaunch()
        {
            float lp = 0f, phase = 0f;
            return Synth("Hardpoint shell launch", .62f, (t, noise) =>
            {
                lp += .12f * (noise - lp);
                float hz = 52f + 230f * Mathf.Exp(-t * 26f);
                phase += Tau * hz / Rate;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 21f) * 1.15f;
                float crack = noise * Mathf.Exp(-t * 85f) * 1.15f;
                float blast = lp * Mathf.Exp(-t * 12f) * 1.25f;
                float hiss = (noise - lp) * Mathf.Exp(-t * 9f) * .55f;
                float v = (thump + crack + blast) * Mathf.Min(1f, t * 2200f) + hiss * Mathf.Min(1f, t * 80f);
                return SoftClip(v, .5f);
            });
        }

        // Nuke pressure front: wider, slower and far deeper than a shell blast. Layered over the
        // long synthetic rumble already played by CampusNukeVfx.
        private static AudioClip BuildNukeCrack()
        {
            float lp = 0f, lp2 = 0f, brown = 0f, slow = 0f, phase = 0f;
            return Synth("Fiction nuke crack", 3.4f, (t, noise) =>
            {
                float crack = noise * Mathf.Exp(-t * 26f) * 1.15f + noise * Mathf.Exp(-t * 5.5f) * .22f;
                lp += .16f * (noise - lp);
                lp2 += .03f * (noise - lp2);
                brown = brown * .996f + noise * .04f;
                slow += .0025f * (noise - slow);
                float attack = 1f - Mathf.Exp(-t * 180f);
                float body = (lp * 1.6f + lp2 * 4.4f) * attack * Mathf.Exp(-t * 2.1f);
                float rumble = (brown * 3.8f + slow * 8f) * attack * Mathf.Exp(-t * .85f);
                float hz = 22f + 58f * Mathf.Exp(-t * 2.8f);
                phase += Tau * hz / Rate;
                float thump = Mathf.Sin(phase) * attack * Mathf.Exp(-t * 2.2f) * 1.1f;
                return SoftClip(crack + body + rumble + thump, .5f);
            });
        }

        // Belly rack release: metal knock + ring and a venting hiss.
        private static AudioClip BuildNukeDrop()
        {
            float lp = 0f;
            return Synth("Belly release clunk", .6f, (t, noise) =>
            {
                lp += .1f * (noise - lp);
                float knock = Mathf.Sin(Tau * 118f * t) * Mathf.Exp(-t * 34f) +
                    .5f * Mathf.Sin(Tau * 263f * t) * Mathf.Exp(-t * 48f);
                float ring = Mathf.Sin(Tau * 620f * t) * Mathf.Exp(-t * 22f) * .28f;
                float hiss = (noise - lp) * Mathf.Exp(-t * 6.5f) * .42f;
                return SoftClip(knock * .9f + ring + hiss, .4f);
            });
        }

        // Falling whistle loop: two close high partials with flutter and air hiss. Pitch is
        // raised by the projectile as its fall speed grows.
        private static AudioClip BuildBombWhistle()
        {
            float hp = 0f;
            return SynthLoop("Falling bomb whistle", 1f, .08f, (t, noise) =>
            {
                hp += .02f * (noise - hp);
                float flutter = .74f + .26f * Mathf.Sin(Tau * 11f * t) * Mathf.Sin(Tau * 3f * t);
                float tone = Mathf.Sin(Tau * 1180f * t) * .46f +
                    Mathf.Sin(Tau * 1770f * t + .6f) * .24f +
                    Mathf.Sin(Tau * 2360f * t + 1.4f) * .12f +
                    Mathf.Sin(Tau * 590f * t) * .12f;
                return tone * .55f * flutter + (noise - hp) * .30f * flutter;
            });
        }

        // Afterburner light-off: low boom + whoosh that decays into the steady burner bed.
        private static AudioClip BuildBoostIgnite()
        {
            float lp = 0f, phase = 0f;
            return Synth("Afterburner light", .7f, (t, noise) =>
            {
                lp += .10f * (noise - lp);
                float hz = 42f + 90f * Mathf.Exp(-t * 7f);
                phase += Tau * hz / Rate;
                float boom = Mathf.Sin(phase) * Mathf.Min(1f, t * 160f) * Mathf.Exp(-t * 6.5f) * .95f;
                float whoosh = (noise - lp) * Mathf.Min(1f, t * 30f) * Mathf.Exp(-t * 4.2f) * .75f;
                float crackle = lp * Mathf.Exp(-t * 3f) * .45f;
                return SoftClip(boom + whoosh + crackle, .45f);
            });
        }

        // ------------------------------------------------------------------ engine loops

        // Turbine core: harmonic compressor whine over low rumble and a thin air hiss.
        private static AudioClip BuildJetTurbine()
        {
            float lp = 0f, brown = 0f, slow = 0f;
            return SynthLoop("Jet turbine loop", 2f, .14f, (t, noise) =>
            {
                float w = Tau * t;
                float wobble = 1f + .0025f * Mathf.Sin(w * 3f) + .0012f * Mathf.Sin(w * 7f);
                float tone = Mathf.Sin(w * 420f * wobble) * .34f +
                    Mathf.Sin(w * 630f * wobble + .4f) * .22f +
                    Mathf.Sin(w * 840f + 1.1f) * .15f +
                    Mathf.Sin(w * 1260f + .3f) * .08f;
                float air = noise - lp;
                lp += .22f * (noise - lp);
                brown = brown * .996f + noise * .04f;
                slow += .004f * (noise - slow);
                float rumble = brown * 2.6f + slow * 3.4f;
                return tone * .48f + air * .25f + rumble * .40f;
            });
        }

        // Exhaust roar: broadband growl with combustion harmonics and slow flicker.
        private static AudioClip BuildJetRoar()
        {
            float lp1 = 0f, lp2 = 0f, brown = 0f;
            return SynthLoop("Jet exhaust roar", 2f, .14f, (t, noise) =>
            {
                lp1 += .06f * (noise - lp1);
                lp2 += .012f * (noise - lp2);
                brown = brown * .995f + noise * .05f;
                float flicker = .82f + .18f * Mathf.Sin(Tau * 17f * t) * Mathf.Sin(Tau * 3f * t);
                float growl = (lp1 * 2.1f + lp2 * 4.0f + brown * 1.9f) * flicker;
                float fire = Mathf.Sin(Tau * 55f * t) * .30f +
                    Mathf.Sin(Tau * 110f * t + .5f) * .21f +
                    Mathf.Sin(Tau * 165f * t + 1.2f) * .14f +
                    Mathf.Sin(Tau * 220f * t + .2f) * .08f;
                float am = .78f + .22f * Mathf.Sin(Tau * 9f * t);
                return SoftClip(growl * .95f + fire * am * .55f, .3f) * .92f;
            });
        }

        // Afterburner bed: dense bright noise, sub flutter and a rising scream harmonic.
        private static AudioClip BuildJetBurner()
        {
            float lp = 0f, hiss = 0f, brown = 0f;
            return SynthLoop("Jet afterburner loop", 2f, .16f, (t, noise) =>
            {
                float high = noise - lp;
                lp += .18f * (noise - lp);
                hiss += .55f * (high - hiss);
                brown = brown * .994f + noise * .055f;
                float flutter = .74f + .20f * Mathf.Sin(Tau * 11f * t) + .12f * Mathf.Sin(Tau * 23f * t + .7f);
                float roar = brown * 2.8f + hiss * .75f + lp * .85f;
                float scream = Mathf.Sin(Tau * 96f * t) * .22f + Mathf.Sin(Tau * 192f * t + .7f) * .11f;
                return SoftClip((roar * flutter + scream * .5f) * .92f, .35f);
            });
        }

        // Slipstream: soft filtered wind that rises with airspeed.
        private static AudioClip BuildJetWind()
        {
            float lp1 = 0f, lp2 = 0f;
            return SynthLoop("Jet slipstream loop", 2f, .2f, (t, noise) =>
            {
                lp1 += .10f * (noise - lp1);
                lp2 += .018f * (lp1 - lp2);
                float swirl = .62f + .38f * Mathf.Sin(Tau * 1f * t + .4f) * Mathf.Sin(Tau * .5f * t);
                return (lp1 * .95f + lp2 * 1.5f + (noise - lp1) * .12f) * swirl;
            });
        }

        // V8 burble for the Vela GT: half-order lope, 38 Hz firing stack and intake grit.
        // Pitch is driven by the car's pseudo gearbox.
        private static AudioClip BuildVelaEngine()
        {
            float lp1 = 0f, lp2 = 0f, brown = 0f;
            return SynthLoop("Vela V8 engine loop", 2f, .12f, (t, noise) =>
            {
                lp1 += .075f * (noise - lp1);
                lp2 += .016f * (noise - lp2);
                brown = brown * .994f + noise * .05f;
                const float f0 = 38f;
                float growl = Mathf.Sin(Tau * f0 * t) * .40f +
                    Mathf.Sin(Tau * f0 * 2f * t + .6f) * .26f +
                    Mathf.Sin(Tau * f0 * 3f * t + 1.3f) * .17f +
                    Mathf.Sin(Tau * f0 * 4f * t + .9f) * .10f +
                    Mathf.Sin(Tau * f0 * 6f * t + .2f) * .06f;
                float lope = Mathf.Sin(Tau * 19f * t) * .55f + Mathf.Sin(Tau * 9.5f * t + .4f) * .28f;
                float misfire = .86f + .14f * Mathf.Sin(Tau * 7f * t) * Mathf.Sin(Tau * 2.5f * t);
                float grit = lp1 * 5.2f + lp2 * 5.0f + brown * 1.3f;
                return SoftClip((growl * .52f + lope * .24f) * misfire + grit * .5f, .3f);
            });
        }

        // Tyre and wind rush for the Vela GT, scaled by road speed.
        private static AudioClip BuildVelaRoad()
        {
            float lp1 = 0f, lp2 = 0f;
            return SynthLoop("Vela road and wind loop", 2f, .2f, (t, noise) =>
            {
                lp1 += .12f * (noise - lp1);
                lp2 += .03f * (lp1 - lp2);
                float swell = .7f + .3f * Mathf.Sin(Tau * .5f * t) * Mathf.Sin(Tau * 1f * t + .3f);
                return ((lp1 - lp2) * .8f + lp1 * .9f + (noise - lp1) * .18f) * swell;
            });
        }
    }
}
