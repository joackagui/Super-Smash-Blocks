using UnityEngine;

// Poses for grabbing, being held and throwing. The fighters have no grab or throw clips,
// so the animator holds the Idle pose (no attack swing, no hitboxes) and these lines turn
// the body and arms on top of it after the animator has run: arms reach out to grab and
// hold, a headbutt for the pummel, a giant swing by the feet for the back throw, a lift for the up throw and
// a slam for the down throw. The held fighter stands upright on the ground and struggles
// with its arms, faster when its player mashes.
public partial class Character
{
    private enum GrabPose { None, Reach, Hold, Pummel, ThrowForward, ThrowBack, ThrowUp, ThrowDown, Held }

    [Header("Grab poses")]
    [Tooltip("How far the arms reach forward while holding someone (degrees from hanging down).")]
    [SerializeField] private float grabHoldArmAngle = 75f;
    [Tooltip("How far a held fighter's arms flail (degrees).")]
    [SerializeField] private float heldStruggleAngle = 14f;

    private GrabPose grabPose = GrabPose.None;
    private float grabPoseStart = -1f;
    private float grabPoseLength = 0f;
    private float grabPoseRelease = 0.65f;
    private float heldMashUntil = -1f;

    private GrabPoseDriver grabPoseDriver;
    private bool grabBonesSearched = false;
    private Transform poseBody, poseLeftShoulder, poseRightShoulder, poseRig;
    private Vector3 rigBaseLocalPos;
    private Quaternion rigBaseLocalRot;
    private bool swingApplied;

    private struct PosedBone
    {
        public Quaternion baseLocal;
        public Quaternion writtenLocal;
        public bool written;
    }
    private PosedBone bodyPosed, leftPosed, rightPosed;

    private void SetGrabPose(GrabPose pose, float length, float releaseAt = -1f)
    {
        if (pose == GrabPose.None)
        {
            ClearGrabPose();
            return;
        }
        if (grabPoseDriver == null)
        {
            grabPoseDriver = GetComponent<GrabPoseDriver>();
            if (grabPoseDriver == null) grabPoseDriver = gameObject.AddComponent<GrabPoseDriver>();
            grabPoseDriver.owner = this;
        }
        grabPose = pose;
        grabPoseStart = Time.time;
        grabPoseLength = Mathf.Max(0.01f, length);
        // For throws: the share of the pose before the opponent is let go.
        grabPoseRelease = releaseAt > 0f ? Mathf.Clamp(releaseAt / grabPoseLength, 0.2f, 0.9f) : 0.65f;
    }

    private void ClearGrabPose()
    {
        if (grabPose == GrabPose.None) return;
        grabPose = GrabPose.None;
        RestoreBone(poseBody, ref bodyPosed);
        RestoreBone(poseLeftShoulder, ref leftPosed);
        RestoreBone(poseRightShoulder, ref rightPosed);
        RestoreSwing();
    }

    // The held fighter's player mashing makes it struggle harder for a moment.
    private void OnHeldMash()
    {
        heldMashUntil = Time.time + 0.18f;
    }

    private float GrabPoseProgress => Mathf.Clamp01((Time.time - grabPoseStart) / grabPoseLength);

