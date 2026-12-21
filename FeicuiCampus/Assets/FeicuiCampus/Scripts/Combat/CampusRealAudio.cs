using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// Optional layer of real CC0 field recordings that sit on top of (or replace) the
    /// procedurally synthesised audio. Every clip is loaded from Resources/Audio/Real and
    /// is strictly optional: if a file was not imported, callers fall back to the synth.
    /// Keeping access centralised means the rest of the game never touches Resources paths.
    /// </summary>
    public static class CampusRealAudio
    {
        private const string Root = "Audio/Real/";

        // One stable key per recording; matches transcode.py output names.
        public const string ExpCannon = "exp_cannon";
        public const string ExpLarge = "exp_large";
        public const string ExpNuke = "exp_nuke";
        public const string ExpShockwave = "exp_shockwave";
        public const string GunArtillery = "gun_artillery";
        public const string GunRocket = "gun_rocket";
        public const string DebsCollapse = "debs_collapse";
        public const string DebsDebris = "debs_debris";
        public const string DebsGlass = "debs_glass";
        public const string EngJetCockpit = "eng_jet_cockpit";
        public const string EngJetCruise = "eng_jet_cruise";
        public const string EngJetBurner = "eng_jet_burner";
        public const string EngV8Rev = "eng_v8_rev";
        public const string EngV8Idle = "eng_v8_idle";
        public const string AmbCrowd = "amb_crowd";
        public const string AmbPark = "amb_park";
        public const string AmbWind = "amb_wind";

        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        private static bool scanned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            cache.Clear();
            scanned = false;
        }

        /// <summary>Returns the loaded clip, or null when the recording is absent.</summary>
        public static AudioClip Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (cache.TryGetValue(key, out AudioClip clip)) return clip;
            // Resources.Load is cheap but still touches disk the first time; log only once so a
            // missing pack is diagnosable in the verification route without spamming every shot.
            clip = Resources.Load<AudioClip>(Root + key);
            cache[key] = clip;
            if (!clip && !scanned)
            {
                scanned = true;
                Debug.Log("CampusRealAudio: no CC0 recordings found under Resources/" + Root +
                          " - running synthesis-only fallback.");
            }
            return clip;
        }

        public static bool Has(string key) => Get(key) != null;

        /// <summary>Total number of distinct recordings actually available, for diagnostics.</summary>
        public static int AvailableCount
        {
            get
            {
                string[] keys = { ExpCannon, ExpLarge, ExpNuke, ExpShockwave, GunArtillery, GunRocket,
                    DebsCollapse, DebsDebris, DebsGlass, EngJetCockpit, EngJetCruise, EngJetBurner,
                    EngV8Rev, EngV8Idle, AmbCrowd, AmbPark, AmbWind };
                int n = 0;
                foreach (string key in keys) if (Has(key)) n++;
                return n;
            }
        }
    }
}
