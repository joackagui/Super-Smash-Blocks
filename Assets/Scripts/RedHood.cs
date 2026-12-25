using UnityEngine;

// Red Hood fights with Batman's Smash Attack moves (jab combo, tilts, smash
// attacks, dash attack, aerials) and Persona 5 Joker's four specials from Super
// Smash Bros. Ultimate, with Red Hood's own gear:
//   Neutral (Special): Joker's Gun, as Red Hood's old pistol combo. One press fires
//            three quick shots, right gun, left gun, right gun. Damage drops with
//            distance (4%, 2.5%, 1% a shot). In the air he shoots diagonally down.
//   Side:    Joker's Eiha. A gas grenade thrown in a low arc. Where it lands a green
//            cloud hangs and keeps hurting opponents inside it without making them
//            flinch (11% in all).
//   Up:      Joker's Grappling Hook. On the ground the grapnel catches an opponent
//            in front and above him and yanks them in (11%). In the air it reels him
//            to a stage edge in reach, or gives a small lift if there is none; he
//            falls helpless afterwards.
//   Down:    Joker's Rebel's Guard. Crossed gauntlets while Special is held: hits
//            do half damage and no launch, the attacker gets a small hit back,
//            shots are soaked up, and his rage fills faster.
// Lazarus rage (Joker's Arsène): damage he takes fills a gauge. When it is full he
// glows green for a while and every special gets stronger, like Joker's with
// Arsène: stronger shots that fly through fighters, a bigger and stronger cloud, an
// invincible leap instead of the grapnel, and a guard that counters hits (1.6x,
// at least 12%) and sends shots back.
public class RedHood : Character
{
    protected override bool UsesSmashMoveset => true;
    protected override bool UsesSmashSpecials => true;

    // Ring of the C-hand from the middle of the fist while hanging (see CharacterStage).
    protected override Vector2 LedgeHandRingOffset => new Vector2(0.065f, 0.245f);

    [Header("Neutral special: pistols (Persona 5 Joker's Gun)")]
    [Tooltip("Sound of each shot.")]
    [SerializeField] private AudioClip shotClip;
    [Tooltip("Optional bullet model. Empty = a small glowing slug.")]
    [SerializeField] private GameObject bulletPrefab;
    [Tooltip("Shots fired by one press, alternating right gun and left gun (his old pistol combo).")]
    [SerializeField] private int gunShotsPerPress = 3;
    [Tooltip("Seconds from the press to the first shot.")]
    [SerializeField] private float gunFirstShotDelay = 0.1f;
    [Tooltip("Seconds between shots of the combo (his old pistol combo: 0.1).")]
    [SerializeField] private float gunShotInterval = 0.1f;
    [Tooltip("Seconds after the last shot before he can act again.")]
    [SerializeField] private float gunEndLag = 0.3f;
    [Tooltip("Angle of shots fired in the air (negative = downward).")]
    [SerializeField] private float gunAirAngle = -35f;
    [SerializeField] private Projectile.Settings gunShot = new Projectile.Settings(
        damage: 4f, speed: 30f, launchAngle: 0f, gravity: 0f, spinSpeed: 0f,
        lifetime: 0.4f, hitRadius: 0.2f, explosionRadius: 0f, visualSize: 0.3f,
        knockback: new AttackKnockback(30f, 10f, 20f))
    {
        falloffDistance = new Vector2(3f, 7f),
        falloffDamage = new Vector2(2.5f, 1f)
    };

    [Header("Side special: gas grenade (Persona 5 Joker's Eiha)")]
    [Tooltip("Seconds from the press to the throw, and to the end of the move.")]
    [SerializeField] private Vector2 gasThrowTimes = new Vector2(0.27f, 0.85f);
    [Tooltip("Seconds before he can throw another gas grenade.")]
    [SerializeField] private float gasCooldown = 1.2f;
    [SerializeField] private Projectile.Settings gasGrenade = new Projectile.Settings(
        damage: 2f, speed: 9f, launchAngle: 20f, gravity: 20f, spinSpeed: 360f,
        lifetime: 1.2f, hitRadius: 0.35f, explosionRadius: 0.6f, visualSize: 0.65f,
        knockback: new AttackKnockback(75f, 20f, 30f))
    {
        fallbackColor = new Color(0.3f, 0.6f, 0.25f),
        explosionColor = new Color(0.35f, 1f, 0.3f, 0.7f)
    };
    [Tooltip("Cloud radius (m), seconds it lasts, seconds between hurts and damage (%) per hurt.")]
    [SerializeField] private Vector4 gasCloud = new Vector4(1.1f, 1.6f, 0.25f, 1.5f);
    [SerializeField] private Color gasColor = new Color(0.35f, 0.95f, 0.3f, 0.45f);

