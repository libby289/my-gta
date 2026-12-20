using UnityEngine;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    // Runtime-synthesised V8 sound for the Vela GT sports car. A six-band pseudo gearbox drives
    // engine rpm (pitch) and load (volume) so each shift drops the revs, with tyre/wind rush
    // added on top. The electric campus shuttles keep their quiet motor cue from CampusSound.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(60)]
    public sealed class CampusVehicleAudio : MonoBehaviour
    {
        private static readonly float[] GearTops = { 24f, 48f, 78f, 112f, 152f, 200f };

        private CampusVehicle car;
        private AudioSource engine, road;
        private int gear;
        private float rpm, load, roadSpeed;

        internal void Bind(CampusVehicle vehicle)
        {
            car = vehicle;
            if (!car.IsCombustion)
            {
                enabled = false;
                return;
            }
            engine = MakeLoop("Vela engine", CampusCombatAudio.VelaEngine, 4f, 110f, 35);
            road = MakeLoop("Vela road rush", CampusCombatAudio.VelaRoad, 4f, 80f, 60);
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
            source.spread = 30f;
            source.priority = priority;
            source.clip = clip;
            source.volume = 0f;
            source.pitch = 1f;
            if (clip && isActiveAndEnabled) source.Play();
            return source;
        }

        private void OnEnable()
        {
            if (engine && engine.clip && !engine.isPlaying) engine.Play();
            if (road && road.clip && !road.isPlaying) road.Play();
        }

        private void LateUpdate()
        {
            if (!car || !engine) return;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (dt <= 0f) return;

            bool driving = car.EngineAudible;
            float pedal = driving ? Mathf.Clamp01(Mathf.Abs(car.ThrottleInput)) : 0f;
            float speed = Mathf.Max(0f, car.SpeedKph);

            if (!driving) gear = 0;
            else
            {
                while (gear < GearTops.Length - 1 && speed > GearTops[gear] * 1.04f) gear++;
                while (gear > 0 && speed < GearTops[gear - 1] * .9f) gear--;
            }
            int top = Mathf.Clamp(gear, 0, GearTops.Length - 1);
            float lo = top == 0 ? 0f : GearTops[top - 1];
            float band = Mathf.Clamp01((speed - lo) / Mathf.Max(1f, GearTops[top] - lo));

            // Idle around a quarter rev; revs climb through the gear, throttle adds extra load
            // (strongest from standstill, milder near the red line), then the shift drops them.
            float targetRpm = driving
                ? Mathf.Clamp(.24f + .58f * band + pedal * Mathf.Lerp(.30f, .10f, band), .24f, 1f)
                : 0f;
            rpm = Mathf.MoveTowards(rpm, targetRpm, dt * (targetRpm > rpm ? 2.4f : 3.8f));
            load = Mathf.MoveTowards(load, pedal, dt * 3f);

            float speed01 = Mathf.Clamp01(speed / CampusVehicle.VelaTopSpeedKph);
            roadSpeed = Mathf.MoveTowards(roadSpeed, driving ? speed01 : 0f, dt * 1.5f);

            float audible = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rpm * 6f));
            engine.pitch = .62f + 1.28f * rpm + .06f * load;
            engine.volume = audible * (.12f + .30f * rpm + .10f * load);
            road.pitch = .78f + .42f * speed01;
            road.volume = .30f * roadSpeed * roadSpeed;
        }
    }
}
