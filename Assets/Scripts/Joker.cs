using System.Collections.Generic;
using UnityEngine;

// Joker fights with Batman's Smash Attack moves (jab combo, tilts, smash attacks,
// dash attack, aerials) and Snake's four specials from Super Smash Bros. Ultimate,
// turned into Joker's gag bombs:
//   Neutral (Special): Snake's Hand Grenade. Joker lights a stick of dynamite.
//            Keep Special held to hold it while the fuse burns, let go to throw:
//            stick forward = long throw, nothing = short lob, down = drop it at his
//            feet. It bounces and goes off when it touches someone or its fuse ends.
//            Held too long, it blows up in his hand. Two can be out at once.
//   Side:    Snake's Remote Missile. Joker stands still and steers a grinning rocket
//            with up and down. It speeds up as it flies and hits harder the faster
//            it goes. Special again blows it up where it is.
//   Up:      Snake's Cypher. A bunch of balloons carries him up (it bumps anyone
//            right above him). Attack lets go with an air attack, Special lets go.
//            He falls helpless afterwards, and it can't be used again until he lands.
//   Down:    Snake's C4. Joker plants a gift-box bomb at his feet (or drops it in
//            the air); it sticks to the floor, a wall or an opponent it touches.
//            Down + Special again sets it off. It hurts Joker too if he is close.
public class Joker : Character
{
    [System.Serializable]
    public class Throwable
    {
        public string name = "Thing";
        [Tooltip("Model to throw. Empty = a small colored ball.")]
        public GameObject model;
        [Tooltip("Higher = picked more often.")]
        public float chance = 1f;
        public Projectile.Settings settings = new Projectile.Settings();

        public Throwable() { }

        public Throwable(string name, float chance, Projectile.Settings settings)
        {
            this.name = name;
            this.chance = chance;
            this.settings = settings;
        }
    }

    protected override bool UsesSmashMoveset => true;
    protected override bool UsesSmashSpecials => true;

    [Header("Models")]
    [Tooltip("Joker's throwing models. The one named Dynamite is his grenade (neutral special).")]
    [SerializeField] private Throwable[] throwables = new Throwable[]
    {
        new Throwable("Knife", 1f, new Projectile.Settings()),
        new Throwable("Pistol", 1f, new Projectile.Settings()),
        new Throwable("Dynamite", 1f, new Projectile.Settings()),
    };

    [Header("Neutral special: dynamite grenade (Snake's Hand Grenade)")]
    [Tooltip("Seconds from lighting the dynamite to the blast, in his hand or in the air.")]
    [SerializeField] private float grenadeFuse = 2.2f;
    [Tooltip("Most sticks of dynamite out at once (Snake: 2).")]
    [SerializeField] private int grenadesAtOnce = 2;
    [Tooltip("Seconds from letting go of Special to the dynamite leaving his hand.")]
    [SerializeField] private float grenadeThrowDelay = 0.12f;
    [Tooltip("Seconds after the throw before Joker can act again.")]
    [SerializeField] private float grenadeEndLag = 0.25f;
    [Tooltip("Throw speed (m/s): x = forward held, y = nothing held, z = down held.")]
    [SerializeField] private Vector3 grenadeThrowSpeeds = new Vector3(13f, 8f, 1.5f);
    [Tooltip("Throw angle (degrees above horizontal): x = forward held, y = nothing held, z = down held.")]
    [SerializeField] private Vector3 grenadeThrowAngles = new Vector3(25f, 45f, 0f);
    [Tooltip("How the dynamite flies and blows up (speed, angle and lifetime are set by the throw and the fuse). Visual Size 1.85 = the size of his old thrown dynamite.")]
    [SerializeField] private Projectile.Settings grenade = new Projectile.Settings(
        damage: 9f, speed: 8f, launchAngle: 45f, gravity: 22f, spinSpeed: 540f,
        lifetime: 2.2f, hitRadius: 0.45f, explosionRadius: 1.5f, visualSize: 1.85f,
        knockback: new AttackKnockback(60f, 45f, 70f))
    {
        bounce = 0.45f,
        fallbackColor = new Color(0.85f, 0.15f, 0.1f)
    };
    [Tooltip("Damage (%) Joker takes when the dynamite goes off in his hand.")]
    [SerializeField] private float grenadeInHandDamage = 9f;
    [SerializeField] private AttackKnockback grenadeInHandKnockback = new AttackKnockback(80f, 40f, 60f);

