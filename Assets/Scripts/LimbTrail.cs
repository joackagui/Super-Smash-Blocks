using UnityEngine;

// The streak that follows a fist or foot during an attack, so the move reads even when
// it misses. It lives on a child of the hitbox, at the center of its hit sphere.
public class LimbTrail : MonoBehaviour
{
    private TrailRenderer trail;
    private Color color;
    private float stopAt = -1f;
    private float popAt = -1f;

    public static LimbTrail For(Hitbox hitbox, Color color)
    {
        Transform limb = hitbox.transform;
        Transform existing = limb.Find("Swoosh");
        LimbTrail lt = existing != null ? existing.GetComponent<LimbTrail>() : null;
        if (lt == null)
        {
            GameObject go = new GameObject("Swoosh");
            go.transform.SetParent(limb, false);
            SphereCollider sphere = hitbox.GetComponent<SphereCollider>();
            if (sphere != null) go.transform.localPosition = sphere.center;
            lt = go.AddComponent<LimbTrail>();
            lt.Build();
        }
        lt.color = color;
        lt.ApplyColor();
        return lt;
    }

    private void Build()
    {
        trail = gameObject.AddComponent<TrailRenderer>();
        trail.time = 0.2f;
        trail.minVertexDistance = 0.03f;
        trail.widthMultiplier = 0.45f;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.numCapVertices = 2;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;
        Material m = SonicWave.MakeLineMaterial();
        if (m != null) trail.sharedMaterial = m;
        OwnedMaterials.Own(gameObject, m);
    }

    private void ApplyColor()
    {
        if (trail == null) return;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.4f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a * 0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
    }

    // Starts the streak for emitSeconds and shows the pop after popDelay seconds.
    public void Show(float emitSeconds, float popDelay)
    {
        if (trail == null) return;
        trail.Clear();
        trail.emitting = true;
        stopAt = Time.time + Mathf.Max(0.02f, emitSeconds);
        popAt = popDelay >= 0f ? Time.time + popDelay : -1f;
    }

    void Update()
    {
        if (stopAt > 0f && Time.time >= stopAt)
        {
            stopAt = -1f;
            if (trail != null) trail.emitting = false;
        }
        if (popAt > 0f && Time.time >= popAt)
        {
            popAt = -1f;
            SwooshPop.Create(transform.position, color);
        }
    }

    void OnDisable()
    {
        stopAt = -1f;
        popAt = -1f;
        if (trail != null) { trail.emitting = false; trail.Clear(); }
    }
}
