using System.Collections.Generic;
using UnityEngine;

// Builds one stage prop (a cop car, a vat, a carousel...) out of LEGO-like
// pieces: boxes, round pieces, balls and studs. Every colour becomes one part
// of the same mesh, so a whole prop draws as a single object.
// Props are scenery only: no colliders, so fighters pass right through them.
public class SceneryMesh
{
    // One colour of a prop. glow > 0 makes it light up (lamps, chemicals, windows).
    // Two paints with the same colour and glow are the same paint, so each colour
    // becomes one material and one part of the mesh (every P(...) call used to
    // make its own, so a Ferris wheel's 28 lights were 28 materials).
    public class Paint : System.IEquatable<Paint>
    {
        public readonly Color color;
        public readonly float glow;

        public Paint(Color color, float glow = 0f)
        {
            this.color = color;
            this.glow = glow;
        }

        public bool Equals(Paint other)
        {
            return other != null && color == other.color && Mathf.Approximately(glow, other.glow);
        }

        public override bool Equals(object obj) => Equals(obj as Paint);

        public override int GetHashCode()
        {
            Color32 c = color;
            return (c.r << 24) ^ (c.g << 16) ^ (c.b << 8) ^ c.a ^ Mathf.RoundToInt(glow * 1000f).GetHashCode();
        }
    }

    private readonly List<Vector3> verts = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Paint> paints = new List<Paint>();
    private readonly List<List<int>> tris = new List<List<int>>();

    public bool IsEmpty => verts.Count == 0;

    private List<int> TrisFor(Paint paint)
    {
        int i = paints.IndexOf(paint);
        if (i < 0)
        {
            paints.Add(paint);
            tris.Add(new List<int>());
            i = paints.Count - 1;
        }
        return tris[i];
    }

    // ---- Boxes ----

    public void Box(Vector3 center, Vector3 size, Paint paint)
    {
        Box(center, size, Quaternion.identity, paint);
    }

    public void Box(Vector3 center, Vector3 size, Quaternion rotation, Paint paint)
    {
        List<int> t = TrisFor(paint);
        Vector3 h = size * 0.5f;
        Vector3 x = new Vector3(h.x, 0f, 0f);
        Vector3 y = new Vector3(0f, h.y, 0f);
        Vector3 z = new Vector3(0f, 0f, h.z);
        // Each face: normal, then u and v picked so the face looks outward.
        Face(center, rotation, x, z, y, t);
        Face(center, rotation, -x, y, z, t);
        Face(center, rotation, y, x, z, t);
        Face(center, rotation, -y, z, x, t);
        Face(center, rotation, z, y, x, t);
        Face(center, rotation, -z, x, y, t);
    }

    // A box with LEGO studs on top.
    public void Brick(Vector3 center, Vector3 size, Paint paint)
    {
        Box(center, size, paint);
        Studs(center + Vector3.up * size.y * 0.5f, size.x, size.z, paint);
    }

    private void Face(Vector3 c, Quaternion r, Vector3 n, Vector3 u, Vector3 v, List<int> t)
    {
        int b = verts.Count;
        Vector3 nn = (r * n).normalized;
        verts.Add(c + r * (n - u - v));
        verts.Add(c + r * (n - u + v));
        verts.Add(c + r * (n + u + v));
        verts.Add(c + r * (n + u - v));
        for (int i = 0; i < 4; i++) normals.Add(nn);
        t.Add(b); t.Add(b + 1); t.Add(b + 2);
        t.Add(b); t.Add(b + 2); t.Add(b + 3);
    }

    // ---- Round pieces (along local Y before rotation) ----

    public void Cylinder(Vector3 center, float radius, float height, Paint paint, int segments = 14)
    {
        Cylinder(center, radius, height, Quaternion.identity, paint, segments, true);
    }