    [Header("Side special: steered rocket (Snake's Remote Missile)")]
    [Tooltip("Seconds from the press to the rocket leaving.")]
    [SerializeField] private float rocketStartDelay = 0.3f;
    [Tooltip("Rocket speed (m/s): x = when it leaves, y = at full speed.")]
    [SerializeField] private Vector2 rocketSpeed = new Vector2(4f, 12f);
    [Tooltip("Seconds to reach full speed.")]
    [SerializeField] private float rocketAccelerationTime = 1f;
    [Tooltip("How fast up and down turn the rocket (degrees per second).")]
    [SerializeField] private float rocketTurnRate = 170f;
    [Tooltip("Seconds the rocket flies before it blows up by itself.")]
    [SerializeField] private float rocketLifetime = 3f;
    [Tooltip("Damage (%): x = slow, y = at full speed (Snake: 7% and 14%).")]
    [SerializeField] private Vector2 rocketDamage = new Vector2(7f, 14f);
    [Tooltip("Seconds after the rocket is gone before Joker can act again.")]
    [SerializeField] private float rocketEndLag = 0.3f;
    [Tooltip("In the air Joker sinks this slowly (m/s) while he steers.")]
    [SerializeField] private float rocketAirSinkSpeed = 1.2f;
    [SerializeField] private Projectile.Settings rocket = new Projectile.Settings(
        damage: 7f, speed: 4f, launchAngle: 0f, gravity: 0f, spinSpeed: 0f,
        lifetime: 3f, hitRadius: 0.3f, explosionRadius: 0.9f, visualSize: 0.7f,
        knockback: new AttackKnockback(40f, 35f, 85f))
    {
        fallbackColor = new Color(0.55f, 0.15f, 0.75f)
    };

    [Header("Up special: balloons (Snake's Cypher)")]
    [Tooltip("How fast the balloons carry him up (m/s).")]
    [SerializeField] private float balloonRiseSpeed = 7f;
    [Tooltip("Seconds the balloons carry him up.")]
    [SerializeField] private float balloonTime = 1f;
    [Tooltip("How much left/right steering he keeps while rising (0 to 1).")]
    [SerializeField] private float balloonDrift = 0.6f;
    [Tooltip("Damage (%) to an opponent right above him as he starts rising.")]
    [SerializeField] private float balloonBumpDamage = 5f;
    [Tooltip("Seconds from the start in which the rise bumps opponents above him.")]
    [SerializeField] private float balloonBumpTime = 0.4f;
    [SerializeField] private AttackKnockback balloonBumpKnockback = new AttackKnockback(85f, 40f, 50f);

    [Header("Down special: sticky C4")]
    [Tooltip("Damage (%) of the blast (Snake: 17%).")]
    [SerializeField] private float c4Damage = 17f;
    [Tooltip("Blast radius (m).")]
    [SerializeField] private float c4Radius = 1.6f;
    [SerializeField] private AttackKnockback c4Knockback = new AttackKnockback(80f, 40f, 80f);
    [Tooltip("Joker takes this much of the damage when he is in his own blast.")]
    [SerializeField] private float c4SelfDamageScale = 0.6f;
    [Tooltip("Seconds a planted bomb waits before it fizzles out by itself.")]
    [SerializeField] private float c4Lifetime = 20f;
    [Tooltip("Seconds from the press: x = bomb planted, y = end of the move.")]
    [SerializeField] private Vector2 c4PlantTimes = new Vector2(0.15f, 0.4f);
    [Tooltip("Seconds from the press when setting it off: x = blast, y = end of the move.")]
    [SerializeField] private Vector2 c4DetonateTimes = new Vector2(0.12f, 0.35f);

    private enum JokerMove { None, GrenadeHold, GrenadeThrow, Rocket, Balloons, PlantC4, DetonateC4 }

