using UnityEngine;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    // Runtime-synthesised engine sound for the player fighter. Four loops follow the jet:
    //   turbine  - compressor whine, always audible once the pilot is seated
    //   roar     - low exhaust growl that rises with throttle and airspeed
    //   burner   - afterburner bed, only while boosting (plus an ignition kick on light-off)
    //   wind     - slipstream rush that builds with speed
    // Everything fades to silence when the aircraft is parked, and spools back up on entry.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(60)]
    public sealed class CampusJetAudio : MonoBehaviour
    {
        private const float MaxAirSpeed = 235f; // BoostSpeed, normalises wind and power

        private CampusFighterJet jet;
        private AudioSource turbine, roar, burner, wind, oneShot;
        private AudioSource realCockpit, realCruise, realBurner; // optional CC0 field recordings
        private float power, burnerLevel, windLevel;
        private bool boosting;

        internal void Bind(CampusFighterJet owner)
        {
            jet = owner;
            turbine = MakeLoop("Turbine whine", CampusCombatAudio.JetTurbine, 7f, 240f, 30);
            roar = MakeLoop("Exhaust roar", CampusCombatAudio.JetRoar, 7f, 240f, 30);
            burner = MakeLoop("Afterburner", CampusCombatAudio.JetBurner, 9f, 300f, 35);
            wind = MakeLoop("Slipstream", CampusCombatAudio.JetWind, 6f, 220f, 45);

            // Real recordings layer on top of the synth bed. All are optional; a missing pack
            // simply leaves these sources null and the original synthesised jet is unchanged.
            AudioClip cockpit = CampusCombatAudio.RealJetCockpit;
            AudioClip cruise = CampusCombatAudio.RealJetCruise;
            AudioClip realBurnerClip = CampusCombatAudio.RealJetBurner;
            if (cockpit) realCockpit = MakeLoop("Real cockpit loop", cockpit, 7f, 240f, 28);
            if (cruise) realCruise = MakeLoop("Real turbofan loop", cruise, 7f, 240f, 29);
            if (realBurnerClip) realBurner = MakeLoop("Real afterburner loop", realBurnerClip, 9f, 300f, 33);

            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            oneShot.loop = false;
            oneShot.spatialBlend = 1f;
            oneShot.rolloffMode = AudioRolloffMode.Linear;
            oneShot.minDistance = 7f;
            oneShot.maxDistance = 260f;
            oneShot.dopplerLevel = 0f;
            oneShot.priority = 30;
        }

        private AudioSource MakeLoop(string label, AudioClip clip, float minDistance, float maxDistance, int priority)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.spread = 35f;
            source.priority = priority;
            source.clip = clip;
            source.volume = 0f;
            source.pitch = 1f;
            if (clip && isActiveAndEnabled) source.Play();
            return source;
        }

        private void OnEnable()
        {
            Restart(turbine);
            Restart(roar);
            Restart(burner);
            Restart(wind);
            Restart(realCockpit);
            Restart(realCruise);
            Restart(realBurner);
        }

        private static void Restart(AudioSource source)
        {
            if (source && source.clip && !source.isPlaying) source.Play();
        }

        private void LateUpdate()
        {
            if (!jet || !turbine) return;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (dt <= 0f) return;

            bool occupied = jet.IsOccupied;
            float throttle = occupied ? jet.ThrottleInput : 0f;
            bool grounded = jet.Grounded;
            bool boost = occupied && jet.Boosting;
            float speed01 = Mathf.Clamp01(jet.SpeedMps / MaxAirSpeed);

            // Engine drive: idle on the ground, cruise in the air, extra push on afterburner.
            float targetPower;
            if (!occupied) targetPower = 0f;
            else if (grounded) targetPower = .16f + .24f * throttle + .10f * speed01;
            else targetPower = .42f + .26f * throttle + .20f * speed01 + (boost ? .12f : 0f);
            targetPower = Mathf.Clamp01(targetPower);
            power = Mathf.MoveTowards(power, targetPower, dt * (targetPower > power ? .55f : .32f));

            burnerLevel = Mathf.MoveTowards(burnerLevel, boost ? 1f : 0f, dt * (boost ? 6f : 2.6f));
            windLevel = Mathf.MoveTowards(windLevel, occupied ? speed01 * (grounded ? .45f : 1f) : 0f, dt * 1.4f);

            if (boost && !boosting && oneShot)
                oneShot.PlayOneShot(CampusCombatAudio.BoostIgnite, .8f);
            boosting = boost;

            // Gate by power so the spool-down from a seated pilot reaches true silence.
            float audible = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(power * 8f));
            bool hasCockpit = realCockpit;
            bool hasCruise = realCruise;

            // When a real recording is present it carries the body; the synthetic turbine/roar
            // drop to a quiet sub-bed so the two do not phase-stack into a muddy roar.
            float synthScale = (hasCockpit || hasCruise) ? .34f : 1f;
            turbine.pitch = .68f + .58f * power + .10f * burnerLevel;
            turbine.volume = audible * (.06f + .38f * power) * synthScale;
            roar.pitch = .66f + .56f * power + .06f * burnerLevel;
            roar.volume = (audible * (.27f * power) + .12f * burnerLevel) * synthScale;
            burner.pitch = .92f + .28f * speed01;
            burner.volume = (realBurner ? .12f : .38f) * burnerLevel;
            wind.pitch = .72f + .55f * speed01;
            wind.volume = .28f * windLevel * windLevel;

            // Cockpit loop follows throttle/power with a mild pitch shift; the long turbofan
            // loop fades in only once airborne so ground idle stays crisp.
            if (realCockpit)
            {
                realCockpit.pitch = .82f + .34f * power;
                realCockpit.volume = audible * (.10f + .46f * power);
            }
            if (realCruise)
            {
                float cruise = Mathf.SmoothStep(0f, 1f, power) * (grounded ? .22f : 1f);
                realCruise.pitch = .86f + .24f * power + .05f * burnerLevel;
                realCruise.volume = audible * .40f * cruise;
            }
            if (realBurner)
            {
                realBurner.pitch = .94f + .22f * speed01;
                realBurner.volume = .52f * burnerLevel;
            }
        }
    }
}