    [Header("Up special: grapnel (Persona 5 Joker's Grappling Hook)")]
    [Tooltip("Seconds from the press to the hook going out (ground and air).")]
    [SerializeField] private Vector2 grappleShootDelay = new Vector2(0.33f, 0.2f);
    [Tooltip("Reach (m) of the hook on the ground (forward and up).")]
    [SerializeField] private float grappleGroundReach = 3f;
    [Tooltip("Angle (degrees above horizontal) of the hook on the ground.")]
    [SerializeField] private float grappleGroundAngle = 55f;
    [Tooltip("Damage (%) of the ground grab and how it launches (up, toward Red Hood).")]
    [SerializeField] private float grappleGrabDamage = 11f;
    [SerializeField] private AttackKnockback grappleGrabKnockback = new AttackKnockback(75f, 55f, 40f);
    [Tooltip("Seconds the ground version lasts in all.")]
    [SerializeField] private float grappleGroundTime = 0.75f;
    [Tooltip("Reach (m) to a stage edge in the air.")]
    [SerializeField] private float grappleAirReach = 5.5f;
    [Tooltip("How fast (m/s) the grapnel reels him to the edge, and the longest it reels (s).")]
    [SerializeField] private Vector2 grappleReel = new Vector2(16f, 0.8f);
    [Tooltip("Lift (m/s) in the air when no edge is in reach, and damage (%) of the hook to an opponent above.")]
    [SerializeField] private Vector2 grappleAirLiftAndDamage = new Vector2(9f, 5f);
    [SerializeField] private AttackKnockback grappleAirKnockback = new AttackKnockback(70f, 25f, 30f);

    [Header("Down special: guard (Persona 5 Joker's Rebel's Guard)")]
    [Tooltip("Seconds: x = guard starts, y = shortest guard, z = longest guard (while Special is held).")]
    [SerializeField] private Vector3 guardTimes = new Vector3(0.05f, 0.3f, 1f);
    [Tooltip("Seconds after the guard before he can act again.")]
    [SerializeField] private float guardEndLag = 0.25f;
    [Tooltip("Part of a hit's damage he still takes while guarding.")]
    [SerializeField] private float guardDamageTaken = 0.5f;
    [Tooltip("Damage (%) of the small hit back on whoever hits the guard.")]
    [SerializeField] private float guardHitBack = 2.4f;
    [SerializeField] private AttackKnockback guardHitBackKnockback = new AttackKnockback(45f, 25f, 20f);
    [SerializeField] private Color guardColor = new Color(0.85f, 0.15f, 0.1f, 0.35f);

    [Header("Lazarus rage (Persona 5 Joker's Arsène)")]
    [SerializeField] private bool lazarusRage = true;
    [Tooltip("Gauge filled by each % of damage taken (full = 100). Hits on the guard fill it this much more again.")]
    [SerializeField] private Vector2 rageGaugePerDamage = new Vector2(1f, 1.5f);
    [Tooltip("Seconds the rage lasts, and seconds each % of damage taken during it takes off.")]
    [SerializeField] private Vector2 rageDuration = new Vector2(12f, 0.1f);
    [SerializeField] private Color rageColor = new Color(0.3f, 1f, 0.35f, 1f);
    [Tooltip("Rage gun: damage scale of each shot (the shots also fly through fighters).")]
    [SerializeField] private float rageGunDamage = 1.25f;
    [Tooltip("Rage gas: cloud radius (m), seconds it lasts, and damage scale (about 15% in all).")]
    [SerializeField] private Vector3 rageGas = new Vector3(1.6f, 1.4f, 1.55f);
    [Tooltip("Rage leap: rise speed (m/s), seconds, and seconds of invincibility.")]
    [SerializeField] private Vector3 rageLeap = new Vector3(12f, 0.75f, 0.6f);
    [Tooltip("Rage counter: seconds it catches hits (start, end), and how long the move lasts.")]
    [SerializeField] private Vector3 rageCounterTimes = new Vector3(0.07f, 0.55f, 0.85f);
    [Tooltip("Rage counter: damage scale and lowest damage (%).")]
    [SerializeField] private Vector2 rageCounterDamage = new Vector2(1.6f, 12f);
    [SerializeField] private AttackKnockback rageCounterKnockback = new AttackKnockback(40f, 60f, 90f);

