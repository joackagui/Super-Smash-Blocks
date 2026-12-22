using UnityEngine;

// Small movements that make the stage scenery feel alive: cop lights blinking,
// a searchlight sweeping, bubbles rising out of the ACE vats, the Ferris wheel
// and carousel turning, coaster carts riding the track. Scenery only.
public class SceneryMotion : MonoBehaviour
{
    public enum Kind
    {
        Spin,     // turn around an axis at a steady speed
        Sweep,    // swing back and forth around an axis
        Bob,      // move up and down
        Blink,    // two lights take turns (cop car, ambulance)
        Rise,     // float up, then start again from the bottom (bubbles, smoke)
        Coaster,  // ride along a wavy track and loop back to the start
        Upright,  // stay level while the parent turns (Ferris wheel cars)
    }

    public Kind kind;
    public Vector3 axis = Vector3.up;
    public float speed = 30f;
    public float amplitude = 30f;
    public float frequency = 0.3f;
    public float phase;

    // Blink
    public Renderer lightA;
    public Renderer lightB;

    // Rise
    public float riseHeight = 2f;
    public float growTo = 1f;

    // Coaster: y = trackY + trackWave * sin(x * trackK)
    public float minX = -60f;
    public float maxX = 60f;
    public float trackY = 7f;
    public float trackWave = 2.5f;
    public float trackK = 0.12f;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private Vector3 startScale;
    private Quaternion uprightRotation;

    private void Awake()
    {
        startPosition = transform.localPosition;
        startRotation = transform.localRotation;
        startScale = transform.localScale;
        uprightRotation = transform.rotation;
    }

    public static float TrackY(float x, float trackY, float wave, float k)
    {
        return trackY + wave * Mathf.Sin(x * k);
    }

    private void Update()
    {
        float t = Time.time;
        switch (kind)
        {
            case Kind.Spin:
                transform.localRotation = startRotation * Quaternion.AngleAxis((t * speed + phase) % 360f, axis);
                break;

            case Kind.Sweep:
                transform.localRotation = startRotation *
                    Quaternion.AngleAxis(Mathf.Sin((t * frequency + phase) * Mathf.PI * 2f) * amplitude, axis);
                break;

            case Kind.Bob:
                transform.localPosition = startPosition +
                    axis * (Mathf.Sin((t * frequency + phase) * Mathf.PI * 2f) * amplitude);
                break;

            case Kind.Blink:
            {
                bool first = Mathf.Repeat(t + phase, speed * 2f) < speed;
                if (lightA != null) lightA.enabled = first;
                if (lightB != null) lightB.enabled = !first;
                break;
            }

            case Kind.Rise:
            {
                float k = Mathf.Repeat(t * speed / Mathf.Max(0.01f, riseHeight) + phase, 1f);
                transform.localPosition = startPosition + Vector3.up * (k * riseHeight);
                // Grow on the way up, then pop near the top.
                float size = Mathf.Lerp(1f, growTo, k) * Mathf.Clamp01((1f - k) * 6f) * Mathf.Clamp01(k * 10f);
                transform.localScale = startScale * size;
                break;
            }

            case Kind.Coaster:
            {
                float span = maxX - minX;
                float x = minX + Mathf.Repeat(startPosition.x - minX + t * speed, span);
                float y = TrackY(x, trackY, trackWave, trackK);
                float slope = trackWave * trackK * Mathf.Cos(x * trackK);
                transform.localPosition = new Vector3(x, y, startPosition.z);
                transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan(slope) * Mathf.Rad2Deg);
                break;
            }
        }
    }

    private void LateUpdate()
    {
        if (kind == Kind.Upright) transform.rotation = uprightRotation;
    }
}