    // Called by GrabPoseDriver.LateUpdate, after the animator has posed the bones this frame.
    public void ApplyGrabPose()
    {
        if (grabPose == GrabPose.None || isDead) return;
        if (!FindPoseBones()) return;

        // A pummel lasts a moment, then the grabber goes back to holding.
        if (grabPose == GrabPose.Pummel && Time.time - grabPoseStart >= grabPoseLength)
        {
            grabPose = GrabPose.Hold;
            grabPoseStart = Time.time;
        }

        EvaluateGrabPose(out float spin, out float lean, out float leftArm, out float rightArm, out float twist);

        Vector3 forward = new Vector3(FacingDirection, 0f, 0f);
        Vector3 up = Vector3.up;
        Vector3 leanAxis = Vector3.Cross(up, forward);   // turns the top of the body toward the front
        Vector3 armAxis = Vector3.Cross(forward, up);    // swings a hanging arm forward and up

        Quaternion bodyTurn = Quaternion.AngleAxis(spin + twist, up) * Quaternion.AngleAxis(lean, leanAxis);
        BeginBone(poseBody, ref bodyPosed);
        if (poseBody != null) poseBody.rotation = bodyTurn * poseBody.rotation;
        EndBone(poseBody, ref bodyPosed);

        Vector3 turnedArmAxis = bodyTurn * armAxis;
        BeginBone(poseLeftShoulder, ref leftPosed);
        if (poseLeftShoulder != null) poseLeftShoulder.rotation = Quaternion.AngleAxis(leftArm, turnedArmAxis) * poseLeftShoulder.rotation;
        EndBone(poseLeftShoulder, ref leftPosed);

        BeginBone(poseRightShoulder, ref rightPosed);
        if (poseRightShoulder != null) poseRightShoulder.rotation = Quaternion.AngleAxis(rightArm, turnedArmAxis) * poseRightShoulder.rotation;
        EndBone(poseRightShoulder, ref rightPosed);

        if (grabPose == GrabPose.Held && grabbedBy != null && grabbedBy.grabPose == GrabPose.ThrowBack) ApplyGiantSwing(grabbedBy);
        else RestoreSwing();
    }

    // spin: turn around the up axis; lean: forward (+) or back (-); arms: degrees from
    // hanging down toward the front; twist: a small extra turn.
    private void EvaluateGrabPose(out float spin, out float lean, out float leftArm, out float rightArm, out float twist)
    {
        spin = 0f; twist = 0f;
        float t = GrabPoseProgress;
        float hold = grabHoldArmAngle;
        float arms;

        switch (grabPose)
        {
            case GrabPose.Reach:
            {
                // Arms shoot out by the first active frame, stay out, then come back in.
                float frame = (Time.time - grabPoseStart) * 60f;
                float startup = Mathf.Max(1f, grabFrames.y);
                float activeEnd = Mathf.Max(startup + 1f, grabFrames.z + 1f);
                float total = Mathf.Max(activeEnd + 1f, grabFrames.x);
                if (frame < startup) arms = Mathf.Lerp(0f, 88f, EaseOut(frame / startup));
                else if (frame < activeEnd) arms = 88f;
                else arms = Mathf.Lerp(88f, 0f, (frame - activeEnd) / (total - activeEnd));
                lean = arms / 88f * 12f;
                leftArm = rightArm = arms;
                return;
            }

            case GrabPose.Hold:
                arms = hold + Mathf.Sin(Time.time * 3f) * 3f;
                lean = 6f;
                leftArm = rightArm = arms;
                return;

            case GrabPose.Pummel:
            {
                // A quick headbutt.
                float k = Mathf.Sin(t * Mathf.PI);
                lean = 6f + 20f * k;
                arms = hold - 12f * k;
                leftArm = rightArm = arms;
                return;
            }

            case GrabPose.ThrowForward:
            {
                float r = ThrowReleaseShare();
                if (t < r)
                {
                    // Wind up: lift the opponent and lean back.
                    float k = EaseOut(t / r);
                    arms = Mathf.Lerp(hold, 125f, k);
                    lean = Mathf.Lerp(6f, -10f, k);
                    twist = -18f * k * FacingDirection;
                }
                else
                {
                    // Heave forward, then settle.
                    float k = (t - r) / (1f - r);
                    float heave = Mathf.Sin(Mathf.Min(1f, k * 2f) * Mathf.PI * 0.5f);
                    arms = Mathf.Lerp(125f, 55f, heave) * (1f - Mathf.Max(0f, k - 0.5f) * 2f);
                    lean = Mathf.Lerp(-10f, 22f, heave) * (1f - Mathf.Max(0f, k - 0.5f) * 2f);
                    twist = Mathf.Lerp(-18f, 10f, heave) * FacingDirection * (1f - k);
                }
                leftArm = rightArm = arms;
                return;
            }

            case GrabPose.ThrowBack:
            {
                // Giant swing: holding the opponent by the feet, spin faster and faster with
                // it flying round at arm's length, and let go behind (the fighter turns to
                // face the throw when it lets go).
                float r = ThrowReleaseShare();
                if (t < r)
                {
                    float k = EaseInOut(t / r);
                    spin = BackThrowSpin(t / r);
                    arms = Mathf.Lerp(hold, 90f, k);
                    lean = Mathf.Lerp(6f, -12f, k); // leaning back against the pull
                }
                else
                {
                    float k = (t - r) / (1f - r);
                    arms = Mathf.Lerp(90f, 0f, k);
                    lean = Mathf.Lerp(-8f, 0f, k);
                }
                leftArm = rightArm = arms;
                return;
            }

            case GrabPose.ThrowUp:
            {
                float r = ThrowReleaseShare();
                if (t < r)
                {
                    float k = EaseInOut(t / r);
                    arms = Mathf.Lerp(hold, 175f, k);
                    lean = Mathf.Lerp(6f, -12f, k);
                }
                else
                {
                    float k = (t - r) / (1f - r);
                    arms = Mathf.Lerp(175f, 0f, EaseInOut(k));
                    lean = Mathf.Lerp(-12f, 0f, k);
                }
                leftArm = rightArm = arms;
                return;
            }

            case GrabPose.ThrowDown:
            {
                // Lift, then slam the opponent onto the floor.
                float r = ThrowReleaseShare();
                float lift = r * 0.45f;
                if (t < lift)
                {
                    float k = EaseOut(t / lift);
                    arms = Mathf.Lerp(hold, 120f, k);
                    lean = Mathf.Lerp(6f, -6f, k);
                }
                else if (t < r)
                {
                    float k = EaseIn((t - lift) / (r - lift));
                    arms = Mathf.Lerp(120f, 25f, k);
                    lean = Mathf.Lerp(-6f, 32f, k);
                }
                else
                {
                    float k = (t - r) / (1f - r);
                    arms = Mathf.Lerp(25f, 0f, k);
                    lean = Mathf.Lerp(32f, 0f, EaseInOut(k));
                }
                leftArm = rightArm = arms;
                return;
            }

            case GrabPose.Held:
            {
                // Standing upright and struggling with the arms only (no lean or twist, so
                // the body and head stay put); mashing makes it wilder.
                bool mashing = Time.time < heldMashUntil;
                float amount = heldStruggleAngle * (mashing ? 1.8f : 1f);
                float wave = Mathf.Sin(Time.time * (mashing ? 22f : 9f));
                leftArm = 40f + amount * wave;
                rightArm = 40f - amount * wave;
                lean = 0f;
                return;
            }
        }

        lean = 0f; leftArm = rightArm = 0f;
    }

