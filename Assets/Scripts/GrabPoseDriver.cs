using UnityEngine;

// Added to a fighter the first time it grabs or is grabbed. Its LateUpdate runs after the
// animator, so the grab and throw poses can be turned on top of the animated bones.
public class GrabPoseDriver : MonoBehaviour
{
    [HideInInspector] public Character owner;

    private void LateUpdate()
    {
        if (owner != null) owner.ApplyGrabPose();
    }
}
