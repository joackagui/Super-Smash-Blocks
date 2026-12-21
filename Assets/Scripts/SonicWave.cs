using System.Collections.Generic;
using UnityEngine;

// Batman's down special: a sound wave drawn as three arcs ")))" that travels forward,
// grows as it goes and fades out. Every fighter it touches is pushed away (once).
public class SonicWave : MonoBehaviour
{
    private const int ARC_COUNT = 3;
    private const int ARC_POINTS = 14;
    private const float ARC_HALF_ANGLE = 55f;
    private const float ARC_SPACING = 0.35f;

    private Character owner;
    private int direction;
    private float speed;
    private float range;
    private float startRadius;
    private float endRadius;
    private float damage;
    private AttackKnockback push;
    private Color color;
    private Vector3 start;
    private float travelled;
    private readonly LineRenderer[] arcs = new LineRenderer[ARC_COUNT];
    private readonly HashSet<Character> hit = new HashSet<Character>();

    public static void Spawn(Character owner, Vector3 origin, int direction, float speed, float range,
        float startRadius, float endRadius, float damage, AttackKnockback push, Color color)
    {
        GameObject go = new GameObject("Sonic Wave");
        go.transform.position = origin;
        SonicWave wave = go.AddComponent<SonicWave>();
        wave.owner = owner;
        wave.direction = direction >= 0 ? 1 : -1;
        wave.speed = Mathf.Max(1f, speed);
        wave.range = Mathf.Max(0.5f, range);
        wave.startRadius = startRadius;
        wave.endRadius = endRadius;
        wave.damage = damage;
        wave.push = push;
        wave.color = color;
        wave.start = origin;
        wave.CreateArcs();
        wave.Draw();
        wave.HitFighters();
    }

    // A material that shows see-through colors in any render pipeline (Sprites/Default is always in builds).
    public static Material MakeLineMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default");
        return shader != null ? new Material(shader) : null;
    }

    public static LineRenderer MakeLine(Transform parent, string name, int points, float width, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = points;
        line.widthMultiplier = width;
        line.numCapVertices = 4;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        if (material != null) line.sharedMaterial = material;
        return line;
    }

    private void CreateArcs()
    {
        Material material = MakeLineMaterial();
        OwnedMaterials.Own(gameObject, material);
        for (int i = 0; i < ARC_COUNT; i++)
        {
            arcs[i] = MakeLine(transform, "Arc " + i, ARC_POINTS, 0.14f - i * 0.03f, material);
        }
    }

    void Update()
    {
        travelled += speed * Time.deltaTime;
        transform.position = start + Vector3.right * direction * travelled;
        Draw();
        HitFighters();
        if (travelled >= range) Destroy(gameObject);
    }

    private float Progress => Mathf.Clamp01(travelled / range);
    private float Radius => Mathf.Lerp(startRadius, endRadius, Progress);

    private void Draw()
    {
        float radius = Radius;
        float alpha = color.a * (1f - Progress * 0.85f);
        Vector3 center = transform.position;
        for (int i = 0; i < ARC_COUNT; i++)
        {
            LineRenderer line = arcs[i];
            if (line == null) continue;
            // The front arc is the biggest; the ones behind it trail a little smaller.
            float r = Mathf.Max(0.2f, radius - i * ARC_SPACING);
            Vector3 arcCenter = center - Vector3.right * direction * (i * ARC_SPACING);
            for (int k = 0; k < ARC_POINTS; k++)
            {
                float a = Mathf.Lerp(-ARC_HALF_ANGLE, ARC_HALF_ANGLE, k / (float)(ARC_POINTS - 1)) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(a) * direction * r * 0.45f, Mathf.Sin(a) * r, 0f);
                line.SetPosition(k, arcCenter + offset);
            }
            Color c = new Color(color.r, color.g, color.b, alpha * (1f - i * 0.25f));
            line.startColor = c;
            line.endColor = c;
        }
    }

    private void HitFighters()
    {
        float radius = Radius;
        Vector3 center = transform.position;
        Collider[] overlaps = Physics.OverlapSphere(center, radius, Physics.AllLayers, QueryTriggerInteraction.Collide);
        foreach (Collider c in overlaps)
        {
            if (c == null) continue;
            Character target = c.GetComponentInParent<Character>();
            if (target == null || target == owner || target.IsDead || hit.Contains(target)) continue;
            // Marked only once the hit lands: a refused hit (invincible for a
            // moment) used to mean this wave never pushed that fighter at all.
            bool landed = target.TakeHit(new HitData
            {
                damage = damage,
                attacker = owner,
                directionX = direction,
                knockback = push,
                knockbackMultiplier = 1f,
                attackerFreezes = false,
                isProjectile = true,
                moveInstance = GetEntityId().GetHashCode()
            });
            if (landed) hit.Add(target);
        }
    }
}
