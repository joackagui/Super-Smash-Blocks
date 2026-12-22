using UnityEngine;

// The bunch of purple and green balloons that carries Joker up (his up special,
// Snake's Cypher). Strings run from his hand to the balloons above his head.
// When the ride ends the balloons float away and fade.
public class BalloonBunch : MonoBehaviour
{
    private static readonly Color[] Colors =
    {
        new Color(0.55f, 0.15f, 0.75f),
        new Color(0.2f, 0.8f, 0.25f),
        new Color(0.7f, 0.25f, 0.85f),
        new Color(0.3f, 0.9f, 0.35f),
    };

    private static readonly Vector3[] Offsets =
    {
        new Vector3(-0.25f, 1.15f, 0f),
        new Vector3(0.2f, 1.3f, 0.1f),
        new Vector3(0.0f, 1.55f, -0.1f),
        new Vector3(0.3f, 1.05f, -0.05f),
    };

    private Transform hand;
    private Transform[] balloons;
    private LineRenderer[] strings;
    private bool floatingAway;
    private float floatStart;

    public static BalloonBunch Create(Transform owner, Transform hand)
    {
        GameObject go = new GameObject("Joker Balloons");
        go.transform.position = (hand != null ? hand.position : owner.position + Vector3.up * 1.5f);
        BalloonBunch bunch = go.AddComponent<BalloonBunch>();
        bunch.hand = hand != null ? hand : owner;
        bunch.Build();
        return bunch;
    }

    private void Build()
    {
        balloons = new Transform[Offsets.Length];
        strings = new LineRenderer[Offsets.Length];
        for (int i = 0; i < Offsets.Length; i++)
        {
            GameObject b = SpecialVisuals.Shape(PrimitiveType.Sphere, transform, Offsets[i],
                new Vector3(0.42f, 0.5f, 0.42f), Colors[i], false, "Balloon");
            balloons[i] = b.transform;
            strings[i] = SpecialVisuals.Line(transform, "String", 0.015f, new Color(0.95f, 0.95f, 0.95f, 0.9f));
        }
        // Starts small and pops up to full size.
        transform.localScale = Vector3.one * 0.3f;
    }

    void LateUpdate()
    {
        if (!floatingAway)
        {
            if (hand == null) { FloatAway(); return; }
            transform.position = hand.position;
            transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.one, 6f * Time.deltaTime);
        }
        else
        {
            float t = (Time.time - floatStart) / 1.2f;
            transform.position += Vector3.up * 3f * Time.deltaTime;
            transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, t);
            if (t >= 1f) { Destroy(gameObject); return; }
        }

        // Each balloon bobs a little; the strings meet at the hand.
        for (int i = 0; i < balloons.Length; i++)
        {
            if (balloons[i] == null) continue;
            Vector3 bob = new Vector3(Mathf.Sin(Time.time * 3f + i) * 0.04f, Mathf.Sin(Time.time * 4f + i * 2f) * 0.03f, 0f);
            balloons[i].localPosition = Offsets[i] + bob;
            if (strings[i] != null)
            {
                strings[i].SetPosition(0, transform.position);
                strings[i].SetPosition(1, balloons[i].position - Vector3.up * 0.22f * transform.localScale.y);
            }
        }
    }

    // Lets go: the balloons drift up and away.
    public void FloatAway()
    {
        if (floatingAway) return;
        floatingAway = true;
        floatStart = Time.time;
    }
}
