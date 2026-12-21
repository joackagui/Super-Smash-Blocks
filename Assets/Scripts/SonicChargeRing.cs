using UnityEngine;

// The ring that grows in front of Batman while he charges the sonic blaster
// (down special): the bigger the ring, the stronger the wave.
public class SonicChargeRing : MonoBehaviour
{
    private const int POINTS = 24;

    private Character owner;
    private LineRenderer line;
    private Color color;
    private float maxRadius;
    private float charge;

    public static SonicChargeRing Create(Character owner, Color color, float maxRadius)
    {
        GameObject go = new GameObject("Sonic Charge");
        SonicChargeRing ring = go.AddComponent<SonicChargeRing>();
        ring.owner = owner;
        ring.color = color;
        ring.maxRadius = maxRadius;
        Material ringMaterial = SonicWave.MakeLineMaterial();
        OwnedMaterials.Own(go, ringMaterial);
        ring.line = SonicWave.MakeLine(go.transform, "Ring", POINTS + 1, 0.08f, ringMaterial);
        ring.Follow();
        return ring;
    }

    // charge goes from 0 (just started) to 1 (full).
    public void SetCharge(float value)
    {
        charge = Mathf.Clamp01(value);
    }

    void LateUpdate()
    {
        if (owner == null) { Destroy(gameObject); return; }
        Follow();
    }

    private void Follow()
    {
        int facing = owner.FacingDirection;
        Vector3 center = owner.transform.position + Vector3.up * 1.6f + Vector3.right * facing * 0.9f;
        // Pulses faster as the charge fills.
        float pulse = 1f + 0.12f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 30f, charge));
        float radius = Mathf.Lerp(0.15f, maxRadius, charge) * pulse;
        for (int k = 0; k <= POINTS; k++)
        {
            float a = k / (float)POINTS * Mathf.PI * 2f;
            line.SetPosition(k, center + new Vector3(Mathf.Cos(a) * radius * 0.45f, Mathf.Sin(a) * radius, 0f));
        }
        Color c = new Color(color.r, color.g, color.b, Mathf.Lerp(0.35f, 0.95f, charge));
        line.startColor = c;
        line.endColor = c;
        line.widthMultiplier = Mathf.Lerp(0.05f, 0.12f, charge);
    }
}
