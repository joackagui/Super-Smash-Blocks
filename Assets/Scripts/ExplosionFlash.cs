using UnityEngine;

// A quick orange ball that grows and fades where dynamite goes off.
public class ExplosionFlash : MonoBehaviour
{
    private float startTime;
    private float duration = 0.3f;
    private float maxSize;
    private Renderer flashRenderer;
    private Color baseColor = new Color(1f, 0.55f, 0.1f, 1f);

    public static void Create(Vector3 position, float radius)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Explosion";
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
        go.transform.position = position;
        ExplosionFlash flash = go.AddComponent<ExplosionFlash>();
        flash.maxSize = Mathf.Max(0.5f, radius * 2f);
        flash.startTime = Time.time;
        flash.flashRenderer = go.GetComponent<Renderer>();
        if (flash.flashRenderer != null) flash.flashRenderer.material.color = flash.baseColor;
        go.transform.localScale = Vector3.one * flash.maxSize * 0.3f;
    }

    void Update()
    {
        float t = Mathf.Clamp01((Time.time - startTime) / duration);
        transform.localScale = Vector3.one * Mathf.Lerp(maxSize * 0.3f, maxSize, t);
        if (flashRenderer != null)
        {
            flashRenderer.material.color = Color.Lerp(baseColor, new Color(1f, 0.9f, 0.4f, 1f), t);
        }
        if (t >= 1f) Destroy(gameObject);
    }
}