    private JokerMove move = JokerMove.None;
    private float moveStart;
    private float grenadeLitTime;
    private bool actionDone;
    private float endTime = -1f;
    private GameObject heldGrenade;
    private readonly List<Projectile> grenadesOut = new List<Projectile>();
    private Projectile activeRocket;
    private float rocketLaunchTime;
    private int rocketTurnSign = 1;
    private float nextRocketPuff;
    private BalloonBunch balloons;
    private bool balloonsUsedInAir;
    private readonly HashSet<Character> bumped = new HashSet<Character>();
    private StickyBomb c4;
    private Transform throwHand;
    private Transform heldKnife;
    private bool partsFound;

    // Character has its own Start, so the hand is looked up on first use.
    private void FindParts()
    {
        if (partsFound) return;
        partsFound = true;
        throwHand = FindDeepChild("RightHand");
        heldKnife = FindDeepChild("Knife");
    }

    private GameObject DynamiteModel
    {
        get
        {
            if (throwables == null) return null;
            foreach (Throwable t in throwables)
            {
                if (t != null && t.model != null && t.name == "Dynamite") return t.model;
            }
            return null;
        }
    }

    private Transform Hand
    {
        get
        {
            FindParts();
            return throwHand != null ? throwHand : transform;
        }
    }

    private float Elapsed => Time.time - moveStart;

    // ---- Read by the CPU's AI ----

    // No rocket of his is flying, so a side special starts one.
    public bool CanStartRocket => activeRocket == null || activeRocket.IsFinished;

    // His own rocket, while he stands steering it (null otherwise).
    public Projectile SteeredRocket =>
        move == JokerMove.Rocket && activeRocket != null && !activeRocket.IsFinished && activeRocket.Owner == this
            ? activeRocket : null;

    // The gift-box bomb he has planted and not set off yet (null when none).
    public StickyBomb PlantedBomb => c4 != null && !c4.IsDone ? c4 : null;

    public float BombRadius => c4Radius;

    // The up/down stick value that turns his rocket toward a point, the way a
    // player would steer it (0 when it already points close enough).
    public float RocketSteerToward(Vector3 point, float deadZoneDegrees)
    {
        Projectile r = SteeredRocket;
        if (r == null || r.Velocity.sqrMagnitude < 0.0001f) return 0f;
        Vector2 heading = new Vector2(r.Velocity.x, r.Velocity.y);
        Vector2 toPoint = new Vector2(point.x - r.transform.position.x, point.y - r.transform.position.y);
        float angle = Vector2.SignedAngle(heading, toPoint);
        if (Mathf.Abs(angle) <= deadZoneDegrees) return 0f;
        // UpdateRocket turns by stick * rocketTurnSign: positive degrees turn left (counterclockwise).
        return Mathf.Sign(angle) * rocketTurnSign;
    }

    // ---- Every frame ----

    protected override void UpdateOwnFighter()
    {
        // The balloons come back on landing, and also after a hit or a ledge
        // grab (like Smash): before, a Joker hit off stage after using them had
        // no up special left and fell.
        if (IsOnGround || IsInHitstun || IsHangingOnLedge) balloonsUsedInAir = false;
        // A sticky bomb doesn't outlast his KO.
        if (IsDead && c4 != null && !c4.IsDone) { c4.Fizzle(); c4 = null; }
        grenadesOut.RemoveAll(g => g == null || g.IsFinished);
    }

    // ---- Starting and running a special ----

    protected override bool DoOwnSpecial(SpecialSlot slot)
    {
        FindParts();
        switch (slot)
        {
            case SpecialSlot.Neutral: StartGrenade(); return true;
            case SpecialSlot.Side: StartRocket(); return true;
            case SpecialSlot.Up: StartBalloons(); return true;
            case SpecialSlot.Down: StartC4(); return true;
        }
        return false;
    }

    private void Begin(JokerMove m, SpecialPose pose, bool catchesLedge = false)
    {
        move = m;
        moveStart = Time.time;
        actionDone = false;
        endTime = -1f;
        BeginOwnSpecial(pose, catchesLedge);
        PlaySpecialSound();
    }

    protected override void UpdateOwnSpecial()
    {
        switch (move)
        {
            case JokerMove.GrenadeHold: UpdateGrenadeHold(); break;
            case JokerMove.GrenadeThrow: UpdateGrenadeThrow(); break;
            case JokerMove.Rocket: UpdateRocket(); break;
            case JokerMove.Balloons: UpdateBalloons(); break;
            case JokerMove.PlantC4: UpdatePlantC4(); break;
            case JokerMove.DetonateC4: UpdateDetonateC4(); break;
            default: Finish(); break;
        }
    }