    // Where the held fighter is placed during a throw, relative to the grabber's usual
    // holding spot: x along the grabber's facing, y up. Used by UpdateGrabbedPhysics.
    private Vector2 GetThrowHoldOffset(float holdDistance)
    {
        float t = GrabPoseProgress;
        float r = ThrowReleaseShare();
        float height = GetBodyHeight();

        switch (grabPose)
        {
            case GrabPose.ThrowBack:
            {
                // The body stays put; only its model swings round (ApplyGiantSwing).
                return Vector2.zero;
            }
            case GrabPose.ThrowUp:
            {
                float k = EaseInOut(Mathf.Clamp01(t / r));
                return new Vector2(-holdDistance * 0.7f * k, height * 0.85f * k);
            }
            case GrabPose.ThrowForward:
            {
                float k = EaseOut(Mathf.Clamp01(t / r));
                return new Vector2(-holdDistance * 0.15f * k, height * 0.25f * k);
            }
            case GrabPose.ThrowDown:
            {
                float lift = r * 0.45f;
                if (t < lift) return new Vector2(0f, height * 0.3f * EaseOut(t / lift));
                float k = EaseIn(Mathf.Clamp01((t - lift) / (r - lift)));
                return new Vector2(holdDistance * 0.1f * k, Mathf.Lerp(height * 0.3f, -height * 0.05f, k));
            }
        }
        return Vector2.zero;
    }