    private enum HoodMove { None, Gun, Gas, GrappleGround, GrappleAir, Leap, Guard, Counter }

    private HoodMove move = HoodMove.None;
    private float moveStart;
    private bool actionDone;
    private float endTime = -1f;
    private float nextActionTime;
    private int shotsFired;
    private float nextGasTime;
    private GrappleLine grapple;
    private bool reeling;
    private Vector3 reelTarget;
    private float reelEnd;
    private bool guardActive;
    private GameObject guardShape;
    private float gauge;
    private bool raging;
    private float rageEnd;
    private float nextRageSpark;
    private Light rageLight;
    private bool wasDead;

    private Transform rightGun;
    private Transform leftGun;
    private Transform rightHand;
    private bool gunsFound;

    public float RageGauge => gauge;
    public bool IsRaging => raging;

    // Read by the CPU's AI.
    public bool CanThrowGas => Time.time >= nextGasTime;
    public bool IsGuarding => move == HoodMove.Guard || move == HoodMove.Counter;

    // Character has its own Start, so the guns are looked up on first use.
    private void FindGuns()
    {
        if (gunsFound) return;
        gunsFound = true;
        rightHand = FindDeepChild("RightHand");
        Transform leftHand = FindDeepChild("LeftHand");
        rightGun = rightHand != null ? FindDeepChild(rightHand, "Gun") : null;
        leftGun = leftHand != null ? FindDeepChild(leftHand, "Gun") : null;
        if (rightGun == null) rightGun = rightHand;
        if (leftGun == null) leftGun = leftHand != null ? leftHand : rightGun;
        if (rightHand == null) rightHand = transform;
    }

    private float Elapsed => Time.time - moveStart;

    // ---- Every frame: the rage ----

    protected override void UpdateOwnFighter()
    {
        // A KO empties the gauge and ends the rage, like Arsène leaving.
        if (IsDead)
        {
            if (!wasDead) { gauge = 0f; EndRage(); }
            wasDead = true;
            return;
        }
        wasDead = false;

        if (!raging) return;
        if (Time.time >= rageEnd) { EndRage(); return; }
        if (Time.time >= nextRageSpark)
        {
            nextRageSpark = Time.time + 0.3f;
            Bounds b = BodyBounds;
            Vector3 p = b.center + new Vector3(Random.Range(-b.extents.x, b.extents.x), Random.Range(-b.extents.y, b.extents.y), 0f);
            ExplosionFlash.Create(p, 0.12f, new Color(rageColor.r, rageColor.g, rageColor.b, 0.7f), 0.35f);
        }
    }

    protected override void OnDamageTaken(float damage)
    {
        if (!lazarusRage) return;
        if (raging)
        {
            rageEnd -= damage * rageDuration.y;
            return;
        }
        AddGauge(damage * rageGaugePerDamage.x);
    }

    private void AddGauge(float amount)
    {
        if (!lazarusRage || raging || IsDead) return;
        gauge = Mathf.Min(100f, gauge + amount);
        if (gauge >= 100f) StartRage();
    }