    private void Finish(bool helpless = false)
    {
        move = JokerMove.None;
        EndOwnSpecial(helpless);
    }

    protected override void OwnSpecialPressedAgain()
    {
        if (move == JokerMove.Rocket && activeRocket != null && !activeRocket.IsFinished)
        {
            // Special again: the rocket goes off where it is.
            activeRocket.Detonate();
        }
        else if (move == JokerMove.Balloons)
        {
            LetGoOfBalloons();
            Finish(true);
        }
    }

    protected override void OnOwnSpecialCancelled()
    {
        // Hit while holding the dynamite: it drops from his hand, fuse still burning.
        // Not on a KO or at GAME!: a live stick used to drop and blow up then.
        if (!IsDead && !IsMatchLocked
            && (move == JokerMove.GrenadeHold || (move == JokerMove.GrenadeThrow && !actionDone)))
        {
            float left = grenadeFuse - (Time.time - grenadeLitTime);
            if (left > 0.05f) SpawnGrenade(0f, 0f, left, true);
        }
        RemoveHeldGrenade();
        if (move == JokerMove.Balloons) LetGoOfBalloons();
        move = JokerMove.None;
    }

    protected override void OnLockedForMatchEnd()
    {
        RemoveHeldGrenade();
        LetGoOfBalloons();
    }

    // ---- Neutral: dynamite grenade ----

    private void StartGrenade()
    {
        grenadesOut.RemoveAll(g => g == null || g.IsFinished);
        if (grenadesOut.Count >= Mathf.Max(1, grenadesAtOnce)) return;

        Begin(JokerMove.GrenadeHold, SpecialPose.Hold);
        grenadeLitTime = Time.time;
        ShowHeldGrenade();
    }

    private void UpdateGrenadeHold()
    {
        if (Time.time - grenadeLitTime >= grenadeFuse)
        {
            BlowUpInHand();
            return;
        }

        // Let go of Special (the CPU never holds it): throw.
        if (!IsSpecialHeld)
        {
            move = JokerMove.GrenadeThrow;
            moveStart = Time.time;
            actionDone = false;
            ShowOwnSpecialPose(SpecialPose.Throw);
        }
    }

    private void UpdateGrenadeThrow()
    {
        if (!actionDone && Elapsed >= grenadeThrowDelay)
        {
            actionDone = true;
            RemoveHeldGrenade();
            float left = grenadeFuse - (Time.time - grenadeLitTime);
            if (left <= 0.05f)
            {
                BlowUpInHand();
                return;
            }

            Vector2 stick = StickInput;
            int kind = stick.y < -0.5f ? 2 : (stick.x * FacingDirection >= 0.5f ? 0 : 1);
            SpawnGrenade(grenadeThrowSpeeds[kind], grenadeThrowAngles[kind], left, false);
            endTime = Time.time + grenadeEndLag;
        }

        if (actionDone && Time.time >= endTime) Finish();
    }

    private void SpawnGrenade(float speed, float angle, float fuseLeft, bool dropped)
    {
        Projectile.Settings s = grenade.CloneWithDamage(1f);
        // A stick dropped when Joker is hit or grabbed goes off on its fuse only:
        // it used to blow up at once on the attacker it dropped into.
        if (dropped) s.explodeOnFighter = false;
        s.speed = speed;
        s.launchAngle = angle;
        s.lifetime = fuseLeft;
        Vector3 spawn = dropped ? Hand.position : GetProjectileSpawnPoint(Hand, 0.35f);
        spawn.z = transform.position.z;
        Projectile p = Projectile.Spawn(this, DynamiteModel, spawn, FacingDirection, s);
        if (p != null) grenadesOut.Add(p);
    }

    private void BlowUpInHand()
    {
        RemoveHeldGrenade();
        Vector3 point = Hand.position;
        ExplosionFlash.Create(point, grenade.explosionRadius);
        float r = grenade.explosionRadius;
        foreach (Character other in Fighters)
        {
            if (other == null || other == this || other.IsDead) continue;
            Bounds b = other.BodyBounds;
            if (b.SqrDistance(point) > r * r) continue;
            HitOther(other, grenade.damage, grenade.knockback, b.center.x >= point.x ? 1 : -1, true);
        }
        move = JokerMove.None;
        EndOwnSpecial();
        TakeSelfHit(grenadeInHandDamage, grenadeInHandKnockback, -FacingDirection);
    }