    // How far the back throw has turned the grabber (degrees round the vertical) at
    // share k of the swing: it speeds up and lets go after 2.5 turns, facing backward.
    private float BackThrowSpin(float k) => 900f * EaseIn(k) * FacingDirection;

    // The held fighter during a back throw: lifted by the feet into the grabber's hands,
    // then flying round lying flat (head out, face up), like Mario swinging Bowser.
    // Only the model (Rig) moves; the fighter's body stays where the grab holds it.
    private void ApplyGiantSwing(Character g)
    {
        if (poseRig == null || bodyCollider == null) return;
        float r = g.ThrowReleaseShare();
        float k = Mathf.Clamp01(g.GrabPoseProgress / r);
        if (k >= 1f) { RestoreSwing(); return; }
        float lift = EaseOut(k / 0.2f);

        Vector3 forward = new Vector3(g.FacingDirection, 0f, 0f);
        Vector3 dir = Quaternion.AngleAxis(g.BackThrowSpin(k), Vector3.up) * forward;
        Vector3 grabber = g.rb != null ? g.rb.position : g.transform.position;
        float height = g.GetBodyHeight();
        Vector3 hands = grabber + Vector3.up * (height * 0.5f) + dir * (height * 0.3f);
        Vector3 outward = (dir + Vector3.down * 0.15f).normalized; // a little below level

        Vector3 feet = new Vector3(transform.position.x, bodyCollider.bounds.min.y, transform.position.z);
        Quaternion turn = Quaternion.LookRotation(Vector3.up, outward)
            * Quaternion.Inverse(Quaternion.LookRotation(transform.forward, Vector3.up));
        turn = Quaternion.Slerp(Quaternion.identity, turn, lift);
        Vector3 pivot = Vector3.Lerp(feet, hands, lift);

        Transform parent = poseRig.parent;
        Vector3 basePos = parent.TransformPoint(rigBaseLocalPos);
        poseRig.position = pivot + turn * (basePos - feet);
        poseRig.rotation = turn * (parent.rotation * rigBaseLocalRot);
        swingApplied = true;
    }

    private void RestoreSwing()
    {
        if (!swingApplied || poseRig == null) return;
        poseRig.localPosition = rigBaseLocalPos;
        poseRig.localRotation = rigBaseLocalRot;
        swingApplied = false;
    }

    // Share of the throw pose that comes before the opponent is let go.
    private float ThrowReleaseShare() => grabPoseRelease;

    private static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }
    private static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x; }
    private static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    // ---- Bones ----

    private bool FindPoseBones()
    {
        if (!grabBonesSearched)
        {
            grabBonesSearched = true;
            Transform rig = FindChildDeep(transform, "Rig");
            if (rig != null && rig != transform)
            {
                poseRig = rig;
                rigBaseLocalPos = rig.localPosition;
                rigBaseLocalRot = rig.localRotation;
            }
            poseBody = FindChildDeep(rig != null ? rig : transform, "Body");
            if (poseBody != null)
            {
                poseLeftShoulder = FindChildDeep(poseBody, "LeftShoulder");
                poseRightShoulder = FindChildDeep(poseBody, "RightShoulder");
            }
        }
        return poseBody != null;
    }

    private static Transform FindChildDeep(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
        }
        foreach (Transform child in parent)
        {
            Transform found = FindChildDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    // If the animator didn't write this bone since last frame (no curve for it in the
    // current clip), start from the pose it had before our turn, so turns never add up.
    private static void BeginBone(Transform bone, ref PosedBone state)
    {
        if (bone == null) return;
        if (state.written && Quaternion.Angle(bone.localRotation, state.writtenLocal) < 0.01f)
        {
            bone.localRotation = state.baseLocal;
        }
        state.baseLocal = bone.localRotation;
    }

    private static void EndBone(Transform bone, ref PosedBone state)
    {
        if (bone == null) return;
        state.writtenLocal = bone.localRotation;
        state.written = true;
    }

    private static void RestoreBone(Transform bone, ref PosedBone state)
    {
        if (bone != null && state.written && Quaternion.Angle(bone.localRotation, state.writtenLocal) < 0.01f)
        {
            bone.localRotation = state.baseLocal;
        }
        state.written = false;
    }
}