    private void StartRage()
    {
        raging = true;
        gauge = 0f;
        rageEnd = Time.time + rageDuration.x;
        Bounds b = BodyBounds;
        ExplosionFlash.Create(b.center, 1.4f, new Color(rageColor.r, rageColor.g, rageColor.b, 0.6f), 0.5f);
        if (rageLight == null)
        {
            GameObject go = new GameObject("Lazarus Glow");
            go.transform.SetParent(transform, false);
            go.transform.position = b.center;
            rageLight = go.AddComponent<Light>();
            rageLight.type = LightType.Point;
            rageLight.color = rageColor;
            rageLight.range = 3.5f;
            rageLight.intensity = 3f;
        }
        rageLight.enabled = true;
    }

    private void EndRage()
    {
        raging = false;
        if (rageLight != null) rageLight.enabled = false;
    }

    // ---- Starting and running a special ----

    protected override bool DoOwnSpecial(SpecialSlot slot)
    {
        FindGuns();
        switch (slot)
        {
            case SpecialSlot.Neutral: StartGun(); return true;
            case SpecialSlot.Side: StartGas(); return true;
            case SpecialSlot.Up: StartGrapple(); return true;
            case SpecialSlot.Down: StartGuard(); return true;
        }
        return false;
    }

    private void Begin(HoodMove m, SpecialPose pose, bool catchesLedge = false, bool sound = true)
    {
        move = m;
        moveStart = Time.time;
        actionDone = false;
        endTime = -1f;
        BeginOwnSpecial(pose, catchesLedge);
        if (sound) PlaySpecialSound();
    }

    protected override void UpdateOwnSpecial()
    {
        switch (move)
        {
            case HoodMove.Gun: UpdateGun(); break;
            case HoodMove.Gas: UpdateGas(); break;
            case HoodMove.GrappleGround: UpdateGrappleGround(); break;
            case HoodMove.GrappleAir: UpdateGrappleAir(); break;
            case HoodMove.Leap: UpdateLeap(); break;
            case HoodMove.Guard: UpdateGuard(); break;
            case HoodMove.Counter: UpdateCounter(); break;
            default: Finish(); break;
        }
    }

    private void Finish(bool helpless = false)
    {
        CleanUp();
        move = HoodMove.None;
        EndOwnSpecial(helpless);
    }

    private void CleanUp()
    {
        guardActive = false;
        if (guardShape != null) Destroy(guardShape);
        guardShape = null;
        reeling = false;
        if (grapple != null) grapple.Retract();
        grapple = null;
    }

    protected override void OnOwnSpecialCancelled()
    {
        CleanUp();
        move = HoodMove.None;
    }

    protected override void OnLockedForMatchEnd()
    {
        CleanUp();
        EndRage();
    }

    // ---- Neutral: pistols ----

    private void StartGun()
    {
        Begin(HoodMove.Gun, SpecialPose.Throw, false, false);
        shotsFired = 0;
        nextActionTime = Time.time + gunFirstShotDelay;
    }

    // One press fires the whole combo: right gun, left gun, right gun.
    private void UpdateGun()
    {
        if (Time.time < nextActionTime) return;

        if (shotsFired < Mathf.Max(1, gunShotsPerPress))
        {
            FireBullet(shotsFired);
            shotsFired++;
            nextActionTime = Time.time + gunShotInterval;
            endTime = Time.time + gunEndLag;
            return;
        }

        if (endTime > 0f && Time.time >= endTime) Finish();
    }

    private void FireBullet(int shotIndex)
    {
        Transform gun = shotIndex % 2 == 0 ? rightGun : leftGun;
        Projectile.Settings s = gunShot.CloneWithDamage(raging ? rageGunDamage : 1f);
        if (!IsOnGround) s.launchAngle = gunAirAngle;
        s.pierce = raging;
        Vector3 spawn = GetProjectileSpawnPoint(gun, 0.4f);
        spawn.z = transform.position.z;
        Projectile.Spawn(this, bulletPrefab, spawn, FacingDirection, s);
        PlaySound(shotClip);
    }

    // The CPU's ranged attack (it calls RangedAttack, not the Special button): one shot.
    protected override void LongDistanceAttack()
    {
        FindGuns();
        FireBullet(0);
    }

    // ---- Side: gas grenade ----

