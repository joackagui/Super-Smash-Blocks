using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Injustice 2-style scenery around the fight, built from LEGO-like bricks when
// the fight starts, one set per stage:
//   - Gotham City: cop car with blinking lights, garbage truck, newsstand,
//     hydrant, street lamps, a lit skyline with the Bat-Signal.
//   - Arkham Asylum: cell block, guard tower with a sweeping searchlight,
//     electric chair, ambulance, the asylum on the hill, lightning flashes.
//   - ACE Chemicals: bubbling green vats, pipes, a moving crane hook, forklift,
//     barrels, the factory with smoking chimneys and the ACE sign.
//   - Joker's Funhouse: roller coaster carts riding a track, a turning
//     carousel, a giant Joker head, balloons, popcorn stand, Ferris wheel, big top.
// Behind the stage sits a street (or yard, factory floor, boardwalk) with the
// props; in front, low props stand at the screen corners and turn see-through
// when a fighter is behind them. Nothing has a collider: fighters pass through
// everything, and the stage, ledges and platforms work exactly as before.
// The stage background picture gets a tint per stage so the props stand out.
public class StageScenery : MonoBehaviour
{
    // Street top (the stage top is at 0.5) and where it starts behind the stage.
    private const float StreetTop = 0f;
    private const float StreetFrontZ = 5f;
    // Far enough back to reach under the skylines and rides (z 62-100): ending at
    // 50 left a strip of the background picture showing under them.
    private const float StreetBackZ = 100f;

    // Front corner blocks: beyond the stage edges (x = +-15), a bit lower than the stage.
    private const float FrontTop = -1f;
    private const float FrontZ = -6.5f;

    private readonly List<Mesh> meshes = new List<Mesh>();
    private readonly List<Material> ownedMaterials = new List<Material>();
    private readonly Dictionary<SceneryMesh.Paint, Material> materials = new Dictionary<SceneryMesh.Paint, Material>();
    // See-through materials kept apart: now that equal paints match, a solid and a
    // see-through use of the same colour must not share one material.
    private readonly Dictionary<SceneryMesh.Paint, Material> clearMaterials = new Dictionary<SceneryMesh.Paint, Material>();
    private Shader litShader;

    private RawImage background;
    private Color backgroundTint = Color.white;
    private bool lightning;
    private float nextLightning;
    private float lightningTime = -1f;

    // ---- Entry point ----

    public static StageScenery Create(string stageName, RawImage background)
    {
        GameObject go = new GameObject("StageScenery");
        StageScenery scenery = go.AddComponent<StageScenery>();
        scenery.Build(stageName, background);
        return scenery;
    }

    private void Build(string stageName, RawImage bg)
    {
        litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");
        background = bg;

        string key = string.IsNullOrWhiteSpace(stageName) ? "" : stageName.Trim().ToLowerInvariant();
        if (key.Contains("funhouse")) BuildFunhouse();
        else if (key.Contains("arkham")) BuildArkham();
        else if (key == "ace" || key.StartsWith("ace ")) BuildAce();
        else BuildGotham();

        if (background != null) background.color = backgroundTint;
        nextLightning = Time.time + 3f;
    }

    private void OnDestroy()
    {
        foreach (Mesh m in meshes)
        {
            if (m != null) Destroy(m);
        }
        foreach (Material m in ownedMaterials)
        {
            if (m != null) Destroy(m);
        }
        meshes.Clear();
        ownedMaterials.Clear();
        materials.Clear();
        clearMaterials.Clear();
    }

    // Arkham: the background flashes like lightning now and then.
    private void Update()
    {
        if (!lightning || background == null) return;
        // Paused: no flash frozen on screen for the whole pause.
        if (PauseMenuManager.IsPaused)
        {
            background.color = backgroundTint;
            return;
        }

        if (lightningTime < 0f && Time.time >= nextLightning)
        {
            lightningTime = 0f;
        }
        if (lightningTime < 0f) return;

        lightningTime += Time.deltaTime;
        // Two quick flashes, then back to the dark tint.
        float flash = 0f;
        if (lightningTime < 0.08f) flash = 1f;
        else if (lightningTime < 0.18f) flash = 0.2f;
        else if (lightningTime < 0.26f) flash = 0.85f;
        else if (lightningTime < 0.8f) flash = Mathf.Lerp(0.6f, 0f, (lightningTime - 0.26f) / 0.54f);
        else
        {
            lightningTime = -1f;
            nextLightning = Time.time + Random.Range(5f, 10f);
        }
        background.color = Color.Lerp(backgroundTint, Color.white, flash);
    }

    // ---- Materials ----

    private static SceneryMesh.Paint P(float r, float g, float b, float glow = 0f)
    {
        return new SceneryMesh.Paint(new Color(r, g, b, 1f), glow);
    }

    // A see-through colour (beams, smoke).
    private static SceneryMesh.Paint Clear(float r, float g, float b, float a)
    {
        return new SceneryMesh.Paint(new Color(r, g, b, a), 0f);
    }

    private Material MaterialFor(SceneryMesh.Paint paint)
    {
        if (materials.TryGetValue(paint, out Material m)) return m;
        m = new Material(litShader) { name = "Scenery" };
        SpecialVisuals.SetColor(m, paint.color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
        if (paint.glow > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", paint.color * paint.glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        materials[paint] = m;
        ownedMaterials.Add(m);
        return m;
    }

    private Material SeeThroughFor(SceneryMesh.Paint paint)
    {
        if (clearMaterials.TryGetValue(paint, out Material m)) return m;
        m = SonicWave.MakeLineMaterial();
        if (m == null) return MaterialFor(paint);
        m.name = "SceneryClear";
        m.color = paint.color;
        clearMaterials[paint] = m;
        ownedMaterials.Add(m);
        return m;
    }

    // See-through copy of a solid material, for front props that fade.
    private Material SeeThroughCopy(Material solid)
    {
        Material m = SonicWave.MakeLineMaterial();
        if (m == null) m = new Material(solid);
        m.name = "SceneryFaded";
        if (solid != null) m.color = solid.HasProperty("_BaseColor") ? solid.GetColor("_BaseColor") : solid.color;
        ownedMaterials.Add(m);
        return m;
    }

    // ---- Placing props ----

    private GameObject Place(SceneryMesh m, string name, Vector3 position, float yRotation = 0f, Transform parent = null)
    {
        return m.Build(name, parent != null ? parent : transform, position, yRotation, MaterialFor, meshes);
    }

    private GameObject PlaceClear(SceneryMesh m, string name, Vector3 position, float yRotation = 0f, Transform parent = null)
    {
        return m.Build(name, parent != null ? parent : transform, position, yRotation, SeeThroughFor, meshes);
    }

    private static Vector3 V(float x, float y, float z)
    {
        return new Vector3(x, y, z);
    }

    private SceneryMotion Motion(GameObject go, SceneryMotion.Kind kind)
    {
        SceneryMotion motion = go.AddComponent<SceneryMotion>();
        motion.kind = kind;
        return motion;
    }

    // The ground behind the stage, from z = 5 back to z = 50, top at y = 0.
    private void Street(SceneryMesh.Paint top, SceneryMesh.Paint side)
    {
        SceneryMesh m = new SceneryMesh();
        float depth = StreetBackZ - StreetFrontZ;
        float z = (StreetFrontZ + StreetBackZ) * 0.5f;
        m.Box(V(0f, StreetTop - 20.15f, z), V(180f, 39.7f, depth), side);
        m.Box(V(0f, StreetTop - 0.15f, z), V(180f, 0.3f, depth), top);
        Place(m, "Ground", Vector3.zero);
    }

    // A corner block in front of the stage (side = -1 left, 1 right). Props go
    // in its returned Transform; call FinishFront on it once they're added.
    private Transform FrontBlock(int side, SceneryMesh.Paint top, SceneryMesh.Paint wall)
    {
        GameObject group = new GameObject(side < 0 ? "FrontLeft" : "FrontRight");
        group.transform.SetParent(transform, false);
        group.transform.localPosition = V(side * 25f, FrontTop, FrontZ);

        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, -19.6f, 0f), V(14f, 38.8f, 5f), wall);
        m.Box(V(0f, -0.1f, 0f), V(14f, 0.2f, 5f), top);
        Place(m, "Block", Vector3.zero, 0f, group.transform);
        return group.transform;
    }

    private void FinishFront(Transform group)
    {
        SceneryFade fade = group.gameObject.AddComponent<SceneryFade>();
        fade.Setup(SeeThroughCopy);
    }