    private void ShowHeldGrenade()
    {
        RemoveHeldGrenade();
        GameObject model = DynamiteModel;
        heldGrenade = model != null
            ? SpecialVisuals.ModelCopy(model, Hand, grenade.visualSize)
            : SpecialVisuals.Shape(PrimitiveType.Capsule, Hand, Vector3.zero, new Vector3(0.12f, 0.25f, 0.12f),
                grenade.fallbackColor, false, "Dynamite");
        if (heldKnife != null) heldKnife.gameObject.SetActive(false);
    }

    private void RemoveHeldGrenade()
    {
        if (heldGrenade != null) Destroy(heldGrenade);
        heldGrenade = null;
        if (heldKnife != null) heldKnife.gameObject.SetActive(true);
    }

    protected override bool CanFireRanged
    {
        get
        {
            grenadesOut.RemoveAll(g => g == null || g.IsFinished);
            return grenadesOut.Count < Mathf.Max(1, grenadesAtOnce);
        }
    }

    // The CPU's ranged attack (it calls RangedAttack, not the Special button): a short lob.
    protected override void LongDistanceAttack()
    {
        FindParts();
        grenadesOut.RemoveAll(g => g == null || g.IsFinished);
        if (grenadesOut.Count >= Mathf.Max(1, grenadesAtOnce)) return;
        SpawnGrenade(grenadeThrowSpeeds.y, grenadeThrowAngles.y, grenadeFuse, false);
    }

    // ---- Side: steered rocket ----

    private void StartRocket()
    {
        if (activeRocket != null && !activeRocket.IsFinished) return;
        Begin(JokerMove.Rocket, SpecialPose.Hold);
        SetOwnMotion(IsOnGround ? (float?)null : -rocketAirSinkSpeed, 0f,
            rocketStartDelay + rocketLifetime + rocketEndLag + 1f);
    }

    private void UpdateRocket()
    {
        if (!actionDone)
        {
            if (Elapsed < rocketStartDelay) return;
            actionDone = true;
            Projectile.Settings s = rocket.CloneWithDamage(1f);
            s.speed = rocketSpeed.x;
            s.damage = rocketDamage.x;
            s.lifetime = rocketLifetime;
            Vector3 spawn = GetProjectileSpawnPoint(Hand, 0.6f);
            spawn.z = transform.position.z;
            activeRocket = Projectile.Spawn(this, null, spawn, FacingDirection, s);
            if (activeRocket != null) DecorateRocket(activeRocket);
            rocketLaunchTime = Time.time;
            rocketTurnSign = FacingDirection;
            return;
        }

        // Steers only its own rocket: one Batman's cape sent back is his now.
        bool flying = activeRocket != null && !activeRocket.IsFinished && activeRocket.Owner == this;
        if (flying)
        {
            float t = rocketAccelerationTime > 0f ? Mathf.Clamp01((Time.time - rocketLaunchTime) / rocketAccelerationTime) : 1f;
            activeRocket.SetSpeed(Mathf.Lerp(rocketSpeed.x, rocketSpeed.y, t));
            activeRocket.SetDamage(Mathf.Lerp(rocketDamage.x, rocketDamage.y, t));
            float turn = StickInput.y;
            if (Mathf.Abs(turn) > 0.3f) activeRocket.Steer(turn * rocketTurnRate * Time.deltaTime * rocketTurnSign);

            // A small flame puff behind it.
            if (Time.time >= nextRocketPuff && activeRocket.Velocity.sqrMagnitude > 0.01f)
            {
                nextRocketPuff = Time.time + 0.06f;
                Vector3 back = activeRocket.transform.position - activeRocket.Velocity.normalized * 0.4f;
                ExplosionFlash.Create(back, 0.1f, new Color(1f, 0.6f, 0.15f, 0.8f), 0.2f);
            }
            return;
        }

        if (endTime < 0f)
        {
            endTime = Time.time + rocketEndLag;
            activeRocket = null;
        }
        if (Time.time >= endTime) Finish();
    }

