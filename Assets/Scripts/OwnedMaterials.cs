using System.Collections.Generic;
using UnityEngine;

// Destroys materials made in code for one effect when the effect goes away.
// Unity never frees a material made with new Material() on its own, so every
// hit spark, smoke puff, sonic wave and charge ring used to leave one behind.
public class OwnedMaterials : MonoBehaviour
{
    private readonly List<Material> materials = new List<Material>();

    public static void Own(GameObject owner, Material material)
    {
        if (owner == null || material == null) return;
        OwnedMaterials owned = owner.GetComponent<OwnedMaterials>();
        if (owned == null) owned = owner.AddComponent<OwnedMaterials>();
        owned.materials.Add(material);
    }

    private void OnDestroy()
    {
        foreach (Material m in materials)
        {
            if (m != null) Destroy(m);
        }
        materials.Clear();
    }
}