    public void Cylinder(Vector3 center, float radius, float height, Quaternion rotation, Paint paint,
                         int segments = 14, bool caps = true)
    {
        List<int> t = TrisFor(paint);
        segments = Mathf.Clamp(segments, 3, 48);
        float hh = height * 0.5f;

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments;
            float a1 = (i + 1) * Mathf.PI * 2f / segments;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

            // Side
            int b = verts.Count;
            verts.Add(center + rotation * (d0 * radius + Vector3.down * hh));
            verts.Add(center + rotation * (d0 * radius + Vector3.up * hh));
            verts.Add(center + rotation * (d1 * radius + Vector3.up * hh));
            verts.Add(center + rotation * (d1 * radius + Vector3.down * hh));
            normals.Add(rotation * d0); normals.Add(rotation * d0);
            normals.Add(rotation * d1); normals.Add(rotation * d1);
            t.Add(b); t.Add(b + 1); t.Add(b + 2);
            t.Add(b); t.Add(b + 2); t.Add(b + 3);

            if (!caps) continue;

            // Top
            b = verts.Count;
            Vector3 up = rotation * Vector3.up;
            verts.Add(center + rotation * (Vector3.up * hh));
            verts.Add(center + rotation * (d1 * radius + Vector3.up * hh));
            verts.Add(center + rotation * (d0 * radius + Vector3.up * hh));
            normals.Add(up); normals.Add(up); normals.Add(up);
            t.Add(b); t.Add(b + 1); t.Add(b + 2);

            // Bottom
            b = verts.Count;
            Vector3 down = -up;
            verts.Add(center + rotation * (Vector3.down * hh));
            verts.Add(center + rotation * (d0 * radius + Vector3.down * hh));
            verts.Add(center + rotation * (d1 * radius + Vector3.down * hh));
            normals.Add(down); normals.Add(down); normals.Add(down);
            t.Add(b); t.Add(b + 1); t.Add(b + 2);
        }
    }

    // A round piece lying on its side along X (pipes) or Z (wheels).
    public void CylinderX(Vector3 center, float radius, float length, Paint paint, int segments = 12)
    {
        Cylinder(center, radius, length, Quaternion.Euler(0f, 0f, 90f), paint, segments);
    }

    public void CylinderZ(Vector3 center, float radius, float length, Paint paint, int segments = 12)
    {
        Cylinder(center, radius, length, Quaternion.Euler(90f, 0f, 0f), paint, segments);
    }

    // A wheel with a grey hub, facing along Z.
    public void Wheel(Vector3 center, float radius, float width, Paint tyre, Paint hub)
    {
        CylinderZ(center, radius, width, tyre, 12);
        CylinderZ(center, radius * 0.5f, width + 0.04f, hub, 8);
    }

    // ---- Balls ----

    public void Ball(Vector3 center, Vector3 size, Paint paint, int rings = 6, int sides = 10)
    {
        List<int> t = TrisFor(paint);
        int b = verts.Count;
        for (int i = 0; i <= rings; i++)
        {
            float theta = i * Mathf.PI / rings;
            for (int j = 0; j <= sides; j++)
            {
                float phi = j * Mathf.PI * 2f / sides;
                Vector3 n = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                verts.Add(center + Vector3.Scale(n, size * 0.5f));
                normals.Add(n);
            }
        }
        int row = sides + 1;
        for (int i = 0; i < rings; i++)
        {
            for (int j = 0; j < sides; j++)
            {
                int a = b + i * row + j;
                int bb = a + 1;
                int c = a + row + 1;
                int d = a + row;
                t.Add(a); t.Add(bb); t.Add(d);
                t.Add(bb); t.Add(c); t.Add(d);
            }
        }
    }

    // ---- LEGO studs ----

    // Studs on a flat top (centered on topCenter), on the same grid as the stage.
    public void Studs(Vector3 topCenter, float sizeX, float sizeZ, Paint paint)
    {
        float pitch = LegoStuds.Pitch;
        int nx = Mathf.FloorToInt(sizeX / pitch + 0.001f);
        int nz = Mathf.FloorToInt(sizeZ / pitch + 0.001f);
        if (nx < 1 || nz < 1) return;
        nx = Mathf.Min(nx, 24);
        nz = Mathf.Min(nz, 8);
        float radius = pitch * 0.3f;
        float height = pitch * 0.2125f;
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                Vector3 p = topCenter + new Vector3((i - (nx - 1) * 0.5f) * pitch, height * 0.5f, (j - (nz - 1) * 0.5f) * pitch);
                Cylinder(p, radius, height, Quaternion.identity, paint, 10, true);
            }
        }
    }

    // ---- Blocky letters (5 rows of 3) for signs ----

    private static readonly Dictionary<char, string[]> Font = new Dictionary<char, string[]>
    {
        { 'A', new[] { ".#.", "#.#", "###", "#.#", "#.#" } },
        { 'C', new[] { "###", "#..", "#..", "#..", "###" } },
        { 'E', new[] { "###", "#..", "##.", "#..", "###" } },
        { 'H', new[] { "#.#", "#.#", "###", "#.#", "#.#" } },
        { '!', new[] { ".#.", ".#.", ".#.", "...", ".#." } },
    };

    // Text facing -Z (toward the camera), its bottom-left corner at origin.
    public void Letters(string text, Vector3 origin, float pixel, float depth, Paint paint)
    {
        float x = 0f;
        foreach (char ch in text.ToUpperInvariant())
        {
            if (Font.TryGetValue(ch, out string[] rows))
            {
                for (int r = 0; r < rows.Length; r++)
                {
                    for (int c = 0; c < rows[r].Length; c++)
                    {
                        if (rows[r][c] != '#') continue;
                        Vector3 p = origin + new Vector3(x + (c + 0.5f) * pixel, (rows.Length - r - 0.5f) * pixel, 0f);
                        Box(p, new Vector3(pixel * 0.94f, pixel * 0.94f, depth), paint);
                    }
                }
            }
            x += pixel * 4f;
        }
    }

    public static float LettersWidth(string text, float pixel)
    {
        return text.Length > 0 ? text.Length * pixel * 4f - pixel : 0f;
    }

    // ---- Make the object ----

    public GameObject Build(string name, Transform parent, Vector3 localPosition, float yRotation,
                            System.Func<Paint, Material> materialFor, List<Mesh> meshOwner)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);
        if (IsEmpty) return go;

        Mesh mesh = new Mesh();
        mesh.name = name;
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        // White vertex colours: see-through (sprite) materials multiply by them.
        Color32[] white = new Color32[verts.Count];
        for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
        mesh.colors32 = white;
        mesh.subMeshCount = tris.Count;
        for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
        mesh.RecalculateBounds();
        if (meshOwner != null) meshOwner.Add(mesh);

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Material[] mats = new Material[paints.Count];
        for (int i = 0; i < paints.Count; i++) mats[i] = materialFor(paints[i]);
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
        return go;
    }
}
