using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    internal sealed class CampusStreetlights : MonoBehaviour
    {
        private const int PoolSize = 8;
        private readonly List<Vector3> _positions = new List<Vector3>();
        private readonly Light[] _lights = new Light[PoolSize];
        private readonly int[] _nearest = new int[PoolSize];
        private readonly float[] _distance = new float[PoolSize];
        private int _period;
        private float _nextUpdate;
        public int LitCount { get; private set; }

        public void Add(Vector3 worldPosition) => _positions.Add(worldPosition);

        public void UpdateLights(int period, Vector3 playerPosition)
        {
            if (period == _period && Time.unscaledTime < _nextUpdate) return;
            _period = period;
            _nextUpdate = Time.unscaledTime + .12f;
            for (int i = 0; i < PoolSize; ++i)
            {
                _nearest[i] = -1;
                _distance[i] = 51f * 51f;
            }
            if (period > 0)
            {
                for (int candidate = 0; candidate < _positions.Count; ++candidate)
                {
                    float squared = (_positions[candidate] - playerPosition).sqrMagnitude;
                    for (int rank = 0; rank < PoolSize; ++rank)
                    {
                        if (squared >= _distance[rank]) continue;
                        for (int later = PoolSize - 1; later > rank; --later)
                        {
                            _distance[later] = _distance[later - 1];
                            _nearest[later] = _nearest[later - 1];
                        }
                        _distance[rank] = squared;
                        _nearest[rank] = candidate;
                        break;
                    }
                }
            }
            LitCount = 0;
            for (int slot = 0; slot < PoolSize; ++slot)
            {
                int candidate = _nearest[slot];
                if (candidate < 0)
                {
                    if (_lights[slot]) _lights[slot].enabled = false;
                    continue;
                }
                if (!_lights[slot])
                {
                    var instance = CampusGeometry.Child(transform, "Nearby street light " + slot).AddComponent<Light>();
                    instance.type = LightType.Spot;
                    instance.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    instance.color = CampusMaterials.Paint("FFDEB5");
                    instance.range = 16.5f;
                    instance.innerSpotAngle = 70f;
                    instance.spotAngle = 111f;
                    instance.shadows = slot < 2 ? LightShadows.Soft : LightShadows.None;
                    instance.shadowStrength = .65f;
                    instance.shadowNormalBias = .5f;
                    _lights[slot] = instance;
                }
                Light source = _lights[slot];
                source.transform.position = _positions[candidate];
                // Taper the last part of the pool's reach instead of popping a cone into view.
                float fade = Mathf.InverseLerp(51f, 24f, Mathf.Sqrt(_distance[slot]));
                source.intensity = (period == 2 ? 62f : 31f) * Mathf.SmoothStep(0f, 1f, fade);
                source.enabled = true;
                ++LitCount;
            }
        }
    }
}