    // A white grinning face at the front of the purple rocket.
    private static void DecorateRocket(Projectile p)
    {
        GameObject face = SpecialVisuals.Shape(PrimitiveType.Sphere, p.transform, new Vector3(0f, 0f, 0.3f),
            Vector3.one * 0.22f, Color.white, false, "Face");
        SpecialVisuals.Shape(PrimitiveType.Cube, face.transform, new Vector3(0f, -0.15f, 0.45f),
            new Vector3(0.7f, 0.12f, 0.1f), new Color(0.85f, 0.1f, 0.15f), false, "Grin");
    }

    // ---- Up: balloons ----

    private void StartBalloons()
    {
        if (!IsOnGround && balloonsUsedInAir) return;
        balloonsUsedInAir = true;
        Begin(JokerMove.Balloons, SpecialPose.Rise, true);
        SpendAirJumps();
        SetOwnMotion(balloonRiseSpeed, balloonDrift, balloonTime);
        bumped.Clear();
        balloons = BalloonBunch.Create(transform, Hand);
    }

    private void UpdateBalloons()
    {
        if (Elapsed <= balloonBumpTime) BumpOpponentsAbove();

        // Attack lets go with an air attack (the press waited for the move to end).
        if (AttackQueued)
        {
            LetGoOfBalloons();
            Finish();
            MarkHelpless();
            return;
        }

        if (Elapsed >= balloonTime)
        {
            LetGoOfBalloons();
            Finish(true);
        }
    }

    private void BumpOpponentsAbove()
    {
        Bounds me = BodyBounds;
        Bounds zone = new Bounds(new Vector3(me.center.x, me.max.y + 0.4f, me.center.z),
            new Vector3(me.size.x + 0.6f, 1.2f, 4f));
        foreach (Character other in Fighters)
        {
            if (other == null || other == this || other.IsDead || bumped.Contains(other)) continue;
            if (!zone.Intersects(other.BodyBounds)) continue;
            bumped.Add(other);
            int dir = other.BodyBounds.center.x >= me.center.x ? 1 : -1;
            HitOther(other, balloonBumpDamage, balloonBumpKnockback, dir, false, true);
        }
    }

    private void LetGoOfBalloons()
    {
        if (balloons != null) balloons.FloatAway();
        balloons = null;
    }

    // ---- Down: sticky C4 ----

    private void StartC4()
    {
        if (c4 != null && !c4.IsDone)
        {
            Begin(JokerMove.DetonateC4, SpecialPose.Hold);
            return;
        }
        c4 = null;
        Begin(JokerMove.PlantC4, SpecialPose.Throw);
    }

    private void UpdatePlantC4()
    {
        if (!actionDone && Elapsed >= c4PlantTimes.x)
        {
            actionDone = true;
            Bounds me = BodyBounds;
            Vector3 spot;
            Vector3 velocity;
            if (IsOnGround)
            {
                spot = new Vector3(me.center.x + FacingDirection * (me.extents.x + 0.35f), me.min.y + 0.14f, transform.position.z);
                velocity = Vector3.zero;
            }
            else
            {
                spot = new Vector3(Hand.position.x, me.center.y, transform.position.z);
                velocity = new Vector3(0f, -4f, 0f);
            }

            // Planted right on an opponent standing there: it sticks to them.
            Character stickTo = null;
            foreach (Character other in Fighters)
            {
                if (other == null || other == this || other.IsDead) continue;
                if (other.BodyBounds.SqrDistance(spot) <= 0.3f * 0.3f) { stickTo = other; break; }
            }

            c4 = StickyBomb.Spawn(this, spot, velocity, c4Damage, c4Radius, c4Knockback, c4SelfDamageScale, c4Lifetime, stickTo);
        }

        if (Elapsed >= c4PlantTimes.y) Finish();
    }

    private void UpdateDetonateC4()
    {
        if (!actionDone && Elapsed >= c4DetonateTimes.x)
        {
            actionDone = true;
            StickyBomb bomb = c4;
            c4 = null;
            if (bomb != null && !bomb.IsDone)
            {
                // The blast can hit Joker himself, which ends this move by itself.
                bomb.Detonate();
                if (!OwnSpecialActive) return;
            }
        }

        if (Elapsed >= c4DetonateTimes.y) Finish();
    }
}
