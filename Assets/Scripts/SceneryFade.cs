using System.Collections.Generic;
using UnityEngine;

// Front scenery (between the camera and the fighters) turns see-through while
// a fighter is behind it, so it never hides anyone. Scenery only, no colliders.
public class SceneryFade : MonoBehaviour
{
    [Tooltip("How see-through the prop gets while a fighter is behind it (0 = invisible, 1 = solid).")]
    public float fadedAlpha = 0.25f;
    [Tooltip("How fast it fades (alpha per second).")]
    public float fadeSpeed = 5f;

    private Renderer[] renderers;
    private Material[][] solid;
    private Material[][] seeThrough;
    private Color[][] baseColors;
    private float alpha = 1f;
    private bool showingSeeThrough;

    private static readonly List<Transform> fighters = new List<Transform>();
    private static float fightersRefreshTime = -999f;

    // makeSeeThrough turns one solid material into a see-through copy.
    public void Setup(System.Func<Material, Material> makeSeeThrough)
    {
        renderers = GetComponentsInChildren<Renderer>();
        solid = new Material[renderers.Length][];
        seeThrough = new Material[renderers.Length][];
        baseColors = new Color[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            solid[i] = mats;
            seeThrough[i] = new Material[mats.Length];
            baseColors[i] = new Color[mats.Length];
            for (int j = 0; j < mats.Length; j++)
            {
                seeThrough[i][j] = makeSeeThrough(mats[j]);
                baseColors[i][j] = mats[j] != null && mats[j].HasProperty("_BaseColor")
                    ? mats[j].GetColor("_BaseColor")
                    : (mats[j] != null ? mats[j].color : Color.white);
            }
        }
    }

    private static void RefreshFighters()
    {
        if (Time.time - fightersRefreshTime < 1f) return;
        fightersRefreshTime = Time.time;
        fighters.Clear();
        GameObject[] found;
        try
        {
            found = GameObject.FindGameObjectsWithTag("Character");
        }
        catch (UnityException)
        {
            return;
        }
        foreach (GameObject f in found)
        {
            if (f != null) fighters.Add(f.transform);
        }
    }

    private bool HidesAFighter(Camera cam)
    {
        if (renderers == null || renderers.Length == 0) return false;

        Bounds b = new Bounds();
        bool any = false;
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any) return false;

        // The prop's outline on screen.
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        float nearest = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? b.min.x : b.max.x,
                (i & 2) == 0 ? b.min.y : b.max.y,
                (i & 4) == 0 ? b.min.z : b.max.z);
            Vector3 v = cam.WorldToViewportPoint(corner);
            if (v.z <= 0f) continue;
            min = Vector2.Min(min, v);
            max = Vector2.Max(max, v);
            nearest = Mathf.Min(nearest, v.z);
        }
        if (nearest == float.MaxValue) return false;

        RefreshFighters();
        foreach (Transform f in fighters)
        {
            if (f == null || !f.gameObject.activeInHierarchy) continue;
            // Feet, middle and head of the fighter.
            for (int k = 0; k < 3; k++)
            {
                Vector3 v = cam.WorldToViewportPoint(f.position + Vector3.up * k);
                if (v.z <= nearest) continue;
                if (v.x >= min.x - 0.02f && v.x <= max.x + 0.02f && v.y >= min.y - 0.02f && v.y <= max.y + 0.02f)
                    return true;
            }
        }
        return false;
    }

    private void LateUpdate()
    {
        if (renderers == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        float target = HidesAFighter(cam) ? fadedAlpha : 1f;
        alpha = Mathf.MoveTowards(alpha, target, fadeSpeed * Time.unscaledDeltaTime);

        bool wantSeeThrough = alpha < 0.999f;
        if (wantSeeThrough != showingSeeThrough)
        {
            showingSeeThrough = wantSeeThrough;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].sharedMaterials = wantSeeThrough ? seeThrough[i] : solid[i];
            }
        }

        if (!wantSeeThrough) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            for (int j = 0; j < seeThrough[i].Length; j++)
            {
                Material m = seeThrough[i][j];
                if (m == null) continue;
                Color c = baseColors[i][j];
                c.a = alpha;
                m.color = c;
            }
        }
    }
}
