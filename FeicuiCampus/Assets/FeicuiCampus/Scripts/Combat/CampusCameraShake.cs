using UnityEngine;

/// <summary>
/// Single owner of explosion camera shake. Runs after every camera rig in LateUpdate, adds a
/// decaying position/rotation delta on top of whatever transform the rig produced, and removes
/// exactly that delta again next frame (or on destroy) so the camera can never drift or fight
/// another shake source.
/// </summary>
[DefaultExecutionOrder(320)]
public sealed class CampusCameraShake : MonoBehaviour
{
    private static CampusCameraShake instance;

    private Camera shakeCamera;
    private Vector3 appliedPosition;
    private Vector3 leftPosition;
    private Quaternion appliedRotation = Quaternion.identity;
    private Quaternion leftRotation = Quaternion.identity;
    private float peak;
    private float elapsed;
    private float duration;
    private bool active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => instance = null;

    /// <summary>Shake when an explosion happens at origin; falls off smoothly to zero at radius.</summary>
    public static void ShakeAt(Vector3 origin, float strength, float radius, float duration = .7f)
    {
        if (strength <= 0f || radius <= 0f || duration <= 0f) return;
        Camera view = Camera.main;
        float distance = view ? Vector3.Distance(view.transform.position, origin) : 0f;
        float falloff = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(distance / radius));
        if (falloff <= .01f) return;
        Shake(falloff * strength, duration);
    }

    /// <summary>Start a camera-space shake. A stronger running shake is never cut short.</summary>
    public static void Shake(float strength, float duration)
    {
        if (strength <= 0f || duration <= 0f) return;
        if (instance == null)
        {
            var host = new GameObject("Campus camera shake");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<CampusCameraShake>();
        }
        CampusCameraShake shake = instance;
        float running = shake.active ? shake.peak * Envelope(shake.elapsed, shake.duration) : 0f;
        if (shake.active && running >= strength) return;
        shake.peak = strength;
        shake.elapsed = 0f;
        shake.duration = duration;
        shake.active = true;
    }

    // Fast attack, exponential ring-down, soft tail cut: small shells feel like a quick punch,
    // the nuke rolls on for about three seconds.
    private static float Envelope(float t, float total)
    {
        if (t <= 0f || t >= total) return 0f;
        float attack = Mathf.Clamp01(t / .07f);
        float tau = Mathf.Max(.05f, total * .17f);
        float decay = Mathf.Exp(-Mathf.Max(0f, t - .07f) / tau);
        float cut = Mathf.Clamp01(1f - (t - total * .8f) / (total * .2f));
        return attack * decay * cut;
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        if (view != shakeCamera)
        {
            Undo();
            shakeCamera = view;
        }
        if (!shakeCamera)
        {
            active = false;
            return;
        }
        float dt = Time.deltaTime;
        if (active)
        {
            elapsed += dt;
            if (elapsed >= duration) active = false;
        }
        float amp = active ? peak * Envelope(elapsed, duration) : 0f;

        Transform cam = shakeCamera.transform;
        Undo();
        if (amp > .0005f)
        {
            float now = Time.time;
            float s1 = Mathf.Sin(now * 71.3f) + .6f * Mathf.Sin(now * 113.7f + 1.3f);
            float s2 = Mathf.Sin(now * 83.1f + 2.1f) + .6f * Mathf.Sin(now * 127.9f + .4f);
            float s3 = Mathf.Sin(now * 67.7f + 4.2f);
            float r1 = Mathf.Sin(now * 59.3f + .7f) + .5f * Mathf.Sin(now * 97.1f);
            float r2 = Mathf.Sin(now * 53.9f + 2.9f) + .5f * Mathf.Sin(now * 89.3f + 1.1f);
            Vector3 offset = cam.rotation * new Vector3(s1 * .3f * amp, s2 * .36f * amp, s3 * .12f * amp);
            Quaternion twist = Quaternion.Euler(r1 * 1.5f * amp, r2 * 1.7f * amp, s3 * 1.1f * amp);
            cam.position += offset;
            cam.rotation *= twist;
            appliedPosition = offset;
            appliedRotation = twist;
        }
        leftPosition = cam.position;
        leftRotation = cam.rotation;
    }

    private void Undo()
    {
        if (!shakeCamera) return;
        Transform cam = shakeCamera.transform;
        bool stillApplied = appliedPosition != Vector3.zero &&
            (cam.position - leftPosition).sqrMagnitude < .000001f &&
            Quaternion.Angle(cam.rotation, leftRotation) < .001f;
        if (stillApplied)
        {
            cam.position -= appliedPosition;
            cam.rotation *= Quaternion.Inverse(appliedRotation);
        }
        appliedPosition = Vector3.zero;
        appliedRotation = Quaternion.identity;
        leftPosition = cam.position;
        leftRotation = cam.rotation;
    }

    private void OnDestroy()
    {
        Undo();
        if (instance == this) instance = null;
    }
}
