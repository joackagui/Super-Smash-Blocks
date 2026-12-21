using System.Collections;
using UnityEngine;

// The effects that make Smash hits read: LEGO-stud hit sparks, shield hits and breaks,
// the parry flash, launch smoke, the KO blast, dizzy stars, the revival platform and
// the slow-motion finish zoom. Everything is built from code (no prefabs needed).
public static class SmashFx
{
    private static Material lineMaterial;
    private static Material brickMaterial;
    private static Mesh revivalStudMesh;

    private static Material LineMaterial
    {
        get
        {
            if (lineMaterial == null) lineMaterial = SonicWave.MakeLineMaterial();
            return lineMaterial;
        }
    }

    private static Material BrickMaterial
    {
        get
        {
            if (brickMaterial != null) return brickMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader != null) brickMaterial = new Material(shader) { name = "SmashFxBrick" };
            return brickMaterial;
        }
    }

    // ---- Pieces that fly and fade ----

    private static GameObject MakePiece(PrimitiveType type, Vector3 position, Vector3 size, Color color, bool transparent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = "SmashFx";
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
        go.transform.position = position;
        go.transform.localScale = size;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material m = transparent ? LineMaterial : BrickMaterial;
            if (m != null)
            {
                Material own = new Material(m);
                r.material = own;
                SetColor(own, color);
                OwnedMaterials.Own(go, own);
            }
        }
        return go;
    }

    private static void SetColor(Material m, Color color)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
    }

    // A small brick that flies out, spins, falls and shrinks away.
    private static void Stud(Vector3 position, Vector3 velocity, Color color, float size, float life, float gravity)
    {
        GameObject go = MakePiece(PrimitiveType.Cube, position, new Vector3(size, size * 0.6f, size), color, false);
        FxPiece p = go.AddComponent<FxPiece>();
        p.velocity = velocity;
        p.gravity = gravity;
        p.life = life;
        p.spin = Random.onUnitSphere * 720f;
    }

    // A soft ball that grows and fades (smoke, flashes).
    private static void Puff(Vector3 position, Color color, float startSize, float endSize, float life, Vector3 velocity)
    {
        GameObject go = MakePiece(PrimitiveType.Sphere, position, Vector3.one * startSize, color, true);
        FxPiece p = go.AddComponent<FxPiece>();
        p.velocity = velocity;
        p.life = life;
        p.startSize = startSize;
        p.endSize = endSize;
        p.fade = true;
        p.baseColor = color;
    }

    // ---- Hits ----

    // A hit spark at the contact point, bigger for stronger hits.
    public static void HitSpark(Vector3 point, float damage, float knockback, Color color)
    {
        float strength = Mathf.Clamp01((damage - 2f) / 18f);
        float flash = Mathf.Lerp(0.6f, 1.6f, strength) + Mathf.Clamp01(knockback / 200f) * 0.6f;
        Puff(point, new Color(1f, 1f, 0.85f, 0.9f), flash * 0.3f, flash, 0.14f, Vector3.zero);

        int studs = 3 + Mathf.RoundToInt(strength * 6f);
        Color[] colors = { new Color(1f, 0.85f, 0.2f), new Color(1f, 0.55f, 0.1f), Color.white, color };
        for (int i = 0; i < studs; i++)
        {
            Vector3 v = Random.insideUnitCircle.normalized * Random.Range(6f, 12f);
            v.z = Random.Range(-1f, 1f);
            Stud(point, v, colors[i % colors.Length], Random.Range(0.12f, 0.2f), Random.Range(0.25f, 0.45f), 20f);
        }
    }

    public static void ShieldHit(Vector3 center, Color shieldColor, float damage)
    {
        Color c = new Color(shieldColor.r, shieldColor.g, shieldColor.b, 0.8f);
        Puff(center, c, 0.8f, 1.6f + damage * 0.04f, 0.12f, Vector3.zero);
    }

    public static void ShieldBreak(Vector3 center, Color shieldColor)
    {
        Color c = new Color(shieldColor.r, shieldColor.g, shieldColor.b, 0.9f);
        Puff(center, c, 1.5f, 4.5f, 0.35f, Vector3.zero);
        for (int i = 0; i < 14; i++)
        {
            Vector3 v = Random.onUnitSphere * Random.Range(8f, 15f);
            v.z *= 0.2f;
            Stud(center, v, shieldColor, Random.Range(0.15f, 0.3f), 0.7f, 25f);
        }
    }

    public static void Parry(Vector3 center)
    {
        Puff(center, new Color(1f, 1f, 1f, 0.95f), 0.5f, 3f, 0.2f, Vector3.zero);
        Puff(center, new Color(0.6f, 0.9f, 1f, 0.7f), 1f, 4f, 0.3f, Vector3.zero);
    }

    // Smoke puffs behind a launched fighter; colored when the launch is very strong.
    public static void LaunchPuff(Vector3 position, bool strong, Color color)
    {
        Color c = strong ? new Color(color.r, color.g, color.b, 0.75f) : new Color(0.85f, 0.85f, 0.85f, 0.6f);
        Puff(position, c, strong ? 0.6f : 0.4f, strong ? 1.3f : 0.9f, strong ? 0.45f : 0.35f, Vector3.zero);
    }

    // The KO blast: a burst of bricks and a flash from the edge of the screen, pointing at the stage.
    public static void KOBlast(Vector3 point, Vector3 towardStage, Color color)
    {
        Vector3 dir = towardStage.sqrMagnitude > 0.01f ? towardStage.normalized : Vector3.up;
        for (int i = 0; i < 4; i++)
        {
            Puff(point + dir * (i * 1.6f), new Color(color.r, color.g, color.b, 0.85f), 1.2f + i * 0.4f, 4.5f + i, 0.5f + i * 0.08f, dir * (6f + i * 2f));
        }
        Puff(point, new Color(1f, 1f, 1f, 0.95f), 1f, 6f, 0.3f, Vector3.zero);
        for (int i = 0; i < 26; i++)
        {
            Vector3 spread = Quaternion.Euler(0f, 0f, Random.Range(-40f, 40f)) * dir;
            Vector3 v = spread * Random.Range(12f, 28f);
            v.z = Random.Range(-2f, 2f);
            Color c = i % 3 == 0 ? Color.white : color;
            Stud(point, v, c, Random.Range(0.25f, 0.5f), Random.Range(0.6f, 1.1f), 18f);
        }
    }

    // ---- Dizzy stars ----

    public static GameObject CreateDizzyStars(Transform parent, float height)
    {
        GameObject root = new GameObject("DizzyStars");
        root.transform.SetParent(parent, false);
        root.transform.position = parent.position + Vector3.up * height;
        root.AddComponent<FxSpin>().speed = 300f;
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI * 2f / 3f;
            GameObject star = MakePiece(PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.22f, new Color(1f, 0.9f, 0.2f), false);
            star.transform.SetParent(root.transform, false);
            star.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.6f / Mathf.Max(0.01f, parent.lossyScale.x), 0f, Mathf.Sin(a) * 0.6f / Mathf.Max(0.01f, parent.lossyScale.z));
            star.transform.localScale = Vector3.one * 0.22f / Mathf.Max(0.01f, parent.lossyScale.x);
        }
        return root;
    }

    // ---- Revival platform ----

    // A 4-wide LEGO plate: 4 studs across its depth and as many as fit along its
    // length, with real LEGO stud proportions (see LegoStuds).
    public static GameObject CreateRevivalPlatform(Vector3 feet, Color color)
    {
        const int across = 4;
        const int along = 7;
        const float pitch = 0.35f;
        Color brick = new Color(color.r, color.g, color.b, 1f);
        Vector3 size = new Vector3(along * pitch, 0.3f, across * pitch);
        GameObject go = MakePiece(PrimitiveType.Cube, feet - Vector3.up * size.y * 0.5f, size, brick, false);
        go.name = "RevivalPlatform";

        Renderer r = go.GetComponent<Renderer>();
        GameObject studs = new GameObject("Studs");
        studs.transform.SetParent(go.transform, false);
        studs.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        studs.transform.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
        if (revivalStudMesh == null) revivalStudMesh = LegoStuds.BuildStudGrid(along, across, pitch, 0.6f, 0.2125f, 20, true);
        studs.AddComponent<MeshFilter>().sharedMesh = revivalStudMesh;
        MeshRenderer sr = studs.AddComponent<MeshRenderer>();
        if (r != null)
        {
            sr.sharedMaterial = r.sharedMaterial;
            sr.shadowCastingMode = r.shadowCastingMode;
            sr.receiveShadows = r.receiveShadows;
        }
        return go;
    }

    public static void DissolveRevivalPlatform(GameObject platform)
    {
        if (platform == null) return;
        Vector3 p = platform.transform.position;
        Color c = Color.white;
        Renderer r = platform.GetComponent<Renderer>();
        if (r != null && r.material != null && r.material.HasProperty("_BaseColor")) c = r.material.GetColor("_BaseColor");
        for (int i = 0; i < 8; i++)
        {
            Vector3 v = new Vector3(Random.Range(-3f, 3f), Random.Range(-1f, 2f), Random.Range(-1f, 1f));
            Stud(p + Vector3.right * Random.Range(-1f, 1f), v, c, 0.25f, 0.6f, 15f);
        }
        Object.Destroy(platform);
    }

    // ---- Finish zoom ----

    private static MonoBehaviour runner;
    private static bool zoomRunning;

    // A hit that will KO: the game slows down for a moment and the camera closes in on
    // the fighter, like Smash's special zoom. The match-ending hit gets a longer one.
    public static void FinishZoom(Vector3 focus, bool final)
    {
        if (zoomRunning || PauseMenuManager.IsPausedOrJustResumed) return;
        if (runner == null)
        {
            GameObject go = new GameObject("SmashFxRunner");
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<SmashFxRunner>();
        }
        runner.StartCoroutine(FinishZoomRoutine(focus, final));
    }

    private static IEnumerator FinishZoomRoutine(Vector3 focus, bool final)
    {
        zoomRunning = true;
        float scale = final ? 0.12f : 0.2f;
        float realDuration = final ? 0.75f : 0.4f;
        float baseFixed = Time.fixedDeltaTime / Mathf.Max(0.0001f, Time.timeScale);

        Time.timeScale = scale;
        Time.fixedDeltaTime = baseFixed * scale;
        CameraController.ZoomAll(focus, realDuration);

        float end = Time.unscaledTime + realDuration;
        while (Time.unscaledTime < end)
        {
            // The pause menu took over the time scale: stop here.
            if (!Mathf.Approximately(Time.timeScale, scale)) break;
            yield return null;
        }

        if (Mathf.Approximately(Time.timeScale, scale)) Time.timeScale = 1f;
        Time.fixedDeltaTime = baseFixed;
        zoomRunning = false;
    }
}
