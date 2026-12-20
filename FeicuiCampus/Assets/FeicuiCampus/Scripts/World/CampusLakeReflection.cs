using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FeicuiCampus
{
    [DefaultExecutionOrder(250)]
    internal sealed class CampusLakeReflection : MonoBehaviour
    {
        private const int WaterLayer = 1 << 4;
        private const int UiLayer = 1 << 5;
        private const float Level = CampusLayout.WaterHeight;
        private static readonly int ReflectionTexture = Shader.PropertyToID("_LakeReflectionTexture");
        private static readonly int ReflectionMatrix = Shader.PropertyToID("_LakeReflectionMatrix");
        private static readonly int ReflectionAmount = Shader.PropertyToID("_LakeReflectionAmount");

        private readonly UniversalRenderPipeline.SingleCameraRequest _request = new();
        private readonly Plane[] _planes = new Plane[6];
        private readonly List<Bounds> _tiles = new();
        private Camera _view, _mirror;
        private Material _water;
        private RenderTexture _reflection;
        private Vector3 _lastPosition, _lastLight;
        private Quaternion _lastRotation;
        private float _lastFov, _lastAspect, _lastRender, _nextCheck, _resizeAfter, _amount;
        private bool _lastHigh;

        internal static void Create(Transform outside, Camera view, Material water)
        {
            if (!view || !water || !water.HasProperty(ReflectionAmount)) return;
            var reflector = CampusGeometry.Child(outside, "Lake · reflected shoreline").AddComponent<CampusLakeReflection>();
            reflector._view = view;
            reflector._water = water;
            reflector.CacheLakeFootprint();
        }

        private void CacheLakeFootprint()
        {
            // The lake is long and curved. Its overall AABB covers whole blocks of dry land.
            // One conservative signed-distance test per tile at setup, never per vertex or frame.
            const float size = 12f;
            Rect lake = CampusSitePlan.LakeBounds;
            for (float z = lake.yMin + size * .5f; z < lake.yMax + size * .5f; z += size)
            for (float x = lake.xMin + size * .5f; x < lake.xMax + size * .5f; x += size)
            {
                var center = new Vector3(x, Level, z);
                if (CampusLayout.LakeDistance(center) <= size * .708f)
                    _tiles.Add(new Bounds(center, new Vector3(size, .2f, size)));
            }
        }

        private float VisibleWeight(Vector3 eye, bool high)
        {
            float above = eye.y - Level;
            if (above <= .15f) return 0f;
            float limit = high ? 80f : 54f;
            Rect lake = CampusSitePlan.LakeBounds;
            if (eye.x < lake.xMin - limit || eye.x > lake.xMax + limit ||
                eye.z < lake.yMin - limit || eye.z > lake.yMax + limit) return 0f;

            GeometryUtility.CalculateFrustumPlanes(_view, _planes);
            eye.y = Level;
            float nearest = limit * limit;
            foreach (var tile in _tiles)
            {
                float distance = (tile.center - eye).sqrMagnitude;
                if (distance < nearest && GeometryUtility.TestPlanesAABB(_planes, tile))
                    nearest = distance;
            }
            float distanceFade = Mathf.InverseLerp(limit, high ? 38f : 25f, Mathf.Sqrt(nearest));
            return Mathf.SmoothStep(0f, 1f, distanceFade)
                 * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .8f, above));
        }

        private void LateUpdate()
        {
            if (!_view || !_view.isActiveAndEnabled || !_water || _view.pixelWidth < 1 || _view.pixelHeight < 1
                || (_view.cullingMask & WaterLayer) == 0)
            {
                Hide();
                return;
            }
            float now = Time.unscaledTime;
            bool visible = _amount > 0f;
            if (Time.timeScale <= 0f || (!visible && now < _nextCheck) || RenderPipelineManager.currentPipeline == null)
                return;

            bool high = CampusRuntimeVisualQuality.High;
            Vector3 eye = _view.transform.position;
            Quaternion rotation = _view.transform.rotation;
            Light sun = RenderSettings.sun;
            Vector3 light = sun ? sun.transform.forward : Vector3.zero;
            float travel = (eye - _lastPosition).sqrMagnitude;
            float turn = Quaternion.Angle(rotation, _lastRotation);
            float zoom = Mathf.Abs(_view.fieldOfView - _lastFov);
            bool cut = high != _lastHigh || light != _lastLight || travel > 16f || turn > 15f || zoom > 5f;
            if (!cut && now < _nextCheck) return;

            // Bound both dimensions with a single scale, including wide and portrait windows.
            float scale = high ? .5f : 1f / 3f;
            scale = Mathf.Min(scale, (high ? 1152f : 672f) / _view.pixelWidth);
            scale = Mathf.Min(scale, (high ? 720f : 420f) / _view.pixelHeight);
            int width = Mathf.Max(8, Mathf.RoundToInt(_view.pixelWidth * scale));
            int height = Mathf.Max(8, Mathf.RoundToInt(_view.pixelHeight * scale));
            // During a live window drag, reuse the target between resizes. Never delay a tier change or a lost RT.
            bool resize = !_reflection || !_reflection.IsCreated() || ((now >= _resizeAfter || high != _lastHigh)
                && (_reflection.width != width || _reflection.height != height));
            bool moving = travel > .0016f || turn > .3f || zoom > .15f || !Mathf.Approximately(_lastAspect, _view.aspect);
            _nextCheck = now + (high ? 1f / 24f : 1f / 12f);
            if (visible && !cut && !resize && !moving && now - _lastRender < (high ? .25f : .5f)) return;

            float weight = VisibleWeight(eye, high);
            if (weight <= .001f)
            {
                Hide();
                _nextCheck = now + .1f;
                return;
            }
            if (!_mirror) CreateMirror();
            if (resize)
            {
                if (!Allocate(width, height)) return;
                _resizeAfter = now + .2f;
            }
            RenderReflection(high);
            _lastPosition = eye;
            _lastRotation = rotation;
            _lastFov = _view.fieldOfView;
            _lastAspect = _view.aspect;
            _lastLight = light;
            _lastHigh = high;
            _lastRender = now;
            _amount = weight;
            _water.SetFloat(ReflectionAmount, weight);
        }

        private void CreateMirror()
        {
            _mirror = CampusGeometry.Child(transform, "Shoreline mirror camera").AddComponent<Camera>();
            _mirror.enabled = false;
            _mirror.cameraType = CameraType.Reflection;
            _mirror.clearFlags = CameraClearFlags.Skybox;
            _mirror.allowHDR = true;
            _mirror.allowMSAA = false;
            _mirror.useOcclusionCulling = false;
            CampusSceneryBudget.SetRanges(_mirror, true);
            var data = _mirror.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
        }

        private bool Allocate(int width, int height)
        {
            ReleaseTexture();
            if (!RenderPipeline.SupportsRenderRequest(_mirror, _request))
            {
                Debug.LogWarning("Current pipeline cannot render the lake's URP SingleCameraRequest. Using sky tint.", this);
                enabled = false;
                return false;
            }

            // LakeWater reads RGB only at LOD 0.55–1.35. Three levels suffice for trilinear sampling.
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)
                ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGBHalf;
            var descriptor = new RenderTextureDescriptor(width, height, format, 24, 3, RenderTextureReadWrite.Linear)
            {
                useMipMap = true,
                autoGenerateMips = false
            };
            _reflection = new RenderTexture(descriptor)
            {
                name = "Lake shoreline reflection",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!_reflection.Create())
            {
                Debug.LogError($"Failed to create the {width}×{height} {format} lake reflection texture.", this);
                enabled = false;
                return false;
            }
            _request.destination = _reflection;
            return true;
        }

        private void RenderReflection(bool high)
        {
            Matrix4x4 reflect = Matrix4x4.Scale(new Vector3(1f, -1f, 1f));
            reflect.m13 = 2f * Level;
            Transform source = _view.transform;
            _mirror.transform.SetPositionAndRotation(reflect.MultiplyPoint3x4(source.position),
                Quaternion.LookRotation(reflect.MultiplyVector(source.forward), reflect.MultiplyVector(-source.up)));
            Matrix4x4 view = _view.worldToCameraMatrix * reflect;
            _mirror.worldToCameraMatrix = view;
            _mirror.cullingMask = _view.cullingMask & ~(WaterLayer | UiLayer);
            _mirror.nearClipPlane = _view.nearClipPlane;
            _mirror.farClipPlane = Mathf.Min(_view.farClipPlane, high ? 460f : 310f);
            _mirror.aspect = _view.aspect;
            // Allow wave distortion and small camera turns to sample past the main viewport.
            _mirror.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(1.10f * Mathf.Tan(.5f * Mathf.Deg2Rad * _view.fieldOfView));
            _mirror.ResetProjectionMatrix();
            // Oblique clipping tilts the far plane too. Cull against the original finite frustum.
            _mirror.cullingMatrix = _mirror.projectionMatrix * view;
            Vector3 point = view.MultiplyPoint3x4(Vector3.up * (Level + .025f));
            Vector3 normal = view.MultiplyVector(Vector3.up).normalized;
            var clip = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal));
            Matrix4x4 projection = _mirror.CalculateObliqueMatrix(clip);
            _mirror.projectionMatrix = projection;

            bool inverted = GL.invertCulling;
            var previous = RenderTexture.active;
            bool submitted = false;
            try
            {
                GL.invertCulling = !inverted;
                RenderPipeline.SubmitRenderRequest(_mirror, _request);
                submitted = true;
            }
            finally
            {
                GL.invertCulling = inverted;
                _mirror.targetTexture = null;
                RenderTexture.active = previous;
                // Discard any partial frame. The original exception propagates to the console.
                if (!submitted) enabled = false;
            }
            _reflection.GenerateMips();
            _water.SetTexture(ReflectionTexture, _reflection);
            _water.SetMatrix(ReflectionMatrix, GL.GetGPUProjectionMatrix(projection, true) * view);
        }

        private void Hide()
        {
            if (_water && _amount > 0f) _water.SetFloat(ReflectionAmount, 0f);
            _amount = 0f;
            if (_reflection && Time.unscaledTime - _lastRender > 3f) ReleaseTexture();
        }

        private void OnDisable()
        {
            _nextCheck = 0f;
            ReleaseTexture();
        }

        private void ReleaseTexture()
        {
            _request.destination = null;
            _amount = 0f;
            if (!_reflection) return;
            if (_water)
            {
                _water.SetFloat(ReflectionAmount, 0f);
                _water.SetTexture(ReflectionTexture, null);
            }
            _reflection.Release();
            Destroy(_reflection);
            _reflection = null;
        }
    }
}
