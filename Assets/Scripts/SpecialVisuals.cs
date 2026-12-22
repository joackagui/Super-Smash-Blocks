using UnityEngine;

// Small shapes built from code for Joker's and Red Hood's specials (balloons,
// the sticky bomb, the gas cloud, the grapnel line). No prefabs needed.
public static class SpecialVisuals
{
    private static Material solidMaterial;
    private static Material seeThroughMaterial;

    private static Material SolidMaterial
    {
        get
        {
            if (solidMaterial != null) return solidMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader != null) solidMaterial = new Material(shader) { name = "SpecialSolid" };
            return solidMaterial;
        }
    }

    private static Material SeeThroughMaterial
    {
        get
        {
            if (seeThroughMaterial == null) seeThroughMaterial = SonicWave.MakeLineMaterial();
            return seeThroughMaterial;
        }
    }

    // A primitive with its collider removed and its own colored material
    // (freed with the object). See-through shapes use colors with alpha.
    public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 scale,
                                   Color color, bool seeThrough, string name = "Shape")
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;

        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material baseMaterial = seeThrough ? SeeThroughMaterial : SolidMaterial;
            if (baseMaterial != null)
            {
                Material own = new Material(baseMaterial);
                SetColor(own, color);
                r.material = own;
                OwnedMaterials.Own(go, own);
            }
        }
        return go;
    }

    public static void SetColor(Renderer r, Color color)
    {
        if (r != null) SetColor(r.material, color);
    }

    public static void SetColor(Material m, Color color)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
    }

    // A straight see-through line (strings, the grapnel rope).
    public static LineRenderer Line(Transform parent, string name, float width, Color color)
    {
        Material m = SeeThroughMaterial;
        LineRenderer line = SonicWave.MakeLine(parent, name, 2, width, null);
        if (m != null)
        {
            Material own = new Material(m);
            line.material = own;
            OwnedMaterials.Own(line.gameObject, own);
        }
        line.startColor = color;
        line.endColor = color;
        return line;
    }

    // A copy of a model to show only (its scripts, colliders and physics removed), fitted to a size.
    public static GameObject ModelCopy(GameObject prefab, Transform parent, float size)
    {
        if (prefab == null) return null;
        GameObject v = Object.Instantiate(prefab, parent);
        v.name = prefab.name + " (shown)";
        foreach (MonoBehaviour script in v.GetComponentsInChildren<MonoBehaviour>())
        {
            script.enabled = false;
            Object.Destroy(script);
        }
        foreach (Collider c in v.GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
            Object.Destroy(c);
        }
        foreach (Rigidbody body in v.GetComponentsInChildren<Rigidbody>())
        {
            body.isKinematic = true;
            Object.Destroy(body);
        }
        v.transform.localPosition = Vector3.zero;
        v.transform.localRotation = Quaternion.identity;

        Renderer[] renderers = v.GetComponentsInChildren<Renderer>();
        if (size > 0f && renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (longest > 0.0001f) v.transform.localScale *= size / longest;
        }
        return v;
    }
}
