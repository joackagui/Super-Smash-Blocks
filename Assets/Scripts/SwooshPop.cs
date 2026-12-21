using UnityEngine;

// A quick cartoon "pop" at a fist or foot: a ring that opens with a few short lines
// around it, then fades. Shown by LimbTrail when an attack reaches out.
public class SwooshPop : MonoBehaviour
{
    private const int RING_POINTS = 16;
    private const int LINES = 6;
    private const float DURATION = 0.16f;

    private LineRenderer ring;
    private LineRenderer[] lines;
    private Color color;
    private float startTime;

    public static void Create(Vector3 position, Color color)
    {
        GameObject go = new GameObject("Swoosh Pop");
        go.transform.position = position;
        SwooshPop pop = go.AddComponent<SwooshPop>();
        pop.color = color;
        pop.startTime = Time.time;
        Material m = SonicWave.MakeLineMaterial();
        OwnedMaterials.Own(go, m);
        pop.ring = SonicWave.MakeLine(go.transform, "Ring", RING_POINTS + 1, 0.05f, m);
        pop.lines = new LineRenderer[LINES];
        for (int i = 0; i < LINES; i++) pop.lines[i] = SonicWave.MakeLine(go.transform, "Line " + i, 2, 0.05f, m);
        pop.Draw(0f);
    }

    void Update()
    {
        float t = Mathf.Clamp01((Time.time - startTime) / DURATION);
        Draw(t);
        if (t >= 1f) Destroy(gameObject);
    }

    private void Draw(float t)
    {
        Vector3 c = transform.position;
        float r = Mathf.Lerp(0.12f, 0.45f, t);
        Color col = new Color(color.r, color.g, color.b, color.a * (1f - t));
        for (int k = 0; k <= RING_POINTS; k++)
        {
            float a = k / (float)RING_POINTS * Mathf.PI * 2f;
            ring.SetPosition(k, c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
        ring.startColor = col; ring.endColor = col;
        for (int i = 0; i < LINES; i++)
        {
            float a = (i + 0.5f) / LINES * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            lines[i].SetPosition(0, c + dir * (r + 0.08f));
            lines[i].SetPosition(1, c + dir * (r + 0.08f + Mathf.Lerp(0.25f, 0.05f, t)));
            lines[i].startColor = col; lines[i].endColor = col;
        }
    }
}
