using UnityEngine;
using System.Collections.Generic;

// A floating platform, like the ones on Smash's Battlefield: fighters jump up
// through it from below, land on it from above, and hold Down on it to drop
// through. Each fighter decides every physics step whether the platform is
// solid for it (see Character.UpdateFloatingPlatforms), so it works before the
// fighter touches it instead of after a bump.
//
// Needs the tag "Platform" and the layer "OneWayPlatform" (the prefab has both).
[RequireComponent(typeof(Collider))]
public class OneWayPlatform : MonoBehaviour
{
    public static readonly List<OneWayPlatform> All = new List<OneWayPlatform>();

    public Collider PlatformCollider { get; private set; }

    // World height of the platform's top surface.
    public float Top => PlatformCollider != null ? PlatformCollider.bounds.max.y : transform.position.y;

    void Awake()
    {
        PlatformCollider = GetComponent<Collider>();
    }

    void OnEnable()
    {
        if (PlatformCollider == null) PlatformCollider = GetComponent<Collider>();
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
    }
}