    private void StartGas()
    {
        if (Time.time < nextGasTime) return;
        nextGasTime = Time.time + gasCooldown;
        Begin(HoodMove.Gas, SpecialPose.Throw);
    }

    private void UpdateGas()
    {
        if (!actionDone && Elapsed >= gasThrowTimes.x)
        {
            actionDone = true;
            Projectile.Settings s = gasGrenade.CloneWithDamage(raging ? rageGas.z : 1f);
            Vector3 spawn = GetProjectileSpawnPoint(leftGun != null ? leftGun : rightHand, 0.35f);
            spawn.z = transform.position.z;
            Projectile p = Projectile.Spawn(this, null, spawn, FacingDirection, s);
            if (p != null)
            {
                bool strong = raging;
                // The cloud belongs to whoever owns the grenade when it bursts: a
                // reflected grenade's cloud used to hurt the reflector and spare Red Hood.
                p.OnExploded = point => SpawnGasCloud(p.Owner, point, strong);
            }
        }

        if (Elapsed >= gasThrowTimes.y) Finish();
    }

    private void SpawnGasCloud(Character cloudOwner, Vector3 point, bool strong)
    {
        if (cloudOwner == null) cloudOwner = this;
        float radius = strong ? rageGas.x : gasCloud.x;
        float duration = strong ? rageGas.y : gasCloud.y;
        float tick = gasCloud.w * (strong ? rageGas.z : 1f);
        Color c = strong ? new Color(rageColor.r, rageColor.g, rageColor.b, gasColor.a) : gasColor;
        GasCloud.Create(cloudOwner, point, radius, duration, gasCloud.z, tick, c);
    }

    // ---- Up: grapnel (or the raging leap) ----

    private void StartGrapple()
    {
        if (raging)
        {
            // Wings of Rebellion: a long invincible leap with no hit.
            Begin(HoodMove.Leap, SpecialPose.Rise, true);
            SpendAirJumps();
            MakeInvincibleFor(rageLeap.z);
            SetOwnMotion(rageLeap.x, 0.7f, rageLeap.y);
            ExplosionFlash.Create(BodyBounds.center, 0.9f, new Color(rageColor.r, rageColor.g, rageColor.b, 0.5f), 0.3f);
            return;
        }

        if (IsOnGround)
        {
            Begin(HoodMove.GrappleGround, SpecialPose.Hold);
        }
        else
        {
            Begin(HoodMove.GrappleAir, SpecialPose.Hold, true);
            SpendAirJumps();
            // Hangs in the air for a moment while the hook goes out.
            SetOwnMotion(-1f, 0.3f, grappleShootDelay.y);
        }
    }

    private void UpdateLeap()
    {
        if (Time.time >= nextActionTime)
        {
            nextActionTime = Time.time + 0.08f;
            ExplosionFlash.Create(BodyBounds.center, 0.25f, new Color(rageColor.r, rageColor.g, rageColor.b, 0.6f), 0.25f);
        }
        if (Elapsed >= rageLeap.y) Finish(true);
    }

    private void UpdateGrappleGround()
    {
        if (!actionDone && Elapsed >= grappleShootDelay.x)
        {
            actionDone = true;
            Vector3 from = rightHand.position;
            float rad = grappleGroundAngle * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad) * FacingDirection, Mathf.Sin(rad), 0f);
            Vector3 tip = from + dir * grappleGroundReach;
            grapple = GrappleLine.Create(rightHand, tip, 0.08f);

