using UnityEngine;

// Red Hood's grapnel: a rope from his hand to a hook that flies out, holds, and
// is pulled back in. Only shows; Red Hood does the hits and the pulling.
public class GrappleLine : MonoBehaviour
{
    private Transform hand;
    private Vector3 target;
    private Transform hook;
    private LineRenderer rope;
    private float shootTime;
    private float shootDuration;
    private bool retracting;
    private float retractStart;
    private Vector3 retractFrom;

    public static GrappleLine Create(Transform hand, Vector3 target, float shootDuration)
    {
        GameObject go = new GameObject("Red Hood Grapnel");
        GrappleLine g = go.AddComponent<GrappleLine>();
        g.hand = hand;
        g.target = target;
        g.shootDuration = Mathf.Max(0.01f, shootDuration);
        g.shootTime = Time.time;
        g.rope = SpecialVisuals.Line(go.transform, "Rope", 0.03f, new Color(0.15f, 0.15f, 0.15f, 1f));
        g.hook = SpecialVisuals.Shape(PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(0.12f, 0.12f, 0.2f),
            new Color(0.35f, 0.35f, 0.4f), false, "Hook").transform;
        g.Draw();
        return g;
    }

    public Vector3 HookPosition => hook != null ? hook.position : target;

    // The hook moves on to a new spot (it caught a fighter who keeps moving).
    public void SetTarget(Vector3 newTarget)
    {
        target = newTarget;
    }

    public void Retract()
    {
        if (retracting) return;
        retracting = true;
        retractStart = Time.time;
        retractFrom = HookPosition;
    }

    void LateUpdate()
    {
        Draw();
    }

    private void Draw()
    {
        if (hand == null) { Destroy(gameObject); return; }
        Vector3 start = hand.position;
        Vector3 hookPos;
        if (retracting)
        {
            float t = (Time.time - retractStart) / 0.15f;
            hookPos = Vector3.Lerp(retractFrom, start, t);
            if (t >= 1f) { Destroy(gameObject); return; }
        }
        else
        {
            float t = Mathf.Clamp01((Time.time - shootTime) / shootDuration);
            hookPos = Vector3.Lerp(start, target, t);
        }

        if (hook != null)
        {
            hook.position = hookPos;
            Vector3 dir = hookPos - start;
            if (dir.sqrMagnitude > 0.0001f) hook.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }
        if (rope != null)
        {
            rope.SetPosition(0, start);
            rope.SetPosition(1, hookPos);
        }
    }
}
