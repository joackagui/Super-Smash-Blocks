using System.Collections.Generic;
using UnityEngine;

// Puts LEGO studs on top of a platform, like a LEGO plate: studs on a fixed grid
// (Pitch apart, the same on every platform) as many as fit each way, with real
// LEGO proportions (stud 4.8 mm wide and 1.7 mm tall for every 8 mm between studs).
// The studs are only a picture (no collider) and use the platform's own material,
// so they take the stage colour too. Built when the game starts.
public class LegoStuds : MonoBehaviour
{
    // Space between studs, the same on every platform: 6 studs across the main
    // stage's 5-unit depth, so a minifigure stands about 2 studs wide.
    public const float Pitch = 5f / 6f;

    [Tooltip("Stud diameter compared to the space between studs (LEGO: 4.8 / 8 = 0.6).")]
    [SerializeField] private float diameterRatio = 0.6f;
    [Tooltip("Stud height compared to the space between studs (LEGO: 1.7 / 8 = 0.2125).")]
    [SerializeField] private float heightRatio = 0.2125f;
    [Tooltip("Sides of each stud's round shape. More looks smoother.")]
    [SerializeField] private int segments = 20;

    private Renderer platformRenderer;
    private MeshRenderer studRenderer;
    private GameObject studObject;
    private Mesh studMesh;

    private void Start()
    {
        Build();
    }

    private void OnDestroy()
    {
        if (studMesh != null) Destroy(studMesh);
    }

    // Keeps the studs the same material as the platform (the stage colour is set on
    // the platform's own material when the fight starts).
    private void LateUpdate()
    {
        if (studRenderer == null || platformRenderer == null) return;
        Material m = platformRenderer.sharedMaterial;
        if (m != null && studRenderer.sharedMaterial != m) studRenderer.sharedMaterial = m;
    }

    public void Build()
    {
        if (studObject != null) Destroy(studObject);
        // A mesh made in code isn't freed with its object: free the old one.
        if (studMesh != null) Destroy(studMesh);

        platformRenderer = GetComponent<Renderer>();
        Collider c = GetComponent<Collider>();
        Bounds b;
        if (c != null) b = c.bounds;
        else if (platformRenderer != null) b = platformRenderer.bounds;
        else return;

        // The long side is the length, the short side the width.
        bool lengthAlongX = b.size.x >= b.size.z;
        float length = lengthAlongX ? b.size.x : b.size.z;
        float width = lengthAlongX ? b.size.z : b.size.x;
        float pitch = Pitch;
        int across = Mathf.Max(1, Mathf.FloorToInt(width / pitch + 0.001f));
        int along = Mathf.Max(1, Mathf.FloorToInt(length / pitch + 0.001f));

        Mesh mesh = BuildStudGrid(along, across, pitch, diameterRatio, heightRatio, segments, lengthAlongX);
        studMesh = mesh;

        studObject = new GameObject("Studs");
        studObject.layer = 0;
        studObject.transform.SetParent(transform, false);
        studObject.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
        studObject.transform.rotation = Quaternion.identity;
        Vector3 s = transform.lossyScale;
        studObject.transform.localScale = new Vector3(
            Mathf.Abs(s.x) > 0.0001f ? 1f / s.x : 1f,
            Mathf.Abs(s.y) > 0.0001f ? 1f / s.y : 1f,
            Mathf.Abs(s.z) > 0.0001f ? 1f / s.z : 1f);

        studObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        studRenderer = studObject.AddComponent<MeshRenderer>();
        if (platformRenderer != null)
        {
            studRenderer.sharedMaterial = platformRenderer.sharedMaterial;
            studRenderer.shadowCastingMode = platformRenderer.shadowCastingMode;
            studRenderer.receiveShadows = platformRenderer.receiveShadows;
        }
    }

    // A grid of studs centred on (0, 0, 0), standing on y = 0, in world-sized units.
    // "along" studs on the long side and "across" on the short side, "pitch" apart.
    public static Mesh BuildStudGrid(int along, int across, float pitch, float diameterRatio, float heightRatio, int segments, bool lengthAlongX)
    {
        segments = Mathf.Clamp(segments, 6, 48);
        float radius = pitch * diameterRatio * 0.5f;
        float height = pitch * heightRatio;

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> tris = new List<int>();

        for (int i = 0; i < along; i++)
        {
            for (int j = 0; j < across; j++)
            {
                float a = (i - (along - 1) * 0.5f) * pitch;
                float c = (j - (across - 1) * 0.5f) * pitch;
                Vector3 center = lengthAlongX ? new Vector3(a, 0f, c) : new Vector3(c, 0f, a);
                AddStud(center, radius, height, segments, verts, normals, tris);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "LegoStuds";
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddStud(Vector3 center, float radius, float height, int segments, List<Vector3> verts, List<Vector3> normals, List<int> tris)
    {
        // Side: a ring at the bottom and one at the top, normals pointing out.
        int sideStart = verts.Count;
        for (int k = 0; k <= segments; k++)
        {
            float ang = k * Mathf.PI * 2f / segments;
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            verts.Add(center + dir * radius);
            normals.Add(dir);
            verts.Add(center + dir * radius + Vector3.up * height);
            normals.Add(dir);
        }
        for (int k = 0; k < segments; k++)
        {
            int b0 = sideStart + k * 2;
            int t0 = b0 + 1;
            int b1 = b0 + 2;
            int t1 = b0 + 3;
            tris.Add(b0); tris.Add(t0); tris.Add(t1);
            tris.Add(b0); tris.Add(t1); tris.Add(b1);
        }

        // Flat top.
        int capCenter = verts.Count;
        verts.Add(center + Vector3.up * height);
        normals.Add(Vector3.up);
        for (int k = 0; k <= segments; k++)
        {
            float ang = k * Mathf.PI * 2f / segments;
            verts.Add(center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radius + Vector3.up * height);
            normals.Add(Vector3.up);
        }
        for (int k = 0; k < segments; k++)
        {
            tris.Add(capCenter);
            tris.Add(capCenter + 2 + k);
            tris.Add(capCenter + 1 + k);
        }
    }
}
