using UnityEngine;

// Moves, spins, shrinks or fades one effect piece, then removes it.
public class FxPiece : MonoBehaviour
{
    public Vector3 velocity;
    public float gravity;
    public float life = 0.4f;
    public Vector3 spin;
    public bool fade;
    public float startSize = -1f;
    public float endSize = -1f;
    public Color baseColor = Color.white;

    private float age;
    private Vector3 initialScale;
    private Renderer pieceRenderer;

    void Start()
    {
        initialScale = transform.localScale;
        pieceRenderer = GetComponent<Renderer>();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        float t = Mathf.Clamp01(age / Mathf.Max(0.01f, life));

        velocity += Vector3.down * gravity * dt;
        transform.position += velocity * dt;
        if (spin != Vector3.zero) transform.Rotate(spin * dt, Space.Self);

        if (startSize >= 0f && endSize >= 0f)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(startSize, endSize, t);
        }
        else
        {
            transform.localScale = initialScale * (1f - t * t);
        }

        if (fade && pieceRenderer != null && pieceRenderer.material != null)
        {
            Color c = baseColor;
            c.a = baseColor.a * (1f - t);
            pieceRenderer.material.color = c;
        }

        if (t >= 1f) Destroy(gameObject);
    }
}