    // A city building with a grid of windows on its front (facing the camera).
    private static void Building(SceneryMesh m, float x, float z, float w, float d, float h,
                                 SceneryMesh.Paint wall, SceneryMesh.Paint lit, SceneryMesh.Paint dark,
                                 System.Random rng, float litChance)
    {
        m.Box(V(x, h * 0.5f, z), V(w, h, d), wall);
        float front = z - d * 0.5f - 0.06f;
        int cols = Mathf.Max(1, Mathf.FloorToInt((w - 1f) / 1.6f));
        int rows = Mathf.Max(1, Mathf.FloorToInt((h - 2f) / 2.2f));
        float startX = x - (cols - 1) * 0.8f;
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                bool isLit = rng.NextDouble() < litChance;
                m.Box(V(startX + c * 1.6f, 2f + r * 2.2f, front), V(0.8f, 1.1f, 0.12f), isLit ? lit : dark);
            }
        }
    }

    // A searchlight beam that sweeps (see-through), pointing along +X from its pivot.
    private void SearchBeam(Vector3 pivot, float baseAngle, float sweep, float length, float width, float speed, Transform parent)
    {
        GameObject holder = new GameObject("SearchlightPivot");
        holder.transform.SetParent(parent != null ? parent : transform, false);
        holder.transform.localPosition = pivot;
        holder.transform.localRotation = Quaternion.Euler(0f, 0f, baseAngle);

        SceneryMesh beam = new SceneryMesh();
        beam.Box(V(length * 0.5f, 0f, 0f), V(length, width, width), Clear(1f, 0.97f, 0.75f, 0.16f));
        beam.Box(V(length * 0.5f, 0f, 0f), V(length, width * 0.45f, width * 0.45f), Clear(1f, 1f, 0.85f, 0.18f));
        PlaceClear(beam, "Beam", Vector3.zero, 0f, holder.transform);

        SceneryMotion motion = Motion(holder, SceneryMotion.Kind.Sweep);
        motion.axis = Vector3.forward;
        motion.amplitude = sweep;
        motion.frequency = speed;
    }

    // ====================================================================
    // Gotham City
    // ====================================================================

    private void BuildGotham()
    {
        backgroundTint = new Color(0.55f, 0.6f, 0.78f, 1f);

        SceneryMesh.Paint asphalt = P(0.16f, 0.16f, 0.18f);
        Street(asphalt, P(0.1f, 0.1f, 0.12f));

        SceneryMesh road = new SceneryMesh();
        road.Box(V(0f, 0.15f, 6.5f), V(180f, 0.3f, 3f), P(0.52f, 0.52f, 0.54f));    // sidewalk
        road.Box(V(0f, 0.15f, 8.05f), V(180f, 0.3f, 0.12f), P(0.7f, 0.7f, 0.72f));  // curb
        SceneryMesh.Paint stripe = P(0.95f, 0.8f, 0.15f, 0.3f);
        for (float x = -87f; x < 88f; x += 6f) road.Box(V(x, 0.03f, 15f), V(2.6f, 0.06f, 0.3f), stripe);
        Place(road, "Road", Vector3.zero);

        CopCar(V(-9f, 0f, 10.5f), 0f);
        GarbageTruck(V(13f, 0f, 16.5f), 180f);
        Newsstand(V(-21f, 0.3f, 6.8f));
        Hydrant(V(3.5f, 0.3f, 6.6f));
        StreetLamp(V(-14f, 0.3f, 7.4f));
        StreetLamp(V(7f, 0.3f, 7.4f));
        StreetLamp(V(27f, 0.3f, 7.4f));
        GothamSkyline();

        // Front: a dumpster with trash bags on the left, a police barricade on the right.
        Transform left = FrontBlock(-1, P(0.45f, 0.45f, 0.47f), P(0.14f, 0.14f, 0.16f));
        Dumpster(left, V(1f, 0f, 0f));
        FinishFront(left);

        Transform right = FrontBlock(1, P(0.45f, 0.45f, 0.47f), P(0.14f, 0.14f, 0.16f));
        Barricade(right, V(-2f, 0f, 0f));
        Cone(right, V(1.4f, 0f, -0.6f));
        Cone(right, V(2.6f, 0f, 0.5f));
        FinishFront(right);
    }

    private void CopCar(Vector3 position, float yRotation)
    {
        SceneryMesh.Paint black = P(0.05f, 0.05f, 0.06f);
        SceneryMesh.Paint white = P(0.92f, 0.92f, 0.95f);
        SceneryMesh.Paint glass = P(0.25f, 0.35f, 0.5f);
        SceneryMesh.Paint tyre = P(0.04f, 0.04f, 0.04f);
        SceneryMesh.Paint hub = P(0.6f, 0.6f, 0.62f);
        SceneryMesh.Paint gold = P(0.85f, 0.7f, 0.2f);

        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.75f, 0f), V(5f, 0.7f, 2.2f), black);
        m.Box(V(-0.1f, 0.8f, 0f), V(2.6f, 0.5f, 2.24f), white);
        m.Box(V(-0.2f, 1.45f, 0f), V(2.6f, 0.6f, 2.0f), black);
        m.Box(V(-0.2f, 1.45f, 0f), V(2.2f, 0.42f, 2.04f), glass);
        m.Box(V(1.12f, 1.45f, 0f), V(0.08f, 0.42f, 1.8f), glass);
        m.Box(V(-1.52f, 1.45f, 0f), V(0.08f, 0.42f, 1.8f), glass);
        m.Box(V(-0.2f, 1.8f, 0f), V(2.6f, 0.1f, 2.0f), black);
        m.Studs(V(1.85f, 1.1f, 0f), 1.6f, 2.0f, black);
        m.Studs(V(-2.05f, 1.1f, 0f), 0.9f, 2.0f, black);
        m.Box(V(-0.1f, 0.85f, -1.13f), V(0.5f, 0.28f, 0.03f), gold);                 // badge
        m.Box(V(2.52f, 0.85f, 0.7f), V(0.06f, 0.24f, 0.45f), P(1f, 1f, 0.85f, 1.6f));  // headlights
        m.Box(V(2.52f, 0.85f, -0.7f), V(0.06f, 0.24f, 0.45f), P(1f, 1f, 0.85f, 1.6f));
        m.Box(V(-2.52f, 0.85f, 0.7f), V(0.06f, 0.22f, 0.4f), P(0.9f, 0.05f, 0.05f, 1.2f)); // tail lights
        m.Box(V(-2.52f, 0.85f, -0.7f), V(0.06f, 0.22f, 0.4f), P(0.9f, 0.05f, 0.05f, 1.2f));
        m.Box(V(2.55f, 0.55f, 0f), V(0.1f, 0.2f, 2.1f), hub);                          // bumpers
        m.Box(V(-2.55f, 0.55f, 0f), V(0.1f, 0.2f, 2.1f), hub);
        m.Box(V(-0.2f, 1.92f, 0f), V(0.45f, 0.14f, 1.5f), P(0.2f, 0.2f, 0.22f));        // light bar base
        m.Wheel(V(1.6f, 0.45f, 1.0f), 0.45f, 0.35f, tyre, hub);
        m.Wheel(V(1.6f, 0.45f, -1.0f), 0.45f, 0.35f, tyre, hub);
        m.Wheel(V(-1.6f, 0.45f, 1.0f), 0.45f, 0.35f, tyre, hub);
        m.Wheel(V(-1.6f, 0.45f, -1.0f), 0.45f, 0.35f, tyre, hub);
        GameObject car = Place(m, "CopCar", position, yRotation);

        SceneryMesh red = new SceneryMesh();
        red.Box(V(-0.2f, 2.08f, -0.38f), V(0.38f, 0.2f, 0.6f), P(1f, 0.08f, 0.08f, 4f));
        SceneryMesh blue = new SceneryMesh();
        blue.Box(V(-0.2f, 2.08f, 0.38f), V(0.38f, 0.2f, 0.6f), P(0.15f, 0.35f, 1f, 4f));
        GameObject r = Place(red, "RedLight", Vector3.zero, 0f, car.transform);
        GameObject b = Place(blue, "BlueLight", Vector3.zero, 0f, car.transform);
        SceneryMotion blink = Motion(car, SceneryMotion.Kind.Blink);
        blink.lightA = r.GetComponent<Renderer>();
        blink.lightB = b.GetComponent<Renderer>();
        blink.speed = 0.3f;
    }

    private void GarbageTruck(Vector3 position, float yRotation)
    {
        SceneryMesh.Paint green = P(0.16f, 0.42f, 0.22f);
        SceneryMesh.Paint darkGreen = P(0.1f, 0.27f, 0.14f);
        SceneryMesh.Paint gray = P(0.45f, 0.45f, 0.47f);
        SceneryMesh.Paint darkGray = P(0.2f, 0.2f, 0.22f);
        SceneryMesh.Paint glass = P(0.25f, 0.35f, 0.5f);
        SceneryMesh.Paint tyre = P(0.04f, 0.04f, 0.04f);
        SceneryMesh.Paint yellow = P(0.95f, 0.8f, 0.15f);

        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.75f, 0f), V(8.2f, 0.5f, 2.3f), darkGray);                  // chassis
        m.Box(V(3.0f, 1.65f, 0f), V(2.2f, 2.3f, 2.5f), green);                    // cab
        m.Box(V(4.12f, 2.1f, 0f), V(0.06f, 0.8f, 2.2f), glass);
        m.Box(V(3.2f, 2.15f, 0f), V(1.3f, 0.7f, 2.54f), glass);
        m.Box(V(4.15f, 1.0f, 0f), V(0.12f, 0.3f, 2.4f), gray);                    // bumper
        m.Box(V(-1.0f, 2.4f, 0f), V(5.4f, 2.8f, 2.6f), darkGreen);               // container
        for (int i = 0; i < 5; i++) m.Box(V(-3.4f + i * 1.2f, 2.4f, 0f), V(0.15f, 2.84f, 2.64f), green);
        m.Box(V(-1.0f, 1.4f, 0f), V(5.44f, 0.22f, 2.64f), yellow);
        m.Studs(V(-1.0f, 3.8f, 0f), 5.4f, 2.6f, darkGreen);
        m.Box(V(-4.1f, 2.0f, 0f), V(1.2f, 2.2f, 2.5f), gray);                     // rear loader
        m.Box(V(-4.71f, 2.3f, 0f), V(0.04f, 1.0f, 2.0f), P(0.03f, 0.03f, 0.03f));
        m.Box(V(3.0f, 2.86f, 0f), V(0.5f, 0.15f, 0.8f), P(1f, 0.6f, 0.1f, 2.5f));  // amber light
        m.Wheel(V(3.0f, 0.55f, 1.12f), 0.55f, 0.4f, tyre, gray);
        m.Wheel(V(3.0f, 0.55f, -1.12f), 0.55f, 0.4f, tyre, gray);
        m.Wheel(V(-0.8f, 0.55f, 1.12f), 0.55f, 0.4f, tyre, gray);
        m.Wheel(V(-0.8f, 0.55f, -1.12f), 0.55f, 0.4f, tyre, gray);
        m.Wheel(V(-2.4f, 0.55f, 1.12f), 0.55f, 0.4f, tyre, gray);
        m.Wheel(V(-2.4f, 0.55f, -1.12f), 0.55f, 0.4f, tyre, gray);
        Place(m, "GarbageTruck", position, yRotation);
    }

    private void Newsstand(Vector3 position)
    {
        SceneryMesh.Paint green = P(0.12f, 0.3f, 0.18f);
        SceneryMesh.Paint red = P(0.8f, 0.1f, 0.1f);
        SceneryMesh.Paint white = P(0.92f, 0.92f, 0.9f);

        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 1.1f, 0f), V(3f, 2.2f, 2f), green);
        m.Box(V(0f, 1.45f, -1.01f), V(2.4f, 0.8f, 0.04f), P(0.05f, 0.05f, 0.06f));
        m.Box(V(0f, 1.0f, -1.15f), V(2.6f, 0.08f, 0.35f), green);
        Color[] covers = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.8f, 0.2f),
                           new Color(0.9f, 0.9f, 0.9f), new Color(0.3f, 0.75f, 0.35f) };
        for (int i = 0; i < covers.Length; i++)
            m.Box(V(-1.0f + i * 0.5f, 1.32f, -1.05f), V(0.38f, 0.5f, 0.06f), P(covers[i].r, covers[i].g, covers[i].b));
        m.Brick(V(0f, 2.3f, 0f), V(3.2f, 0.2f, 2.2f), green);
        for (int i = 0; i < 6; i++)
            m.Box(V(-1.25f + i * 0.5f, 2.15f, -1.3f), V(0.5f, 0.07f, 0.8f), Quaternion.Euler(-22f, 0f, 0f), i % 2 == 0 ? red : white);
        m.Box(V(0f, 0.08f, 0f), V(3.1f, 0.16f, 2.1f), P(0.2f, 0.2f, 0.2f));
        Place(m, "Newsstand", position);
    }

    private void Hydrant(Vector3 position)
    {
        SceneryMesh.Paint red = P(0.85f, 0.1f, 0.08f);
        SceneryMesh m = new SceneryMesh();
        m.Cylinder(V(0f, 0.05f, 0f), 0.34f, 0.1f, red);
        m.Cylinder(V(0f, 0.4f, 0f), 0.26f, 0.7f, red);
        m.Cylinder(V(0f, 0.82f, 0f), 0.2f, 0.16f, red);
        m.Cylinder(V(0f, 0.95f, 0f), 0.08f, 0.12f, P(0.7f, 0.7f, 0.72f), 8);
        m.CylinderX(V(0f, 0.5f, 0f), 0.1f, 0.8f, red, 8);
        Place(m, "Hydrant", position);
    }

    private void StreetLamp(Vector3 position)
    {
        SceneryMesh.Paint metal = P(0.15f, 0.16f, 0.18f);
        SceneryMesh m = new SceneryMesh();
        m.Cylinder(V(0f, 0.2f, 0f), 0.25f, 0.4f, metal, 10);
        m.Cylinder(V(0f, 3f, 0f), 0.1f, 6f, metal, 8);
        m.Box(V(0.6f, 5.95f, 0f), V(1.3f, 0.1f, 0.1f), metal);
        m.Box(V(1.25f, 5.85f, 0f), V(0.65f, 0.25f, 0.42f), metal);
        m.Box(V(1.25f, 5.7f, 0f), V(0.5f, 0.07f, 0.3f), P(1f, 0.85f, 0.55f, 3f));
        Place(m, "StreetLamp", position);
    }

    private void GothamSkyline()
    {
        System.Random rng = new System.Random(7);
        SceneryMesh.Paint[] walls = { P(0.12f, 0.13f, 0.18f), P(0.16f, 0.15f, 0.2f), P(0.1f, 0.12f, 0.15f) };
        SceneryMesh.Paint lit = P(1f, 0.85f, 0.45f, 1.6f);
        SceneryMesh.Paint dark = P(0.07f, 0.08f, 0.1f);
        SceneryMesh.Paint red = P(1f, 0.1f, 0.1f, 3f);

        SceneryMesh m = new SceneryMesh();
        float x = -105f;
        int n = 0;
        while (x < 105f)
        {
            float w = 6f + (float)rng.NextDouble() * 7f;
            float h = 12f + (float)rng.NextDouble() * 22f;
            float z = 62f + (float)rng.NextDouble() * 22f;
            bool tower = n == 14;
            if (tower) { w = 11f; h = 48f; z = 70f; }
            Building(m, x + w * 0.5f, z, w, 9f, h, walls[n % walls.Length], lit, dark, rng, 0.35f);
            if (tower)
            {
                m.Box(V(x + w * 0.5f, h + 1.5f, z), V(w * 0.6f, 3f, 6f), walls[0]);
                m.Cylinder(V(x + w * 0.5f, h + 6f, z), 0.15f, 6f, walls[0], 6);
                m.Box(V(x + w * 0.5f, h + 9.1f, z), V(0.5f, 0.5f, 0.5f), red);
            }
            else if (n % 4 == 1)
            {
                // Water tower on the roof.
                m.Cylinder(V(x + w * 0.5f, h + 1.8f, z), 1.2f, 2f, P(0.25f, 0.18f, 0.12f), 10);
                m.Box(V(x + w * 0.5f, h + 0.4f, z), V(1.6f, 0.8f, 1.6f), walls[0]);
            }
            else if (n % 4 == 3)
            {
                m.Cylinder(V(x + w * 0.5f, h + 2.5f, z), 0.12f, 5f, walls[0], 6);
                m.Box(V(x + w * 0.5f, h + 5.1f, z), V(0.4f, 0.4f, 0.4f), red);
            }
            x += w + 0.5f + (float)rng.NextDouble() * 2f;
            n++;
        }
        Place(m, "Skyline", Vector3.zero);

        // The Bat-Signal in the sky, with its beam from a rooftop.
        Vector3 signal = V(-30f, 42f, 100f);
        SceneryMesh disc = new SceneryMesh();
        disc.CylinderZ(Vector3.zero, 4.6f, 0.3f, P(1f, 0.95f, 0.6f, 2.2f), 28);
        SceneryMesh.Paint bat = P(0.04f, 0.04f, 0.05f);
        disc.Box(V(0f, 0f, -0.25f), V(0.9f, 1.8f, 0.1f), bat);
        disc.Box(V(-1.9f, 0.25f, -0.25f), V(3.0f, 0.9f, 0.1f), Quaternion.Euler(0f, 0f, -12f), bat);
        disc.Box(V(1.9f, 0.25f, -0.25f), V(3.0f, 0.9f, 0.1f), Quaternion.Euler(0f, 0f, 12f), bat);
        disc.Box(V(-1.5f, -0.35f, -0.25f), V(1.6f, 0.55f, 0.1f), Quaternion.Euler(0f, 0f, 18f), bat);
        disc.Box(V(1.5f, -0.35f, -0.25f), V(1.6f, 0.55f, 0.1f), Quaternion.Euler(0f, 0f, -18f), bat);
        disc.Box(V(-0.3f, 1.1f, -0.25f), V(0.22f, 0.5f, 0.1f), bat);
        disc.Box(V(0.3f, 1.1f, -0.25f), V(0.22f, 0.5f, 0.1f), bat);
        Place(disc, "BatSignal", signal);

        Vector3 from = V(-22f, 30f, 82f);
        Vector3 dir = signal - from;
        SceneryMesh beam = new SceneryMesh();
        beam.Box(V(0f, 0f, dir.magnitude * 0.5f), V(2.6f, 2.6f, dir.magnitude), Clear(1f, 0.95f, 0.7f, 0.12f));
        GameObject beamGo = PlaceClear(beam, "BatSignalBeam", from);
        beamGo.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    private void Dumpster(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint green = P(0.12f, 0.33f, 0.18f);
        SceneryMesh.Paint lid = P(0.08f, 0.22f, 0.12f);
        SceneryMesh.Paint bag = P(0.07f, 0.07f, 0.09f);
        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 1.0f, 0f), V(3.2f, 1.6f, 1.8f), green);
        m.Box(V(0f, 1.9f, 0.1f), V(3.3f, 0.14f, 1.9f), Quaternion.Euler(8f, 0f, 0f), lid);
        m.Box(V(-1.65f, 1.3f, 0f), V(0.1f, 0.2f, 1.5f), lid);
        m.Box(V(1.65f, 1.3f, 0f), V(0.1f, 0.2f, 1.5f), lid);
        m.Wheel(V(-1.2f, 0.15f, -0.7f), 0.15f, 0.12f, bag, lid);
        m.Wheel(V(1.2f, 0.15f, -0.7f), 0.15f, 0.12f, bag, lid);
        m.Ball(V(2.1f, 0.42f, -0.5f), V(1.0f, 0.85f, 0.9f), bag);
        m.Ball(V(-2.2f, 0.38f, 0.1f), V(0.9f, 0.75f, 0.85f), bag);
        m.Ball(V(2.7f, 0.33f, 0.5f), V(0.75f, 0.65f, 0.7f), P(0.15f, 0.18f, 0.25f));
        m.Box(V(-0.6f, 2.05f, -0.2f), V(0.5f, 0.05f, 0.35f), P(0.85f, 0.85f, 0.8f));  // old newspaper
        Place(m, "Dumpster", position, 0f, parent);
    }

    private void Barricade(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint wood = P(0.85f, 0.85f, 0.88f);
        SceneryMesh.Paint blue = P(0.1f, 0.25f, 0.75f);
        SceneryMesh m = new SceneryMesh();
        foreach (float x in new[] { -1.5f, 1.5f })
        {
            m.Box(V(x, 0.6f, -0.3f), V(0.12f, 1.3f, 0.12f), Quaternion.Euler(-15f, 0f, 0f), wood);
            m.Box(V(x, 0.6f, 0.3f), V(0.12f, 1.3f, 0.12f), Quaternion.Euler(15f, 0f, 0f), wood);
        }
        for (int i = 0; i < 6; i++)
            m.Box(V(-1.6f + i * 0.64f, 1.15f, -0.08f), V(0.64f, 0.34f, 0.12f), i % 2 == 0 ? blue : wood);
        m.Box(V(0f, 0.55f, -0.08f), V(3.6f, 0.12f, 0.1f), wood);
        Place(m, "Barricade", position, 0f, parent);
    }

    private void Cone(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint orange = P(1f, 0.45f, 0.05f);
        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.05f, 0f), V(0.8f, 0.1f, 0.8f), orange);
        m.Cylinder(V(0f, 0.3f, 0f), 0.3f, 0.4f, orange, 10);
        m.Cylinder(V(0f, 0.6f, 0f), 0.22f, 0.2f, P(0.95f, 0.95f, 0.95f), 10);
        m.Cylinder(V(0f, 0.8f, 0f), 0.15f, 0.2f, orange, 10);
        Place(m, "Cone", position, 0f, parent);
    }

    // ====================================================================
    // Arkham Asylum
    // ====================================================================

    private void BuildArkham()
    {
        backgroundTint = new Color(0.42f, 0.47f, 0.55f, 1f);
        lightning = true;

        Street(P(0.36f, 0.38f, 0.38f), P(0.16f, 0.17f, 0.17f));
        SceneryMesh yard = new SceneryMesh();
        yard.Box(V(0f, 0.05f, 6.6f), V(180f, 0.1f, 3f), P(0.12f, 0.25f, 0.12f));      // grass strip
        yard.Box(V(0f, 0.02f, 13f), V(180f, 0.04f, 4f), P(0.3f, 0.31f, 0.3f));         // path
        Place(yard, "Yard", Vector3.zero);

        CellBlock();
        GuardTower(V(25f, 0f, 15f));
        ElectricChair(V(-6f, 0f, 8.8f));
        Ambulance(V(9f, 0f, 10.5f), 180f);
        ArkhamSkyline();

        // Front: a hospital gurney on the left, a broken fence on the right.
        Transform left = FrontBlock(-1, P(0.36f, 0.38f, 0.38f), P(0.14f, 0.15f, 0.15f));
        Gurney(left, V(0.5f, 0f, 0f));
        FinishFront(left);

        Transform right = FrontBlock(1, P(0.12f, 0.25f, 0.12f), P(0.14f, 0.15f, 0.15f));
        BrokenFence(right, V(-0.5f, 0f, 0f));
        FinishFront(right);
    }

    private void CellBlock()
    {
        SceneryMesh.Paint stone = P(0.42f, 0.44f, 0.4f);
        SceneryMesh.Paint dark = P(0.03f, 0.03f, 0.04f);
        SceneryMesh.Paint bars = P(0.7f, 0.72f, 0.75f);
        SceneryMesh.Paint lamp = P(0.7f, 1f, 0.6f, 2f);

        SceneryMesh m = new SceneryMesh();
        float z = 23f;
        m.Box(V(0f, 3.5f, z), V(64f, 7f, 1.5f), stone);
        for (float x = -30f; x <= 30f; x += 3f) m.Brick(V(x, 7.3f, z), V(1.6f, 0.6f, 1.6f), stone);
        float front = z - 0.76f;
        for (float x = -27f; x <= 27.1f; x += 6f)
        {
            m.Box(V(x, 2.1f, front), V(3f, 4.2f, 0.06f), dark);
            for (int i = 0; i < 6; i++) m.Cylinder(V(x - 1.25f + i * 0.5f, 2.1f, front - 0.12f), 0.07f, 4.2f, bars, 6);
            m.Box(V(x, 3.0f, front - 0.12f), V(3f, 0.12f, 0.12f), bars);
            m.Box(V(x, 4.25f, front - 0.1f), V(3.2f, 0.15f, 0.2f), bars);
            m.Box(V(x + 3f, 5.6f, front - 0.05f), V(0.8f, 0.8f, 0.1f), P(0.05f, 0.06f, 0.05f));    // high window
            m.Box(V(x + 3f, 5.6f, front - 0.12f), V(0.08f, 0.8f, 0.08f), bars);
            m.Box(V(x, 4.7f, front - 0.25f), V(0.5f, 0.2f, 0.4f), lamp);
        }
        Place(m, "CellBlock", Vector3.zero);
    }

    private void GuardTower(Vector3 position)
    {
        SceneryMesh.Paint legs = P(0.25f, 0.22f, 0.2f);
        SceneryMesh.Paint cabin = P(0.35f, 0.35f, 0.33f);
        SceneryMesh.Paint glass = P(0.6f, 0.8f, 0.5f, 0.5f);
        SceneryMesh.Paint roof = P(0.2f, 0.2f, 0.2f);

        SceneryMesh m = new SceneryMesh();
        foreach (float x in new[] { -1.6f, 1.6f })
        {
            foreach (float z in new[] { -1.6f, 1.6f })
                m.Cylinder(V(x, 4.5f, z), 0.25f, 9f, legs, 8);
            m.Box(V(x, 4.5f, 0f), V(0.15f, 4.6f, 0.15f), Quaternion.Euler(37f, 0f, 0f), legs);
        }
        m.Box(V(0f, 4.5f, -1.6f), V(0.15f, 4.6f, 0.15f), Quaternion.Euler(0f, 0f, 37f), legs);
        m.Box(V(0f, 4.5f, 1.6f), V(0.15f, 4.6f, 0.15f), Quaternion.Euler(0f, 0f, -37f), legs);
        m.Box(V(0f, 9.1f, 0f), V(4.6f, 0.2f, 4.6f), legs);
        m.Box(V(0f, 10.4f, 0f), V(4.4f, 2.4f, 4.4f), cabin);
        m.Box(V(0f, 10.7f, 0f), V(4.5f, 0.8f, 4.5f), glass);
        m.Brick(V(0f, 11.75f, 0f), V(5.2f, 0.3f, 5.2f), roof);
        m.Box(V(0f, 12.3f, 0f), V(3.4f, 0.8f, 3.4f), Quaternion.Euler(0f, 45f, 0f), roof);
        m.Box(V(-1.2f, 11.2f, -2.45f), V(0.9f, 0.6f, 0.6f), roof);                      // searchlight body
        m.Box(V(-1.65f, 11.2f, -2.45f), V(0.06f, 0.48f, 0.48f), P(1f, 1f, 0.85f, 3f));
        GameObject tower = Place(m, "GuardTower", position);

        // Searchlight sweeping down over the yard behind the stage.
        SearchBeam(V(-1.65f, 11.2f, -2.45f), -150f, 28f, 24f, 1.4f, 0.12f, tower.transform);
    }

    private void ElectricChair(Vector3 position)
    {
        SceneryMesh.Paint wood = P(0.4f, 0.25f, 0.12f);
        SceneryMesh.Paint strap = P(0.06f, 0.05f, 0.05f);
        SceneryMesh.Paint metal = P(0.6f, 0.6f, 0.62f);

        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.08f, 0f), V(1.9f, 0.16f, 1.9f), metal);
        foreach (float x in new[] { -0.55f, 0.55f })
            foreach (float z in new[] { -0.5f, 0.5f })
                m.Box(V(x, 0.55f, z), V(0.2f, 0.8f, 0.2f), wood);
        m.Box(V(0f, 1.05f, 0f), V(1.4f, 0.3f, 1.3f), wood);
        m.Box(V(0f, 2.0f, 0.55f), V(1.4f, 2.0f, 0.25f), wood);
        m.Box(V(-0.62f, 1.45f, -0.05f), V(0.25f, 0.18f, 1.25f), wood);
        m.Box(V(0.62f, 1.45f, -0.05f), V(0.25f, 0.18f, 1.25f), wood);
        m.Box(V(-0.62f, 1.47f, -0.3f), V(0.3f, 0.2f, 0.15f), strap);
        m.Box(V(0.62f, 1.47f, -0.3f), V(0.3f, 0.2f, 0.15f), strap);
        m.Box(V(0f, 2.3f, 0.41f), V(1.45f, 0.18f, 0.05f), strap);
        m.Cylinder(V(0f, 3.15f, 0.35f), 0.42f, 0.35f, metal, 12);
        m.Cylinder(V(0f, 3.45f, 0.35f), 0.08f, 0.3f, metal, 6);
        m.Box(V(0.7f, 3.5f, 0.55f), V(1.4f, 0.06f, 0.06f), strap);
        m.Box(V(1.4f, 1.8f, 0.6f), V(0.06f, 3.4f, 0.06f), strap);
        m.Box(V(1.5f, 0.6f, 0.6f), V(0.6f, 1.0f, 0.5f), metal);                        // switch box
        m.Box(V(1.5f, 0.8f, 0.34f), V(0.1f, 0.35f, 0.04f), P(0.6f, 0.85f, 1f, 3f));
        m.Ball(V(0f, 3.66f, 0.35f), V(0.18f, 0.18f, 0.18f), P(0.6f, 0.85f, 1f, 4f));
        Place(m, "ElectricChair", position);
    }

    private void Ambulance(Vector3 position, float yRotation)
    {
        SceneryMesh.Paint white = P(0.92f, 0.92f, 0.9f);
        SceneryMesh.Paint red = P(0.8f, 0.1f, 0.1f);
        SceneryMesh.Paint glass = P(0.25f, 0.35f, 0.5f);
        SceneryMesh.Paint tyre = P(0.04f, 0.04f, 0.04f);
        SceneryMesh.Paint hub = P(0.6f, 0.6f, 0.62f);

        SceneryMesh m = new SceneryMesh();
        m.Box(V(-0.5f, 1.5f, 0f), V(5.2f, 2.2f, 2.3f), white);
        m.Box(V(2.8f, 1.15f, 0f), V(1.4f, 1.5f, 2.2f), white);
        m.Box(V(3.52f, 1.5f, 0f), V(0.06f, 0.6f, 2.0f), glass);
        m.Box(V(2.8f, 1.55f, 0f), V(1.0f, 0.55f, 2.24f), glass);
        m.Box(V(0.3f, 1.2f, 0f), V(6.6f, 0.3f, 2.34f), red);
        m.Box(V(-0.8f, 1.95f, -1.17f), V(1.0f, 0.3f, 0.02f), red);
        m.Box(V(-0.8f, 1.95f, -1.17f), V(0.3f, 1.0f, 0.02f), red);
        m.Box(V(-0.8f, 1.95f, 1.17f), V(1.0f, 0.3f, 0.02f), red);
        m.Box(V(-0.8f, 1.95f, 1.17f), V(0.3f, 1.0f, 0.02f), red);
        m.Studs(V(-0.5f, 2.6f, 0f), 5.0f, 2.2f, white);
        m.Box(V(3.52f, 0.8f, 0.7f), V(0.05f, 0.2f, 0.4f), P(1f, 1f, 0.85f, 1.6f));
        m.Box(V(3.52f, 0.8f, -0.7f), V(0.05f, 0.2f, 0.4f), P(1f, 1f, 0.85f, 1.6f));
        m.Wheel(V(2.6f, 0.45f, 1.05f), 0.45f, 0.35f, tyre, hub);
        m.Wheel(V(2.6f, 0.45f, -1.05f), 0.45f, 0.35f, tyre, hub);
        m.Wheel(V(-1.8f, 0.45f, 1.05f), 0.45f, 0.35f, tyre, hub);
        m.Wheel(V(-1.8f, 0.45f, -1.05f), 0.45f, 0.35f, tyre, hub);
        GameObject van = Place(m, "Ambulance", position, yRotation);

        SceneryMesh a = new SceneryMesh();
        a.Box(V(1.7f, 2.85f, -0.55f), V(0.45f, 0.22f, 0.6f), P(1f, 0.08f, 0.08f, 4f));
        SceneryMesh b = new SceneryMesh();
        b.Box(V(1.7f, 2.85f, 0.55f), V(0.45f, 0.22f, 0.6f), P(1f, 1f, 1f, 3f));
        GameObject ra = Place(a, "LightA", Vector3.zero, 0f, van.transform);
        GameObject rb = Place(b, "LightB", Vector3.zero, 0f, van.transform);
        SceneryMotion blink = Motion(van, SceneryMotion.Kind.Blink);
        blink.lightA = ra.GetComponent<Renderer>();
        blink.lightB = rb.GetComponent<Renderer>();
        blink.speed = 0.4f;
    }

    private void ArkhamSkyline()
    {
        System.Random rng = new System.Random(11);
        SceneryMesh.Paint stone = P(0.2f, 0.21f, 0.22f);
        SceneryMesh.Paint roof = P(0.12f, 0.12f, 0.14f);
        SceneryMesh.Paint lit = P(0.75f, 0.9f, 0.45f, 1.4f);
        SceneryMesh.Paint dark = P(0.06f, 0.07f, 0.07f);

        SceneryMesh m = new SceneryMesh();
        Building(m, 0f, 78f, 60f, 10f, 16f, stone, lit, dark, rng, 0.3f);
        Building(m, -42f, 82f, 22f, 10f, 12f, stone, lit, dark, rng, 0.25f);
        Building(m, 42f, 82f, 22f, 10f, 12f, stone, lit, dark, rng, 0.25f);
        // Pointed roofs: boxes turned 45 degrees.
        m.Box(V(-18f, 16f, 78f), V(11f, 11f, 10f), Quaternion.Euler(0f, 0f, 45f), roof);
        m.Box(V(18f, 16f, 78f), V(11f, 11f, 10f), Quaternion.Euler(0f, 0f, 45f), roof);
        m.Box(V(-42f, 12f, 82f), V(9f, 9f, 10f), Quaternion.Euler(0f, 0f, 45f), roof);
        m.Box(V(42f, 12f, 82f), V(9f, 9f, 10f), Quaternion.Euler(0f, 0f, 45f), roof);
        // Central tower with a clock.
        m.Box(V(0f, 15f, 75f), V(10f, 30f, 10f), stone);
        m.Box(V(0f, 31f, 75f), V(7.5f, 7.5f, 10f), Quaternion.Euler(0f, 0f, 45f), roof);
        m.CylinderZ(V(0f, 24f, 69.9f), 3f, 0.3f, P(0.85f, 0.9f, 0.7f, 1.2f), 24);
        m.Box(V(0f, 24.8f, 69.7f), V(0.25f, 1.8f, 0.1f), dark);
        m.Box(V(0.6f, 24f, 69.7f), V(1.4f, 0.25f, 0.1f), dark);
        foreach (float x in new[] { -30f, -6f, 6f, 30f })
        {
            m.Box(V(x, 19f, 73f), V(1.4f, 6f, 1.4f), stone);
            m.Box(V(x, 22.6f, 73f), V(1f, 1f, 1f), Quaternion.Euler(0f, 0f, 45f), roof);
        }
        Place(m, "Asylum", Vector3.zero);

        // A searchlight on the tower sweeping the sky.
        SearchBeam(V(0f, 34f, 74f), 70f, 35f, 60f, 3.5f, 0.06f, null);
    }

    private void Gurney(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint metal = P(0.7f, 0.72f, 0.75f);
        SceneryMesh.Paint sheet = P(0.92f, 0.94f, 0.95f);
        SceneryMesh.Paint black = P(0.05f, 0.05f, 0.05f);
        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.95f, 0f), V(3.2f, 0.12f, 1.1f), metal);
        m.Box(V(0f, 1.12f, 0f), V(3.0f, 0.22f, 1.0f), sheet);
        m.Box(V(-1.2f, 1.3f, 0f), V(0.6f, 0.18f, 0.7f), sheet);                       // pillow
        foreach (float x in new[] { -1.4f, 1.4f })
            foreach (float z in new[] { -0.45f, 0.45f })
            {
                m.Box(V(x, 0.5f, z), V(0.08f, 0.8f, 0.08f), metal);
                m.Wheel(V(x, 0.1f, z), 0.1f, 0.08f, black, metal);
            }
        m.Box(V(0.2f, 1.3f, -0.48f), V(0.6f, 0.08f, 0.05f), P(0.45f, 0.3f, 0.15f));      // strap
        m.Box(V(0.2f, 1.3f, 0.48f), V(0.6f, 0.08f, 0.05f), P(0.45f, 0.3f, 0.15f));
        Place(m, "Gurney", position, -12f, parent);
    }

    private void BrokenFence(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint iron = P(0.1f, 0.1f, 0.12f);
        SceneryMesh m = new SceneryMesh();
        float[] lean = { 0f, -6f, 4f, -18f, -35f, 10f, 0f };
        for (int i = 0; i < lean.Length; i++)
        {
            float x = -3f + i * 1f;
            Quaternion q = Quaternion.Euler(0f, 0f, lean[i]);
            m.Box(V(x, 1.1f, 0f), V(0.1f, 2.2f, 0.1f), q, iron);
            m.Box(V(x, 2.25f, 0f) + q * V(0f, 0.1f, 0f), V(0.12f, 0.25f, 0.12f), Quaternion.Euler(0f, 45f, lean[i]), iron);
        }
        m.Box(V(-1.5f, 0.4f, 0f), V(3.2f, 0.1f, 0.1f), iron);
        m.Box(V(-1.6f, 1.9f, 0f), V(3.0f, 0.1f, 0.1f), Quaternion.Euler(0f, 0f, -4f), iron);
        m.Box(V(2.4f, 0.4f, 0f), V(1.4f, 0.1f, 0.1f), Quaternion.Euler(0f, 0f, 20f), iron);
        m.Box(V(1.2f, 0.07f, -0.6f), V(1.5f, 0.1f, 0.1f), Quaternion.Euler(0f, 30f, 0f), iron);  // fallen bar
        // Barbed wire loops.
        for (int i = 0; i < 6; i++)
            m.CylinderZ(V(-2.6f + i * 0.5f, 2.35f, 0f), 0.22f, 0.04f, P(0.5f, 0.5f, 0.52f), 8);
        Place(m, "BrokenFence", position, 0f, parent);
    }

    // ====================================================================
    // ACE Chemicals
    // ====================================================================

    private void BuildAce()
    {
        backgroundTint = new Color(0.55f, 0.72f, 0.58f, 1f);

        Street(P(0.24f, 0.26f, 0.27f), P(0.12f, 0.13f, 0.13f));
        SceneryMesh floor = new SceneryMesh();
        SceneryMesh.Paint yellow = P(0.95f, 0.75f, 0.1f);
        SceneryMesh.Paint black = P(0.05f, 0.05f, 0.05f);
        for (float x = -89f; x < 90f; x += 1f)
            floor.Box(V(x, 0.03f, 5.6f), V(1f, 0.06f, 0.8f), Mathf.RoundToInt(x) % 2 == 0 ? yellow : black);
        Place(floor, "HazardStripe", Vector3.zero);

        Vat(V(-17f, 0f, 14f), 3f, 5f, 21);
        Vat(V(-6f, 0f, 19f), 3.8f, 6.5f, 22);
        Vat(V(19f, 0f, 15f), 3.2f, 5.5f, 23);
        Pipes();
        Crane();
        Forklift(V(4f, 0f, 9f), 0f);
        BarrelStack(V(-27f, 0f, 9f));
        BarrelStack(V(28f, 0f, 9.5f));
        AceSkyline();

        // Front: stacked barrels on the left, a warning sign on the right.
        Transform left = FrontBlock(-1, P(0.24f, 0.26f, 0.27f), P(0.12f, 0.13f, 0.13f));
        FrontBarrels(left, V(0.5f, 0f, 0f));
        FinishFront(left);

        Transform right = FrontBlock(1, P(0.24f, 0.26f, 0.27f), P(0.12f, 0.13f, 0.13f));
        WarningSign(right, V(-1f, 0f, 0f));
        FinishFront(right);
    }

    private void Vat(Vector3 position, float radius, float height, int seed)
    {
        SceneryMesh.Paint metal = P(0.5f, 0.53f, 0.55f);
        SceneryMesh.Paint band = P(0.33f, 0.35f, 0.36f);
        SceneryMesh.Paint goo = P(0.3f, 1f, 0.2f, 2.2f);

        SceneryMesh m = new SceneryMesh();
        float bottom = 1.2f;
        foreach (float x in new[] { -radius * 0.6f, radius * 0.6f })
            foreach (float z in new[] { -radius * 0.6f, radius * 0.6f })
                m.Cylinder(V(x, bottom * 0.5f, z), 0.25f, bottom, band, 8);
        m.Cylinder(V(0f, bottom + height * 0.5f, 0f), radius, height, metal, 22);
        for (int i = 0; i < 3; i++)
            m.Cylinder(V(0f, bottom + 0.4f + i * (height - 0.8f) * 0.5f, 0f), radius + 0.08f, 0.25f, band, 22);
        float top = bottom + height;
        m.Cylinder(V(0f, top + 0.15f, 0f), radius + 0.15f, 0.3f, Quaternion.identity, band, 22, false);
        m.Cylinder(V(0f, top - 0.1f, 0f), radius - 0.1f, 0.1f, goo, 20);
        // Level window on the front.
        m.Box(V(radius * 0.35f, bottom + height * 0.45f, -radius * 0.94f), V(0.45f, height * 0.6f, 0.1f), goo);
        // Ladder on the front.
        float lx = -radius * 0.4f;
        float lz = -radius * 0.93f - 0.15f;
        m.Box(V(lx - 0.3f, bottom + height * 0.5f, lz), V(0.08f, height + 0.6f, 0.08f), band);
        m.Box(V(lx + 0.3f, bottom + height * 0.5f, lz), V(0.08f, height + 0.6f, 0.08f), band);
        for (float y = bottom + 0.3f; y < top + 0.3f; y += 0.5f) m.Box(V(lx, y, lz), V(0.6f, 0.06f, 0.06f), band);
        GameObject vat = Place(m, "Vat", position);

        // Bubbles popping out of the chemicals.
        System.Random rng = new System.Random(seed);
        SceneryMesh.Paint bubble = P(0.45f, 1f, 0.3f, 2.5f);
        for (int i = 0; i < 7; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float d = (float)rng.NextDouble() * (radius - 0.7f);
            SceneryMesh b = new SceneryMesh();
            b.Ball(Vector3.zero, Vector3.one * 0.5f, bubble, 5, 8);
            GameObject go = Place(b, "Bubble", V(Mathf.Cos(a) * d, top - 0.05f, Mathf.Sin(a) * d), 0f, vat.transform);
            SceneryMotion rise = Motion(go, SceneryMotion.Kind.Rise);
            rise.riseHeight = 1.4f + (float)rng.NextDouble();
            rise.speed = 0.9f + (float)rng.NextDouble() * 0.6f;
            rise.growTo = 1.8f;
            rise.phase = (float)rng.NextDouble();
        }
    }

    private void Pipes()
    {
        SceneryMesh.Paint pipe = P(0.4f, 0.45f, 0.42f);
        SceneryMesh.Paint greenPipe = P(0.2f, 0.45f, 0.25f);
        SceneryMesh.Paint valve = P(0.8f, 0.12f, 0.1f);
        SceneryMesh m = new SceneryMesh();
        m.CylinderX(V(-11.5f, 7.0f, 16.5f), 0.35f, 8f, pipe);
        m.CylinderX(V(6.5f, 6.6f, 17f), 0.35f, 22f, greenPipe);
        m.Cylinder(V(-24f, 3.5f, 17f), 0.4f, 7f, pipe, 12);
        m.CylinderX(V(-21f, 7.0f, 17f), 0.4f, 6f, pipe);
        m.Cylinder(V(13f, 3.3f, 20f), 0.35f, 6.6f, greenPipe, 12);
        m.CylinderZ(V(13f, 6.6f, 18.5f), 0.35f, 3f, greenPipe);
        m.CylinderZ(V(-11.5f, 7.0f, 16.1f), 0.5f, 0.2f, valve, 10);
        m.CylinderZ(V(1f, 6.6f, 16.6f), 0.5f, 0.2f, valve, 10);
        m.Box(V(1f, 7.25f, 16.6f), V(0.15f, 0.9f, 0.15f), valve);
        Place(m, "Pipes", Vector3.zero);
    }

    private void Crane()
    {
        SceneryMesh.Paint yellow = P(0.95f, 0.7f, 0.1f);
        SceneryMesh.Paint dark = P(0.15f, 0.15f, 0.16f);
        SceneryMesh m = new SceneryMesh();
        float z = 25f;
        foreach (float x in new[] { -30f, 30f })
        {
            m.Box(V(x, 7.5f, z), V(0.9f, 15f, 0.9f), yellow);
            for (float y = 1.5f; y < 14f; y += 3f)
                m.Box(V(x, y + 1.5f, z), V(0.12f, 3.6f, 0.12f), Quaternion.Euler(0f, 0f, x < 0 ? 30f : -30f), yellow);
        }
        m.Box(V(0f, 15.4f, z), V(61f, 1.2f, 1f), yellow);
        for (float x = -28f; x <= 28f; x += 4f) m.Box(V(x, 15.4f, z - 0.52f), V(0.25f, 1.0f, 0.05f), dark);
        Place(m, "CraneBeam", Vector3.zero);

        // The trolley rolls back and forth along the beam; the hook swings under it.
        SceneryMesh trolleyMesh = new SceneryMesh();
        trolleyMesh.Box(V(0f, 0f, 0f), V(2.2f, 0.8f, 1.6f), dark);
        trolleyMesh.Box(V(0f, 0.2f, -0.82f), V(1.6f, 0.25f, 0.05f), P(1f, 0.6f, 0.1f, 2f));
        GameObject trolley = Place(trolleyMesh, "CraneTrolley", V(-4f, 14.4f, z));
        SceneryMotion roll = Motion(trolley, SceneryMotion.Kind.Bob);
        roll.axis = Vector3.right;
        roll.amplitude = 12f;
        roll.frequency = 0.035f;

        GameObject swing = new GameObject("HookSwing");
        swing.transform.SetParent(trolley.transform, false);
        swing.transform.localPosition = V(0f, -0.4f, 0f);
        SceneryMesh hook = new SceneryMesh();
        hook.Cylinder(V(0f, -3f, 0f), 0.05f, 6f, dark, 6);
        hook.Box(V(0f, -6.2f, 0f), V(0.6f, 0.5f, 0.4f), yellow);
        hook.Box(V(0f, -6.9f, 0f), V(0.25f, 1.0f, 0.25f), dark);
        hook.Box(V(0.3f, -7.35f, 0f), V(0.85f, 0.25f, 0.25f), dark);
        hook.Box(V(0.6f, -7.05f, 0f), V(0.25f, 0.55f, 0.25f), dark);
        // A barrel hanging from the hook.
        hook.Box(V(0.25f, -7.8f, 0f), V(0.05f, 0.7f, 0.05f), dark);
        hook.Cylinder(V(0.25f, -8.75f, 0f), 0.5f, 1.2f, P(0.45f, 0.15f, 0.6f), 12);
        hook.Cylinder(V(0.25f, -8.75f, 0f), 0.52f, 0.25f, P(0.3f, 1f, 0.2f, 1.5f), 12);
        Place(hook, "Hook", Vector3.zero, 0f, swing.transform);
        SceneryMotion sway = Motion(swing, SceneryMotion.Kind.Sweep);
        sway.axis = Vector3.forward;
        sway.amplitude = 5f;
        sway.frequency = 0.3f;
    }

    private void Forklift(Vector3 position, float yRotation)
    {
        SceneryMesh.Paint yellow = P(0.95f, 0.75f, 0.1f);
        SceneryMesh.Paint dark = P(0.12f, 0.12f, 0.13f);
        SceneryMesh.Paint tyre = P(0.04f, 0.04f, 0.04f);
        SceneryMesh.Paint wood = P(0.55f, 0.38f, 0.2f);

        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.85f, 0f), V(2.2f, 1.1f, 1.5f), yellow);
        m.Box(V(-1.35f, 0.9f, 0f), V(0.6f, 1.1f, 1.5f), dark);
        m.Box(V(-0.3f, 1.65f, 0f), V(0.6f, 0.5f, 0.7f), dark);                        // seat
        foreach (float x in new[] { -0.9f, 0.7f })
            foreach (float z in new[] { -0.65f, 0.65f })
                m.Box(V(x, 2.2f, z), V(0.1f, 1.6f, 0.1f), dark);
        m.Brick(V(-0.1f, 3.05f, 0f), V(1.8f, 0.12f, 1.5f), yellow);
        m.Box(V(1.3f, 1.9f, -0.5f), V(0.15f, 3.2f, 0.15f), dark);                    // mast
        m.Box(V(1.3f, 1.9f, 0.5f), V(0.15f, 3.2f, 0.15f), dark);
        m.Box(V(1.3f, 3.4f, 0f), V(0.15f, 0.15f, 1.1f), dark);
        m.Box(V(2.0f, 0.55f, -0.4f), V(1.3f, 0.1f, 0.2f), dark);                     // forks
        m.Box(V(2.0f, 0.55f, 0.4f), V(1.3f, 0.1f, 0.2f), dark);
        m.Box(V(2.0f, 0.7f, 0f), V(1.4f, 0.2f, 1.2f), wood);                         // pallet
        m.Cylinder(V(2.0f, 1.35f, 0f), 0.45f, 1.1f, P(0.45f, 0.15f, 0.6f), 12);       // barrel
        m.Cylinder(V(2.0f, 1.35f, 0f), 0.47f, 0.22f, P(0.3f, 1f, 0.2f, 1.5f), 12);
        m.Box(V(0.2f, 3.2f, 0f), V(0.3f, 0.15f, 0.3f), P(1f, 0.6f, 0.1f, 2.5f));
        m.Wheel(V(0.7f, 0.35f, -0.78f), 0.35f, 0.3f, tyre, yellow);
        m.Wheel(V(0.7f, 0.35f, 0.78f), 0.35f, 0.3f, tyre, yellow);
        m.Wheel(V(-1.0f, 0.3f, -0.78f), 0.3f, 0.3f, tyre, yellow);
        m.Wheel(V(-1.0f, 0.3f, 0.78f), 0.3f, 0.3f, tyre, yellow);
        Place(m, "Forklift", position, yRotation);
    }

    private void BarrelStack(Vector3 position)
    {
        SceneryMesh.Paint purple = P(0.45f, 0.15f, 0.6f);
        SceneryMesh.Paint green = P(0.2f, 0.5f, 0.2f);
        SceneryMesh.Paint goo = P(0.3f, 1f, 0.2f, 1.5f);
        SceneryMesh m = new SceneryMesh();
        Vector3[] spots = { V(-0.6f, 0.6f, 0f), V(0.6f, 0.6f, 0f), V(0f, 0.6f, 1.0f), V(0f, 1.8f, 0.4f) };
        for (int i = 0; i < spots.Length; i++)
        {
            m.Cylinder(spots[i], 0.55f, 1.2f, i % 2 == 0 ? purple : green, 12);
            m.Cylinder(spots[i], 0.57f, 0.22f, goo, 12);
        }
        m.Box(V(0f, 0.05f, 0.3f), V(2.6f, 0.1f, 2.4f), P(0.55f, 0.38f, 0.2f));
        Place(m, "Barrels", position);
    }

    private void AceSkyline()
    {
        System.Random rng = new System.Random(5);
        SceneryMesh.Paint wall = P(0.28f, 0.3f, 0.28f);
        SceneryMesh.Paint roof = P(0.18f, 0.19f, 0.18f);
        SceneryMesh.Paint lit = P(0.6f, 1f, 0.5f, 1.4f);
        SceneryMesh.Paint dark = P(0.07f, 0.08f, 0.07f);
        SceneryMesh.Paint brick = P(0.45f, 0.2f, 0.15f);

        SceneryMesh m = new SceneryMesh();
        Building(m, -4f, 76f, 50f, 12f, 14f, wall, lit, dark, rng, 0.35f);
        Building(m, -48f, 82f, 26f, 10f, 10f, wall, lit, dark, rng, 0.3f);
        Building(m, 42f, 80f, 28f, 10f, 11f, wall, lit, dark, rng, 0.3f);
        for (int i = 0; i < 6; i++)                                                        // saw-tooth roof
            m.Box(V(-24f + i * 8f, 15.5f, 76f), V(6f, 3f, 12f), Quaternion.Euler(0f, 0f, 30f), roof);

        float[] chimneys = { -24f, -15f, 22f };
        foreach (float x in chimneys)
        {
            m.Cylinder(V(x, 15f, 79f), 1.6f, 30f, brick, 14);
            m.Cylinder(V(x, 22f, 79f), 1.7f, 0.6f, roof, 14);
            m.Cylinder(V(x, 29.8f, 79f), 1.75f, 0.6f, roof, 14);
        }

        // The ACE sign on a board above the factory.
        float pixel = 2.2f;
        float width = SceneryMesh.LettersWidth("ACE", pixel);
        m.Box(V(-4f, 22.5f, 72f), V(width + 3f, pixel * 5f + 3f, 0.6f), P(0.08f, 0.08f, 0.09f));
        m.Box(V(-4f - width * 0.3f, 16f, 72.5f), V(0.5f, 4f, 0.5f), roof);
        m.Box(V(-4f + width * 0.3f, 16f, 72.5f), V(0.5f, 4f, 0.5f), roof);
        m.Letters("ACE", V(-4f - width * 0.5f, 22.5f - pixel * 2.5f, 71.55f), pixel, 0.4f, P(0.95f, 1f, 0.9f, 2.2f));
        Place(m, "Factory", Vector3.zero);

        // Smoke rising out of the chimneys.
        for (int c = 0; c < chimneys.Length; c++)
        {
            for (int i = 0; i < 5; i++)
            {
                SceneryMesh puff = new SceneryMesh();
                puff.Ball(Vector3.zero, Vector3.one * 2.4f, Clear(0.62f, 0.72f, 0.6f, 0.3f), 5, 8);
                GameObject go = PlaceClear(puff, "Smoke", V(chimneys[c], 30.5f, 79f));
                SceneryMotion rise = Motion(go, SceneryMotion.Kind.Rise);
                rise.riseHeight = 16f;
                rise.speed = 2.2f;
                rise.growTo = 3f;
                rise.phase = i / 5f + c * 0.13f;
            }
        }
    }

    private void FrontBarrels(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint purple = P(0.45f, 0.15f, 0.6f);
        SceneryMesh.Paint green = P(0.2f, 0.5f, 0.2f);
        SceneryMesh.Paint goo = P(0.3f, 1f, 0.2f, 2f);
        SceneryMesh m = new SceneryMesh();
        m.Cylinder(V(-0.6f, 0.6f, 0f), 0.55f, 1.2f, purple, 12);
        m.Cylinder(V(0.6f, 0.6f, 0f), 0.55f, 1.2f, green, 12);
        m.Cylinder(V(0f, 1.8f, 0f), 0.55f, 1.2f, purple, 12);
        m.Cylinder(V(-0.6f, 0.6f, 0f), 0.57f, 0.22f, goo, 12);
        m.Cylinder(V(0.6f, 0.6f, 0f), 0.57f, 0.22f, goo, 12);
        m.Cylinder(V(0f, 1.8f, 0f), 0.57f, 0.22f, goo, 12);
        m.Cylinder(V(2.0f, 0.4f, 0.3f), 0.55f, 1.2f, Quaternion.Euler(0f, 0f, 90f), green, 12);   // tipped over
        m.Cylinder(V(2.9f, 0.03f, 0.2f), 1.1f, 0.05f, goo, 16);                                     // spill
        Place(m, "FrontBarrels", position, 0f, parent);
    }

    private void WarningSign(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint post = P(0.3f, 0.3f, 0.32f);
        SceneryMesh.Paint yellow = P(0.95f, 0.8f, 0.1f);
        SceneryMesh.Paint black = P(0.05f, 0.05f, 0.05f);
        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.05f, 0f), V(0.6f, 0.1f, 0.6f), post);
        m.Cylinder(V(0f, 1.1f, 0.06f), 0.07f, 2.2f, post, 8);
        m.Box(V(0f, 2.1f, 0f), V(1.35f, 1.35f, 0.08f), Quaternion.Euler(0f, 0f, 45f), black);
        m.Box(V(0f, 2.1f, -0.01f), V(1.2f, 1.2f, 0.08f), Quaternion.Euler(0f, 0f, 45f), yellow);
        float px = 0.17f;
        m.Letters("!", V(-px * 1.5f, 2.1f - px * 2.5f, -0.07f), px, 0.04f, black);
        m.Cylinder(V(1.6f, 0.03f, -0.2f), 0.8f, 0.05f, P(0.3f, 1f, 0.2f, 2f), 16);
        Place(m, "WarningSign", position, 0f, parent);
    }

    // ====================================================================
    // Joker's Funhouse
    // ====================================================================

    private void BuildFunhouse()
    {
        backgroundTint = new Color(0.72f, 0.6f, 0.8f, 1f);

        SceneryMesh.Paint plank = P(0.45f, 0.3f, 0.17f);
        Street(plank, P(0.22f, 0.15f, 0.09f));
        SceneryMesh boards = new SceneryMesh();
        for (float z = 5.6f; z < StreetBackZ; z += 1.2f)
            boards.Box(V(0f, 0.02f, z), V(180f, 0.04f, 0.08f), P(0.3f, 0.2f, 0.1f));
        Place(boards, "Boardwalk", Vector3.zero);

        Coaster();
        Carousel(V(-16f, 0f, 12.5f));
        JokerHead(V(17f, 0f, 18f));
        Balloons(V(4f, 0f, 8f), 1);
        Balloons(V(-27f, 0f, 9f), 2);
        Balloons(V(29f, 0f, 10f), 3);
        PopcornStand(V(-4f, 0f, 8.2f));
        FairLights();
        FerrisWheel(V(-32f, 0f, 72f));
        BigTop(V(28f, 0f, 76f));

        // Front: a bumper car on the left, a prize booth on the right.
        Transform left = FrontBlock(-1, plank, P(0.22f, 0.15f, 0.09f));
        BumperCar(left, V(0.5f, 0f, 0f));
        FinishFront(left);

        Transform right = FrontBlock(1, plank, P(0.22f, 0.15f, 0.09f));
        PrizeBooth(right, V(-0.5f, 0f, 0f));
        FinishFront(right);
    }

    private const float CoasterZ = 22f;
    private const float CoasterY = 7f;
    private const float CoasterWave = 3f;
    private const float CoasterK = 0.1f;
    private const float CoasterMinX = -75f;
    private const float CoasterMaxX = 75f;

    private void Coaster()
    {
        SceneryMesh.Paint rail = P(0.5f, 0.2f, 0.65f);
        SceneryMesh.Paint tie = P(0.3f, 0.2f, 0.12f);
        SceneryMesh.Paint support = P(0.8f, 0.12f, 0.15f);

        SceneryMesh m = new SceneryMesh();
        float step = 1.5f;
        for (float x = CoasterMinX; x < CoasterMaxX; x += step)
        {
            float y0 = SceneryMotion.TrackY(x, CoasterY, CoasterWave, CoasterK);
            float y1 = SceneryMotion.TrackY(x + step, CoasterY, CoasterWave, CoasterK);
            Vector3 mid = V(x + step * 0.5f, (y0 + y1) * 0.5f, CoasterZ);
            float len = Mathf.Sqrt(step * step + (y1 - y0) * (y1 - y0));
            Quaternion q = Quaternion.Euler(0f, 0f, Mathf.Atan2(y1 - y0, step) * Mathf.Rad2Deg);
            m.Box(mid + V(0f, 0f, -0.7f), V(len + 0.02f, 0.18f, 0.18f), q, rail);
            m.Box(mid + V(0f, 0f, 0.7f), V(len + 0.02f, 0.18f, 0.18f), q, rail);
            m.Box(mid + V(0f, -0.15f, 0f), V(0.3f, 0.12f, 1.7f), q, tie);
        }
        for (float x = CoasterMinX + 3f; x < CoasterMaxX; x += 6f)
        {
            float y = SceneryMotion.TrackY(x, CoasterY, CoasterWave, CoasterK) - 0.25f;
            m.Box(V(x, y * 0.5f, CoasterZ - 0.7f), V(0.35f, y, 0.35f), support);
            m.Box(V(x, y * 0.5f, CoasterZ + 0.7f), V(0.35f, y, 0.35f), support);
            m.Box(V(x, y * 0.5f, CoasterZ), V(0.12f, y, 0.12f), Quaternion.Euler(30f, 0f, 0f), support);
        }
        Place(m, "CoasterTrack", Vector3.zero);

        SceneryMesh.Paint[] colors = { P(0.5f, 0.15f, 0.7f), P(0.2f, 0.7f, 0.25f), P(1f, 0.5f, 0.1f) };
        for (int i = 0; i < colors.Length; i++)
        {
            SceneryMesh cart = new SceneryMesh();
            cart.Box(V(0f, 0.75f, 0f), V(2.8f, 0.9f, 1.8f), colors[i]);
            cart.Box(V(-0.95f, 1.45f, 0f), V(0.3f, 0.8f, 1.6f), P(0.1f, 0.1f, 0.12f));
            cart.Box(V(0.45f, 1.45f, 0f), V(0.3f, 0.6f, 1.6f), P(0.1f, 0.1f, 0.12f));
            cart.CylinderZ(V(0.9f, 1.55f, 0f), 0.06f, 1.6f, P(0.8f, 0.8f, 0.82f), 6);
            cart.Studs(V(0f, 1.2f, 0f), 2.4f, 1.6f, colors[i]);
            if (i == 0)
            {
                cart.Box(V(1.5f, 0.75f, 0f), V(0.3f, 0.6f, 1.4f), P(0.95f, 0.95f, 0.9f));   // grinning nose
                cart.Box(V(1.66f, 0.62f, 0f), V(0.04f, 0.15f, 1.0f), P(0.85f, 0.05f, 0.1f));
                cart.Box(V(1.66f, 0.95f, -0.35f), V(0.04f, 0.15f, 0.2f), P(0.05f, 0.05f, 0.05f));
                cart.Box(V(1.66f, 0.95f, 0.35f), V(0.04f, 0.15f, 0.2f), P(0.05f, 0.05f, 0.05f));
            }
            cart.Wheel(V(0.8f, 0.2f, -0.7f), 0.2f, 0.15f, P(0.1f, 0.1f, 0.1f), P(0.6f, 0.6f, 0.62f));
            cart.Wheel(V(-0.8f, 0.2f, -0.7f), 0.2f, 0.15f, P(0.1f, 0.1f, 0.1f), P(0.6f, 0.6f, 0.62f));
            cart.Wheel(V(0.8f, 0.2f, 0.7f), 0.2f, 0.15f, P(0.1f, 0.1f, 0.1f), P(0.6f, 0.6f, 0.62f));
            cart.Wheel(V(-0.8f, 0.2f, 0.7f), 0.2f, 0.15f, P(0.1f, 0.1f, 0.1f), P(0.6f, 0.6f, 0.62f));
            GameObject go = Place(cart, "CoasterCart", V(-i * 3.1f, CoasterY, CoasterZ));
            SceneryMotion ride = Motion(go, SceneryMotion.Kind.Coaster);
            ride.speed = 10f;
            ride.minX = CoasterMinX;
            ride.maxX = CoasterMaxX;
            ride.trackY = CoasterY;
            ride.trackWave = CoasterWave;
            ride.trackK = CoasterK;
        }
    }

    private void Carousel(Vector3 position)
    {
        SceneryMesh.Paint cream = P(0.92f, 0.86f, 0.7f);
        SceneryMesh.Paint red = P(0.8f, 0.12f, 0.15f);
        SceneryMesh.Paint white = P(0.95f, 0.95f, 0.95f);
        SceneryMesh.Paint gold = P(0.9f, 0.72f, 0.25f);

        SceneryMesh baseMesh = new SceneryMesh();
        baseMesh.Cylinder(V(0f, 0.25f, 0f), 4.2f, 0.5f, cream, 24);
        GameObject root = Place(baseMesh, "Carousel", position);

        GameObject spinner = new GameObject("CarouselTop");
        spinner.transform.SetParent(root.transform, false);
        SceneryMesh top = new SceneryMesh();
        top.Cylinder(V(0f, 0.65f, 0f), 3.9f, 0.3f, red, 24);
        top.Cylinder(V(0f, 3.2f, 0f), 0.5f, 5f, gold, 12);
        top.Cylinder(V(0f, 5.75f, 0f), 4.3f, 0.5f, red, 24);
        top.Cylinder(V(0f, 6.25f, 0f), 3.3f, 0.5f, white, 20);
        top.Cylinder(V(0f, 6.75f, 0f), 2.2f, 0.5f, red, 16);
        top.Cylinder(V(0f, 7.25f, 0f), 1.0f, 0.5f, white, 12);
        top.Cylinder(V(0f, 8.0f, 0f), 0.06f, 1.0f, gold, 6);
        top.Box(V(0.35f, 8.3f, 0f), V(0.7f, 0.4f, 0.04f), P(0.3f, 0.8f, 0.3f));
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            top.Box(V(Mathf.Cos(a) * 4.32f, 5.6f, Mathf.Sin(a) * 4.32f), V(0.2f, 0.2f, 0.2f),
                    i % 2 == 0 ? P(1f, 0.9f, 0.5f, 3f) : P(1f, 0.4f, 0.6f, 3f));
        }
        Place(top, "Top", Vector3.zero, 0f, spinner.transform);

        SceneryMesh.Paint[] horseColors = { white, P(0.3f, 0.2f, 0.12f), P(0.15f, 0.15f, 0.15f), P(0.6f, 0.4f, 0.25f), white, P(0.5f, 0.15f, 0.65f) };
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI * 2f / 6f;
            Vector3 spot = V(Mathf.Cos(a) * 3f, 0f, Mathf.Sin(a) * 3f);
            SceneryMesh pole = new SceneryMesh();
            pole.Cylinder(spot + V(0f, 3.2f, 0f), 0.07f, 4.8f, gold, 6);
            Place(pole, "Pole", Vector3.zero, 0f, spinner.transform);

            SceneryMesh horse = new SceneryMesh();
            SceneryMesh.Paint coat = horseColors[i];
            horse.Box(V(0f, 0f, 0f), V(1.3f, 0.55f, 0.45f), coat);
            horse.Box(V(0.6f, 0.4f, 0f), V(0.3f, 0.7f, 0.3f), Quaternion.Euler(0f, 0f, -25f), coat);
            horse.Box(V(0.85f, 0.75f, 0f), V(0.6f, 0.28f, 0.28f), coat);
            horse.Box(V(0.5f, 0.6f, 0f), V(0.4f, 0.5f, 0.1f), Quaternion.Euler(0f, 0f, -25f), gold);   // mane
            foreach (float lx in new[] { -0.45f, 0.45f })
                foreach (float lz in new[] { -0.14f, 0.14f })
                    horse.Box(V(lx, -0.5f, lz), V(0.14f, 0.6f, 0.14f), Quaternion.Euler(0f, 0f, lx > 0 ? -20f : 20f), coat);
            horse.Box(V(-0.75f, 0.05f, 0f), V(0.35f, 0.12f, 0.12f), Quaternion.Euler(0f, 0f, -35f), gold);  // tail
            horse.Box(V(-0.05f, 0.33f, 0f), V(0.5f, 0.12f, 0.5f), red);                                    // saddle
            float yaw = -(a * Mathf.Rad2Deg + 90f);
            GameObject h = Place(horse, "Horse", spot + V(0f, 2.2f, 0f), yaw, spinner.transform);
            SceneryMotion bob = Motion(h, SceneryMotion.Kind.Bob);
            bob.axis = Vector3.up;
            bob.amplitude = 0.4f;
            bob.frequency = 0.45f;
            bob.phase = i / 6f;
        }

        SceneryMotion spin = Motion(spinner, SceneryMotion.Kind.Spin);
        spin.axis = Vector3.up;
        spin.speed = 22f;
    }

    private void JokerHead(Vector3 position)
    {
        SceneryMesh.Paint skin = P(0.95f, 0.95f, 0.9f);
        SceneryMesh.Paint hair = P(0.15f, 0.6f, 0.2f);
        SceneryMesh.Paint purple = P(0.45f, 0.15f, 0.6f);
        SceneryMesh.Paint red = P(0.85f, 0.05f, 0.1f);
        SceneryMesh.Paint black = P(0.04f, 0.04f, 0.04f);

        SceneryMesh m = new SceneryMesh();
        m.Brick(V(0f, 0.5f, 0f), V(6.5f, 1f, 5.5f), purple);
        m.Box(V(0f, 4.5f, 0f), V(6f, 6.6f, 5f), skin);
        m.Box(V(0f, 8.2f, 0.2f), V(6.4f, 1.4f, 5.4f), hair);
        m.Box(V(-3.1f, 6.2f, 0.4f), V(0.6f, 3.6f, 4.6f), hair);
        m.Box(V(3.1f, 6.2f, 0.4f), V(0.6f, 3.6f, 4.6f), hair);
        for (int i = 0; i < 5; i++)
            m.Box(V(-2.4f + i * 1.2f, 9.0f, -1.6f + (i % 2) * 0.8f), V(1f, 0.8f, 1f), Quaternion.Euler(0f, 0f, (i - 2) * 12f), hair);
        float front = -2.52f;
        m.Box(V(-1.4f, 6.6f, front - 0.05f), V(1.6f, 0.25f, 0.1f), Quaternion.Euler(0f, 0f, -12f), black);   // brows
        m.Box(V(1.4f, 6.6f, front - 0.05f), V(1.6f, 0.25f, 0.1f), Quaternion.Euler(0f, 0f, 12f), black);
        m.Box(V(-1.4f, 5.8f, front), V(1.1f, 0.8f, 0.1f), black);
        m.Box(V(1.4f, 5.8f, front), V(1.1f, 0.8f, 0.1f), black);
        m.Box(V(-1.4f, 5.8f, front - 0.06f), V(0.35f, 0.35f, 0.05f), P(1f, 0.9f, 0.2f, 2.5f));
        m.Box(V(1.4f, 5.8f, front - 0.06f), V(0.35f, 0.35f, 0.05f), P(1f, 0.9f, 0.2f, 2.5f));
        m.Ball(V(0f, 4.8f, front - 0.25f), V(0.8f, 0.8f, 0.8f), red);
        // The grin is the funhouse door.
        m.Box(V(0f, 2.6f, front), V(4.8f, 2.4f, 0.12f), red);
        m.Box(V(0f, 2.5f, front - 0.04f), V(3.8f, 1.6f, 0.1f), P(0.02f, 0.02f, 0.03f));
        for (int i = 0; i < 6; i++) m.Box(V(-1.6f + i * 0.64f, 3.15f, front - 0.08f), V(0.5f, 0.4f, 0.06f), skin);
        m.Box(V(-2.7f, 3.4f, front), V(0.8f, 0.4f, 0.12f), Quaternion.Euler(0f, 0f, 30f), red);
        m.Box(V(2.7f, 3.4f, front), V(0.8f, 0.4f, 0.12f), Quaternion.Euler(0f, 0f, -30f), red);
        Place(m, "JokerHead", position);
    }

    private void Balloons(Vector3 position, int seed)
    {
        System.Random rng = new System.Random(seed * 31);
        Color[] colors = { new Color(0.9f, 0.1f, 0.15f), new Color(0.2f, 0.7f, 0.25f), new Color(0.55f, 0.2f, 0.75f),
                           new Color(1f, 0.75f, 0.1f), new Color(0.15f, 0.5f, 0.95f) };
        GameObject root = new GameObject("Balloons");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = position;
        SceneryMesh stake = new SceneryMesh();
        stake.Box(V(0f, 0.3f, 0f), V(0.15f, 0.6f, 0.15f), P(0.3f, 0.2f, 0.12f));
        Place(stake, "Stake", Vector3.zero, 0f, root.transform);

        int count = 4 + rng.Next(2);
        for (int i = 0; i < count; i++)
        {
            float h = 3f + (float)rng.NextDouble() * 1.6f;
            float dx = ((float)rng.NextDouble() - 0.5f) * 1.6f;
            float dz = ((float)rng.NextDouble() - 0.5f) * 1.0f;
            Color c = colors[(i + seed) % colors.Length];
            SceneryMesh b = new SceneryMesh();
            b.Ball(V(dx, h, dz), V(0.8f, 1f, 0.8f), P(c.r, c.g, c.b, 0.35f), 6, 10);
            Vector3 top = V(dx, h - 0.5f, dz);
            Vector3 bottom = V(0f, 0.6f, 0f);
            Vector3 mid = (top + bottom) * 0.5f;
            b.Box(mid, V(0.03f, (top - bottom).magnitude, 0.03f), Quaternion.FromToRotation(Vector3.up, top - bottom), P(0.9f, 0.9f, 0.9f));
            GameObject go = Place(b, "Balloon", Vector3.zero, 0f, root.transform);
            SceneryMotion sway = Motion(go, SceneryMotion.Kind.Sweep);
            sway.axis = Vector3.forward;
            sway.amplitude = 4f;
            sway.frequency = 0.3f + (float)rng.NextDouble() * 0.2f;
            sway.phase = (float)rng.NextDouble();
        }
    }

    private void PopcornStand(Vector3 position)
    {
        SceneryMesh.Paint red = P(0.8f, 0.1f, 0.12f);
        SceneryMesh.Paint white = P(0.95f, 0.95f, 0.95f);
        SceneryMesh.Paint corn = P(1f, 0.95f, 0.7f, 0.3f);
        SceneryMesh.Paint gold = P(0.9f, 0.72f, 0.25f);
        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.85f, 0f), V(2.2f, 1.1f, 1.2f), red);
        m.Box(V(0f, 1.42f, 0f), V(2.3f, 0.08f, 1.3f), gold);
        foreach (float x in new[] { -1.05f, 1.05f })
            foreach (float z in new[] { -0.55f, 0.55f })
                m.Box(V(x, 1.95f, z), V(0.08f, 1.0f, 0.08f), gold);
        m.Box(V(0f, 1.95f, 0.58f), V(2.1f, 1.0f, 0.05f), P(0.95f, 0.85f, 0.4f));
        System.Random rng = new System.Random(3);
        for (int i = 0; i < 26; i++)
        {
            Vector3 p = V(((float)rng.NextDouble() - 0.5f) * 1.9f, 1.55f + (float)rng.NextDouble() * 0.5f, ((float)rng.NextDouble() - 0.5f) * 1.0f);
            m.Ball(p, Vector3.one * 0.28f, corn, 4, 6);
        }
        for (int i = 0; i < 6; i++)
            m.Box(V(0f, 2.55f, -0.65f + i * 0.26f), V(2.6f, 0.1f, 0.26f), i % 2 == 0 ? red : white);
        m.Box(V(0f, 2.85f, -0.62f), V(1.4f, 0.4f, 0.06f), P(1f, 0.8f, 0.2f, 1.2f));
        m.Wheel(V(-0.8f, 0.35f, -0.65f), 0.35f, 0.1f, P(0.1f, 0.1f, 0.1f), gold);
        m.Wheel(V(0.8f, 0.35f, -0.65f), 0.35f, 0.1f, P(0.1f, 0.1f, 0.1f), gold);
        Place(m, "PopcornStand", position);
    }

    // Strings of coloured bulbs over the boardwalk.
    private void FairLights()
    {
        SceneryMesh.Paint pole = P(0.25f, 0.18f, 0.1f);
        SceneryMesh.Paint[] bulbs = { P(1f, 0.3f, 0.3f, 3f), P(1f, 0.85f, 0.3f, 3f), P(0.4f, 1f, 0.4f, 3f), P(0.5f, 0.6f, 1f, 3f), P(1f, 0.4f, 1f, 3f) };
        SceneryMesh m = new SceneryMesh();
        float z = 27f;
        float[] poles = { -48f, -24f, 0f, 24f, 48f };
        foreach (float x in poles) m.Cylinder(V(x, 5.5f, z), 0.15f, 11f, pole, 6);
        int k = 0;
        for (int p = 0; p < poles.Length - 1; p++)
        {
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                float x = Mathf.Lerp(poles[p], poles[p + 1], t);
                float y = 10.8f - Mathf.Sin(t * Mathf.PI) * 2.2f;
                m.Box(V(x, y, z), V(0.3f, 0.3f, 0.3f), bulbs[k++ % bulbs.Length]);
            }
        }
        Place(m, "FairLights", Vector3.zero);
    }

    private void FerrisWheel(Vector3 position)
    {
        SceneryMesh.Paint frame = P(0.85f, 0.85f, 0.88f);
        SceneryMesh.Paint dark = P(0.3f, 0.3f, 0.33f);
        float hubY = 20f;
        float radius = 16f;

        SceneryMesh legs = new SceneryMesh();
        legs.Box(V(-5.2f, hubY * 0.5f, -1.5f), V(0.8f, hubY + 1f, 0.8f), Quaternion.Euler(0f, 0f, -15f), dark);
        legs.Box(V(5.2f, hubY * 0.5f, -1.5f), V(0.8f, hubY + 1f, 0.8f), Quaternion.Euler(0f, 0f, 15f), dark);
        legs.Box(V(-5.2f, hubY * 0.5f, 1.5f), V(0.8f, hubY + 1f, 0.8f), Quaternion.Euler(0f, 0f, -15f), dark);
        legs.Box(V(5.2f, hubY * 0.5f, 1.5f), V(0.8f, hubY + 1f, 0.8f), Quaternion.Euler(0f, 0f, 15f), dark);
        legs.CylinderZ(V(0f, hubY, 0f), 1.2f, 4f, dark, 12);
        GameObject root = Place(legs, "FerrisWheel", position);

        GameObject wheel = new GameObject("Wheel");
        wheel.transform.SetParent(root.transform, false);
        wheel.transform.localPosition = V(0f, hubY, 0f);

        SceneryMesh rim = new SceneryMesh();
        int segments = 28;
        float segLen = 2f * Mathf.PI * radius / segments + 0.1f;
        for (int i = 0; i < segments; i++)
        {
            float a = (i + 0.5f) * 360f / segments;
            Quaternion q = Quaternion.Euler(0f, 0f, a);
            Vector3 p = q * V(radius, 0f, 0f);
            rim.Box(p, V(0.4f, segLen, 0.4f), q, frame);
            rim.Box(q * V(radius + 0.35f, 0f, 0f), V(0.3f, 0.3f, 0.3f), q, i % 2 == 0 ? P(1f, 0.85f, 0.3f, 3f) : P(1f, 0.3f, 0.5f, 3f));
        }
        for (int i = 0; i < 12; i++)
        {
            Quaternion q = Quaternion.Euler(0f, 0f, i * 30f);
            rim.Box(q * V(radius * 0.5f, 0f, -0.6f), V(radius, 0.25f, 0.25f), q, frame);
            rim.Box(q * V(radius * 0.5f, 0f, 0.6f), V(radius, 0.25f, 0.25f), q, frame);
        }
        Place(rim, "Rim", Vector3.zero, 0f, wheel.transform);

        SceneryMesh.Paint[] cars = { P(0.9f, 0.15f, 0.2f), P(0.2f, 0.6f, 0.9f), P(1f, 0.75f, 0.1f), P(0.3f, 0.75f, 0.3f), P(0.6f, 0.2f, 0.75f) };
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            SceneryMesh car = new SceneryMesh();
            car.Box(V(0f, -0.6f, 0f), V(0.12f, 1.2f, 0.12f), dark);
            car.Box(V(0f, -1.9f, 0f), V(2.2f, 1.6f, 1.8f), cars[i % cars.Length]);
            car.Box(V(0f, -1.6f, 0f), V(2.24f, 0.6f, 1.6f), P(0.1f, 0.1f, 0.12f));
            car.Box(V(0f, -1.05f, 0f), V(2.4f, 0.15f, 2.0f), cars[i % cars.Length]);
            GameObject go = Place(car, "Gondola", V(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, -2f), 0f, wheel.transform);
            Motion(go, SceneryMotion.Kind.Upright);
        }

        SceneryMotion spin = Motion(wheel, SceneryMotion.Kind.Spin);
        spin.axis = Vector3.forward;
        spin.speed = 7f;
    }

    private void BigTop(Vector3 position)
    {
        SceneryMesh.Paint red = P(0.8f, 0.1f, 0.12f);
        SceneryMesh.Paint white = P(0.92f, 0.9f, 0.85f);
        SceneryMesh m = new SceneryMesh();
        for (int i = 0; i < 4; i++) m.Cylinder(V(0f, 1f + i * 2f, 0f), 12f, 2f, i % 2 == 0 ? red : white, 28);
        float[] radii = { 12.6f, 10.5f, 8.2f, 5.8f, 3.4f, 1.4f };
        for (int i = 0; i < radii.Length; i++)
            m.Cylinder(V(0f, 8.4f + i * 1.1f, 0f), radii[i], 1.1f, i % 2 == 0 ? red : white, 28);
        m.Cylinder(V(0f, 16.5f, 0f), 0.15f, 3f, P(0.6f, 0.6f, 0.6f), 6);
        m.Box(V(0.8f, 17.6f, 0f), V(1.6f, 0.9f, 0.05f), P(0.3f, 0.8f, 0.3f));
        m.Box(V(0f, 2.5f, -11.9f), V(4f, 5f, 0.3f), P(0.05f, 0.03f, 0.05f));             // entrance
        m.Box(V(0f, 5.4f, -12.1f), V(5f, 0.4f, 0.3f), P(1f, 0.85f, 0.3f, 2f));
        Place(m, "BigTop", position);
    }

    private void BumperCar(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint body = P(0.1f, 0.4f, 0.9f);
        SceneryMesh.Paint rubber = P(0.05f, 0.05f, 0.05f);
        SceneryMesh.Paint seat = P(0.8f, 0.1f, 0.15f);
        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.3f, 0f), V(2.6f, 0.35f, 1.8f), rubber);
        m.Cylinder(V(1.3f, 0.3f, 0f), 0.9f, 0.35f, rubber, 14);
        m.Cylinder(V(-1.3f, 0.3f, 0f), 0.9f, 0.35f, rubber, 14);
        m.Box(V(0f, 0.65f, 0f), V(2.4f, 0.5f, 1.6f), body);
        m.Cylinder(V(1.2f, 0.65f, 0f), 0.8f, 0.5f, body, 14);
        m.Box(V(-0.6f, 1.2f, 0f), V(0.6f, 0.8f, 1.2f), seat);
        m.Box(V(0.5f, 1.05f, 0f), V(0.1f, 0.5f, 0.1f), rubber);
        m.CylinderX(V(0.55f, 1.3f, 0f), 0.25f, 0.06f, rubber, 10);
        m.Cylinder(V(-1.2f, 1.9f, 0f), 0.05f, 2.2f, P(0.7f, 0.7f, 0.72f), 6);
        m.Ball(V(-1.2f, 3.05f, 0f), Vector3.one * 0.25f, P(1f, 0.95f, 0.4f, 4f));
        Place(m, "BumperCar", position, 15f, parent);
    }

    private void PrizeBooth(Transform parent, Vector3 position)
    {
        SceneryMesh.Paint red = P(0.8f, 0.1f, 0.12f);
        SceneryMesh.Paint white = P(0.95f, 0.95f, 0.95f);
        SceneryMesh.Paint yellow = P(1f, 0.8f, 0.2f);
        SceneryMesh m = new SceneryMesh();
        m.Box(V(0f, 0.55f, 0f), V(3.6f, 1.1f, 1.4f), red);
        m.Box(V(0f, 1.15f, 0f), V(3.7f, 0.1f, 1.5f), yellow);
        m.Box(V(0f, 1.9f, 0.8f), V(3.6f, 2.8f, 0.2f), yellow);
        m.Box(V(-1.75f, 1.9f, 0f), V(0.12f, 2.8f, 0.12f), white);
        m.Box(V(1.75f, 1.9f, 0f), V(0.12f, 2.8f, 0.12f), white);
        for (int i = 0; i < 7; i++)
            m.Box(V(-1.6f + i * 0.53f, 3.35f, -0.1f), V(0.53f, 0.1f, 2.0f), Quaternion.Euler(-12f, 0f, 0f), i % 2 == 0 ? red : white);
        Color[] toys = { new Color(0.6f, 0.4f, 0.25f), new Color(0.95f, 0.5f, 0.7f), new Color(0.3f, 0.7f, 0.9f), new Color(0.3f, 0.75f, 0.3f) };
        for (int i = 0; i < toys.Length; i++)
        {
            SceneryMesh.Paint t = P(toys[i].r, toys[i].g, toys[i].b);
            float x = -1.2f + i * 0.8f;
            m.Ball(V(x, 1.5f, 0.2f), V(0.55f, 0.6f, 0.5f), t);
            m.Ball(V(x, 1.95f, 0.2f), V(0.42f, 0.42f, 0.42f), t);
        }
        float px = 0.17f;
        float w = SceneryMesh.LettersWidth("HA HA", px);
        m.Letters("HA HA", V(-w * 0.5f, 2.4f, 0.66f), px, 0.06f, P(0.2f, 0.9f, 0.3f, 2f));
        Place(m, "PrizeBooth", position, 0f, parent);
    }
}