            Character caught = FindFighterAlong(from, tip);
            if (caught != null)
            {
                grapple.SetTarget(caught.BodyBounds.center);
                // Yanked in: launched up and toward Red Hood.
                int towardMe = caught.BodyBounds.center.x >= transform.position.x ? -1 : 1;
                HitOther(caught, grappleGrabDamage, grappleGrabKnockback, towardMe, false, true);
            }
        }

        if (actionDone && grapple != null && Elapsed >= grappleShootDelay.x + 0.2f)
        {
            grapple.Retract();
            grapple = null;
        }

        if (Elapsed >= grappleGroundTime) Finish();
    }

    private void UpdateGrappleAir()
    {
        if (!actionDone)
        {
            if (Elapsed < grappleShootDelay.y) return;
            actionDone = true;

            if (TryFindLedgeInReach(grappleAirReach, out Vector2 ledge, out int side))
            {
                // Hooks the edge and reels him in under it; the ledge catches him there.
                Vector3 hookPoint = new Vector3(ledge.x, ledge.y, transform.position.z);
                grapple = GrappleLine.Create(rightHand, hookPoint, 0.08f);
                // Where the top of his head should end up: just outside and below the edge.
                Bounds b = BodyBounds;
                reelTarget = new Vector3(ledge.x + side * (b.extents.x + 0.2f), ledge.y - 0.2f, transform.position.z);
                reeling = true;
                reelEnd = Time.time + grappleReel.y;
                return;
            }

            // Nothing to hook: the hook flies straight up (hitting anyone there) and gives a small lift.
            Vector3 from = rightHand.position;
            Vector3 tip = from + Vector3.up * 3.5f;
            grapple = GrappleLine.Create(rightHand, tip, 0.1f);
            Character hit = FindFighterAlong(from, tip);
            if (hit != null)
            {
                int dir = hit.BodyBounds.center.x >= transform.position.x ? 1 : -1;
                HitOther(hit, grappleAirLiftAndDamage.y, grappleAirKnockback, dir, false, true);
            }
            SetOwnMotion(grappleAirLiftAndDamage.x, 0.6f, 0.2f);
            endTime = Time.time + 0.35f;
            return;
        }

        if (reeling)
        {
            Bounds now = BodyBounds;
            Vector3 toTarget = reelTarget - new Vector3(now.center.x, now.max.y, reelTarget.z);
            toTarget.z = 0f;
            if (Time.time >= reelEnd)
            {
                // The reel is over without the ledge catching him: he falls helpless.
                Finish(true);
                return;
            }
            if (toTarget.magnitude < 0.3f)
            {
                // At the edge: hang there on the line until the reel ends, so the
                // ledge can still catch him (it used to drop him helpless at once,
                // for example just after letting go of that ledge).
                SetOwnVelocity(Vector3.zero, 0.1f);
                return;
            }
            SetOwnVelocity(toTarget.normalized * grappleReel.x, 0.1f);
            return;
        }

        if (grapple != null && Time.time >= endTime - 0.15f)
        {
            grapple.Retract();
            grapple = null;
        }
        if (Time.time >= endTime) Finish(true);
    }

    // The first opponent touching the line from one point to another.
    private Character FindFighterAlong(Vector3 from, Vector3 to)
    {
        const int steps = 12;
        foreach (Character other in Fighters)
        {
            if (other == null || other == this || other.IsDead) continue;
            Bounds b = other.BodyBounds;
            b.Expand(new Vector3(0.3f, 0.3f, 10f));
            for (int i = 0; i <= steps; i++)
            {
                if (b.Contains(Vector3.Lerp(from, to, i / (float)steps))) return other;
            }
        }
        return null;
    }

    // ---- Down: guard (or the raging counter) ----

    private void StartGuard()
    {
        if (raging)
        {
            Begin(HoodMove.Counter, SpecialPose.Hold);
            SetOwnMotion(IsOnGround ? (float?)null : -1f, 0f, rageCounterTimes.z);
            ShowGuardShape(new Color(rageColor.r, rageColor.g, rageColor.b, 0.35f));
            return;
        }
        Begin(HoodMove.Guard, SpecialPose.Hold);
        SetOwnMotion(IsOnGround ? (float?)null : -1.5f, 0f, guardTimes.z + guardEndLag);
        ShowGuardShape(guardColor);
    }

    private void ShowGuardShape(Color color)
    {
        if (guardShape != null) Destroy(guardShape);
        Bounds b = BodyBounds;
        guardShape = SpecialVisuals.Shape(PrimitiveType.Sphere, transform, Vector3.zero,
            Vector3.one, color, true, "Guard");
        guardShape.transform.position = new Vector3(b.center.x + FacingDirection * (b.extents.x + 0.1f), b.center.y, b.center.z);
        // Sized in world units whatever the fighter's own scale.
        Vector3 lossy = transform.lossyScale;
        // The fighter is turned 90 degrees to face left or right, so its own z runs
        // along the fight line: the shield is thin that way, facing the opponent.
        guardShape.transform.localScale = new Vector3(
            b.size.y * 0.5f / Mathf.Max(0.0001f, lossy.x), b.size.y * 0.8f / Mathf.Max(0.0001f, lossy.y), 0.25f / Mathf.Max(0.0001f, lossy.z));
        guardShape.SetActive(false);
    }

    private void UpdateGuard()
    {
        float t = Elapsed;
        if (!actionDone)
        {
            guardActive = t >= guardTimes.x;
            if (guardShape != null) guardShape.SetActive(guardActive);
            bool letGo = !IsSpecialHeld && t >= guardTimes.y;
            if (letGo || t >= guardTimes.z)
            {
                actionDone = true;
                guardActive = false;
                if (guardShape != null) guardShape.SetActive(false);
                endTime = Time.time + guardEndLag;
            }
            return;
        }
        if (Time.time >= endTime) Finish();
    }

    private void UpdateCounter()
    {
        float t = Elapsed;
        guardActive = t >= rageCounterTimes.x && t <= rageCounterTimes.y;
        if (guardShape != null) guardShape.SetActive(guardActive);
        if (t >= rageCounterTimes.z) Finish();
    }

    // A hit on the guard (or the counter).
    protected override bool InterceptOwnHit(HitData hit)
    {
        if (!guardActive || hit.isThrow) return false;
        if (hit.attacker == this) return false;

        if (move == HoodMove.Counter)
        {
            if (hit.isProjectile) return false; // sent back in InterceptOwnProjectile
            if (hit.attacker != null && !hit.isCounter)
            {
                float dmg = Mathf.Max(rageCounterDamage.y, hit.damage * rageCounterDamage.x);
                int dir = hit.attacker.transform.position.x >= transform.position.x ? 1 : -1;
                hit.attacker.TakeHit(new HitData
                {
                    damage = dmg,
                    attacker = this,
                    directionX = dir,
                    knockback = rageCounterKnockback,
                    knockbackMultiplier = 1f,
                    attackerFreezes = true,
                    isCounter = true,
                    moveInstance = Time.frameCount,
                    hasHitPoint = true,
                    hitPoint = hit.attacker.BodyBounds.center
                });
            }
            SmashFx.Parry(BodyBounds.center);
            return true;
        }

        // Rebel's Guard: half the damage, no launch, a small hit back, more rage.
        float taken = hit.damage * guardDamageTaken;
        TakeQuietDamage(taken);
        AddGauge(hit.damage * rageGaugePerDamage.y);
        if (hit.attacker != null && !hit.isProjectile && !hit.isCounter)
        {
            int dir = hit.attacker.transform.position.x >= transform.position.x ? 1 : -1;
            hit.attacker.TakeHit(new HitData
            {
                damage = guardHitBack,
                attacker = this,
                directionX = dir,
                knockback = guardHitBackKnockback,
                knockbackMultiplier = 1f,
                attackerFreezes = false,
                isCounter = true,
                moveInstance = Time.frameCount,
                hasHitPoint = true,
                hitPoint = hit.attacker.BodyBounds.center
            });
        }
        SmashFx.HitSpark(hit.hasHitPoint ? hit.hitPoint : BodyBounds.center, 2f, 0f, guardColor);
        return true;
    }

    // A shot reaching the guard: soaked up (Rebel's Guard) or sent back (raging counter).
    protected override bool InterceptOwnProjectile(Projectile projectile)
    {
        if (!guardActive || projectile == null || projectile.Owner == this) return false;
        if (move == HoodMove.Counter)
        {
            projectile.Reflect(this, 1.5f, rageCounterDamage.x);
            SmashFx.Parry(BodyBounds.center);
            return true;
        }
        float dmg = projectile.Damage;
        projectile.Absorb();
        TakeQuietDamage(dmg * guardDamageTaken);
        AddGauge(dmg * rageGaugePerDamage.y);
        return true;
    }
}
