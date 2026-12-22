using UnityEngine;

// Red Hood's side special (Persona 5 Joker's Eiha): where his gas grenade lands,
// a green cloud hangs for a moment and keeps hurting any opponent inside it,
// without making them flinch.
public class GasCloud : MonoBehaviour
{
    private Character owner;
    private float radius;
    private float endTime;
    private float tickInterval;
    private float tickDamage;
    private float nextTick;
    private float startTime;
    private Transform[] puffs;
    private Renderer[] puffRenderers;
    private Color color;

    public static GasCloud Create(Character owner, Vector3 position, float radius, float duration,
                                  float tickInterval, float tickDamage, Color color)
    {
        GameObject go = new GameObject("Gas Cloud");
        go.transform.position = position;
        GasCloud cloud = go.AddComponent<GasCloud>();
        cloud.owner = owner;
        cloud.radius = Mathf.Max(0.3f, radius);
        cloud.startTime = Time.time;
        cloud.endTime = Time.time + Mathf.Max(0.2f, duration);
        cloud.tickInterval = Mathf.Max(0.05f, tickInterval);
        cloud.tickDamage = tickDamage;
        cloud.nextTick = Time.time + cloud.tickInterval;
        cloud.color = color;
        cloud.Build();
        return cloud;
    }

    private void Build()
    {
        const int count = 7;
        puffs = new Transform[count];
        puffRenderers = new Renderer[count];
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            Vector3 offset = i == 0 ? Vector3.up * radius * 0.4f
                : new Vector3(Mathf.Cos(a) * radius * 0.55f, radius * 0.3f + Mathf.Sin(a * 2f) * radius * 0.2f, Mathf.Sin(a) * radius * 0.3f);
            GameObject p = SpecialVisuals.Shape(PrimitiveType.Sphere, transform, offset,
                Vector3.one * radius * (i == 0 ? 1.1f : 0.8f), color, true, "Puff");
            puffs[i] = p.transform;
            puffRenderers[i] = p.GetComponent<Renderer>();
        }
    }

    void Update()
    {
        if (Time.deltaTime <= 0f) return; // paused

        float life = endTime - startTime;
        float t = Mathf.Clamp01((Time.time - startTime) / life);
        // Swells in, wobbles, fades out at the end.
        float swell = Mathf.Min(1f, (Time.time - startTime) / 0.15f);
        float fade = t > 0.75f ? 1f - (t - 0.75f) / 0.25f : 1f;
        for (int i = 0; i < puffs.Length; i++)
        {
            if (puffs[i] == null) continue;
            float wobble = 1f + Mathf.Sin(Time.time * 5f + i) * 0.08f;
            float baseSize = radius * (i == 0 ? 1.1f : 0.8f);
            puffs[i].localScale = Vector3.one * baseSize * swell * wobble;
            SpecialVisuals.SetColor(puffRenderers[i], new Color(color.r, color.g, color.b, color.a * fade));
        }

        if (Time.time >= nextTick)
        {
            nextTick += tickInterval;
            Hurt();
        }

        if (Time.time >= endTime) Destroy(gameObject);
    }

    private void Hurt()
    {
        Vector3 center = transform.position + Vector3.up * radius * 0.4f;
        foreach (Character target in Character.AllFighters)
        {
            if (target == null || target == owner || target.IsDead) continue;
            Bounds b = target.BodyBounds;
            if (b.SqrDistance(center) > radius * radius) continue;
            target.TakeQuietDamage(tickDamage);
            SmashFx.HitSpark(b.ClosestPoint(center), 1f, 0f, color);
        }
    }
}
