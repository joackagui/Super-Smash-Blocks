using UnityEngine;

// Something a fighter throws or shoots: Red Hood's bullets and Joker's knife,
// pistol and dynamite. It moves on the fight line by itself (no physics), so
// fast bullets never pass through a fighter between two frames.
// Create one with Projectile.Spawn(...).
public class Projectile : MonoBehaviour
{
    [System.Serializable]
    public class Settings
    {
        [Tooltip("Damage in percent.")]
        public float damage = 5f;
        [Tooltip("Launch speed in meters per second.")]
        public float speed = 20f;
        [Tooltip("Angle above horizontal when it leaves the hand, in degrees. 0 = straight ahead.")]
        public float launchAngle = 0f;
        [Tooltip("How fast it falls (m/s per second). 0 = flies straight.")]
        public float gravity = 0f;
        [Tooltip("Spin while flying, degrees per second. 0 = points where it flies.")]
        public float spinSpeed = 0f;
        [Tooltip("Turn the model to point where it flies. Off = keep the model's own rotation (or its own spin animation, like the batarang).")]
        public bool faceFlightDirection = true;
        [Tooltip("Seconds before it disappears (or blows up if it explodes).")]
        public float lifetime = 1f;
        [Tooltip("Radius of the touch check, in meters.")]
        public float hitRadius = 0.25f;
        [Tooltip("Above 0, it explodes and hits every fighter in this radius (meters).")]
        public float explosionRadius = 0f;
        [Tooltip("Size of the model's longest side, in meters. 0 = keep the model's own size.")]
        public float visualSize = 0.5f;
        [Tooltip("Color of the stand-in shape when there is no model.")]
        public Color fallbackColor = new Color(1f, 0.85f, 0.3f);
        [Tooltip("Played when it hits a fighter or explodes.")]
        public AudioClip impactSound;
        public AttackKnockback knockback = new AttackKnockback(30f, 20f, 50f);
        [Tooltip("Above 0, it bounces off the floor and walls instead of stopping (0.5 = keeps half its speed). It explodes when its time runs out (Joker's grenade).")]
        public float bounce = 0f;
        [Tooltip("An explosive goes off as soon as it touches a fighter. Off = it bounces on and waits for its fuse.")]
        public bool explodeOnFighter = true;
        [Tooltip("Color of the flash when it explodes.")]
        public Color explosionColor = new Color(1f, 0.55f, 0.1f, 1f);
        [Tooltip("Flies through fighters, hitting each one once (Red Hood's raging gun).")]
        public bool pierce = false;
        [Tooltip("Damage drops after flying this far (m): x = middle range starts, y = far range starts. 0 = no drop (Red Hood's gun, like Persona 5 Joker's).")]
        public Vector2 falloffDistance = Vector2.zero;
        [Tooltip("Damage at middle range (x) and far range (y), used when Falloff Distance is set.")]
        public Vector2 falloffDamage = Vector2.zero;

        public Settings() { }

        // A copy with its own knockback, so changing it never changes the fighter's settings.
        public Settings CloneWithDamage(float damageMultiplier)
        {
            Settings copy = (Settings)MemberwiseClone();
            copy.damage = damage * damageMultiplier;
            copy.falloffDamage = falloffDamage * damageMultiplier;
            if (knockback != null)
            {
                copy.knockback = new AttackKnockback(knockback.launchAngle, knockback.baseKnockback,
                    knockback.knockbackGrowth, knockback.damageMultiplier);
            }
            return copy;
        }

        public Settings(float damage, float speed, float launchAngle, float gravity, float spinSpeed,
                        float lifetime, float hitRadius, float explosionRadius, float visualSize,
                        AttackKnockback knockback)
        {
            this.damage = damage;
            this.speed = speed;
            this.launchAngle = launchAngle;
            this.gravity = gravity;
            this.spinSpeed = spinSpeed;
            this.lifetime = lifetime;
            this.hitRadius = hitRadius;
            this.explosionRadius = explosionRadius;
            this.visualSize = visualSize;
            this.knockback = knockback;
        }
    }

    private Character owner;
    private Settings settings;
    private Vector3 velocity;
    private Transform visual;
    public Transform Visual => visual;
    private float dieTime;
    private bool finished;
    private bool resting;
    private Vector3 startPosition;
    private System.Collections.Generic.HashSet<Character> piercedFighters;

    public Character Owner => owner;
    public float Damage => settings != null ? settings.damage : 0f;
    // Called with the spot where it went off (Red Hood's gas grenade leaves its cloud there).
    public System.Action<Vector3> OnExploded;
    public bool IsFinished => finished;
    public Vector3 Velocity => velocity;
    // Seconds left before it disappears or blows up.
    public float TimeLeft => Mathf.Max(0f, dieTime - Time.time);
    private static readonly Collider[] overlapHits = new Collider[16];

    public static Projectile Spawn(Character owner, GameObject visualPrefab, Vector3 position, int directionX, Settings settings)
    {
        GameObject root = new GameObject(visualPrefab != null ? visualPrefab.name + " (thrown)" : "Bullet");
        root.transform.position = position;

        Projectile p = root.AddComponent<Projectile>();
        p.owner = owner;
        p.settings = settings;

        int dir = directionX >= 0 ? 1 : -1;
        float rad = settings.launchAngle * Mathf.Deg2Rad;
        p.velocity = new Vector3(Mathf.Cos(rad) * dir, Mathf.Sin(rad), 0f) * settings.speed;
        p.dieTime = Time.time + Mathf.Max(0.05f, settings.lifetime);
        p.startPosition = position;
        p.visual = p.CreateVisual(visualPrefab, settings, dir);
        return p;
    }

    private Transform CreateVisual(GameObject prefab, Settings s, int dir)
    {
        GameObject v;
        if (prefab != null)
        {
            v = Instantiate(prefab, transform);
        }
        else
        {
            // No model: a small glowing slug, stretched along the flight.
            v = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            v.transform.SetParent(transform, false);
            v.transform.localScale = new Vector3(0.35f, 0.35f, 1f);
            Renderer r = v.GetComponent<Renderer>();
            if (r != null)
            {
                // Its own material, freed with the shot (.material leaked one per shot).
                // Owned by the projectile itself: scripts on the visual are removed below.
                Material m = new Material(r.sharedMaterial) { color = s.fallbackColor };
                r.sharedMaterial = m;
                OwnedMaterials.Own(gameObject, m);
            }
        }

        v.name = "Visual";
        v.transform.localPosition = Vector3.zero;
        v.transform.localRotation = Quaternion.identity;

        // The model only shows; the projectile does its own hit checks and moves
        // itself. Its colliders, physics and scripts (like the old Batarang
        // script) are switched off at once and removed, so they never hit anyone.
        foreach (MonoBehaviour script in v.GetComponentsInChildren<MonoBehaviour>())
        {
            script.enabled = false;
            Destroy(script);
        }
        foreach (Collider c in v.GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
            Destroy(c);
        }
        foreach (Rigidbody rbChild in v.GetComponentsInChildren<Rigidbody>())
        {
            rbChild.isKinematic = true;
            Destroy(rbChild);
        }

        FitSize(v.transform, s.visualSize);
        transform.rotation = s.faceFlightDirection
            ? Quaternion.LookRotation(velocity.sqrMagnitude > 0f ? velocity : Vector3.right * dir, Vector3.up)
            : Quaternion.identity;
        return v.transform;
    }

    // Scales the model so its longest side matches the wanted size, whatever
    // scale the imported model came with.
    private static void FitSize(Transform v, float size)
    {
        if (size <= 0f) return;
        Renderer[] renderers = v.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (longest <= 0.0001f) return;
        v.localScale *= size / longest;
    }

    void Update()
    {
        if (finished) return;

        // The game is paused with timeScale 0, so this stops by itself.
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 from = transform.position;
        if (!resting) velocity.y -= settings.gravity * dt;
        Vector3 to = from + velocity * dt;

        if (CheckPath(from, to)) return;

        transform.position = to;

        if (settings.spinSpeed != 0f && visual != null)
        {
            // Spins end over end, like a thrown knife.
            visual.Rotate(Vector3.right, settings.spinSpeed * dt, Space.Self);
        }
        else if (settings.faceFlightDirection && velocity.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(velocity, Vector3.up);
        }

        if (Time.time >= dieTime)
        {
            if (settings.explosionRadius > 0f) Explode(transform.position);
            else Finish();
        }
    }

    // Checks everything along this frame's move. Returns true when it stopped.
    private bool CheckPath(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        int steps = Mathf.Max(1, Mathf.CeilToInt(distance / Mathf.Max(0.05f, settings.hitRadius)));

        for (int i = 1; i <= steps; i++)
        {
            Vector3 point = from + delta * (i / (float)steps);
            int count = Physics.OverlapSphereNonAlloc(point, settings.hitRadius, overlapHits, ~0, QueryTriggerInteraction.Collide);
            for (int h = 0; h < count; h++)
            {
                Collider other = overlapHits[h];
                if (other == null || other.transform.IsChildOf(transform)) continue;
                if (TryImpact(other, point)) return true;
            }
        }

        return false;
    }

    private bool TryImpact(Collider other, Vector3 point)
    {
        Character character = other.GetComponentInParent<Character>();
        if (character != null)
        {
            if (character == owner || character.IsDead) return false;

            // Batman's cape sends it back: it flies on, now his. A guard can also
            // soak it up (Red Hood's), which ends it.
            if (character.TryReflectProjectile(this)) return finished;

            if (settings.explosionRadius > 0f)
            {
                if (!settings.explodeOnFighter) return false;
                Explode(point);
                return true;
            }

            if (settings.pierce)
            {
                if (piercedFighters == null) piercedFighters = new System.Collections.Generic.HashSet<Character>();
                if (piercedFighters.Contains(character)) return false;
                int pierceDir = velocity.x >= 0f ? 1 : -1;
                if (HitFighter(character, pierceDir))
                {
                    piercedFighters.Add(character);
                    PlayImpactSound(point);
                }
                return false;
            }

            int dir = velocity.x >= 0f ? 1 : -1;
            if (!HitFighter(character, dir))
            {
                // Dodged or invincible: it flies on.
                return false;
            }

            PlayImpactSound(point);
            Finish();
            return true;
        }

        GameObject go = other.gameObject;
        bool solid = go.CompareTag("Ground") || go.CompareTag("Barrier");
        // Platforms can be jumped through, so shots pass them too, unless they
        // are falling onto one (a lobbed throw). Flat shots used to vanish on them.
        bool platform = go.CompareTag("Platform") && velocity.y < -0.5f;
        if ((solid || platform) && settings.bounce > 0f)
        {
            return Bounce(other, point, platform);
        }
        if (solid || platform)
        {
            transform.position = point;
            if (settings.explosionRadius > 0f) Explode(point);
            else Finish();
            return true;
        }

        return false;
    }

    // Bounces off the floor or a wall (Joker's grenade), settling on the floor when slow.
    private bool Bounce(Collider surface, Vector3 point, bool platform)
    {
        if (resting) return false;
        Bounds b = surface.bounds;
        bool fromAbove = platform || (velocity.y < -0.5f && transform.position.y >= b.max.y - settings.hitRadius);
        if (fromAbove)
        {
            transform.position = new Vector3(point.x, b.max.y + settings.hitRadius, point.z);
            velocity.y = -velocity.y * settings.bounce;
            velocity.x *= 0.6f;
            if (velocity.y < 1.5f)
            {
                velocity = Vector3.zero;
                resting = true;
            }
        }
        else
        {
            // A wall or the side of the stage: back off and turn round.
            float side = transform.position.x < b.center.x ? -1f : 1f;
            float edge = side < 0f ? b.min.x - settings.hitRadius : b.max.x + settings.hitRadius;
            transform.position = new Vector3(edge, transform.position.y, transform.position.z);
            velocity.x = Mathf.Abs(velocity.x) * side * settings.bounce;
        }
        return true;
    }

    private float DamageAtRange()
    {
        if (settings.falloffDistance.x <= 0f) return settings.damage;
        float travelled = Vector3.Distance(startPosition, transform.position);
        if (settings.falloffDistance.y > 0f && travelled >= settings.falloffDistance.y) return settings.falloffDamage.y;
        if (travelled >= settings.falloffDistance.x) return settings.falloffDamage.x;
        return settings.damage;
    }

    // Turns the flight by the given degrees (positive = up when flying right).
    // Joker steers his rocket with this.
    public void Steer(float degrees)
    {
        if (finished || degrees == 0f) return;
        velocity = Quaternion.AngleAxis(degrees, Vector3.forward) * velocity;
        if (settings.faceFlightDirection && velocity.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(velocity, Vector3.up);
        }
    }

    // Sets the speed and keeps the direction.
    public void SetSpeed(float speed)
    {
        if (finished || velocity.sqrMagnitude < 0.0001f) return;
        velocity = velocity.normalized * Mathf.Max(0f, speed);
    }

    public void SetDamage(float damage)
    {
        if (settings != null) settings.damage = damage;
    }

    // Soaked up by a guard: it just disappears.
    public void Absorb()
    {
        if (finished) return;
        SmashFx.HitSpark(transform.position, 2f, 0f, new Color(1f, 1f, 1f, 0.8f));
        Finish();
    }

    // Goes off where it is now (an explosive), or just disappears.
    public void Detonate()
    {
        if (finished) return;
        if (settings.explosionRadius > 0f) Explode(transform.position);
        else Finish();
    }

    private bool HitFighter(Character target, int directionX)
    {
        HitData hit = new HitData
        {
            damage = DamageAtRange(),
            attacker = owner,
            directionX = directionX,
            knockback = settings.knockback,
            knockbackMultiplier = 1f,
            attackerFreezes = false,
            isProjectile = true,
            moveId = StaleMoveIds.Projectile,
            moveInstance = GetEntityId().GetHashCode(),
            hasHitPoint = true,
            hitPoint = transform.position
        };
        return target.TakeHit(hit);
    }

    // Sends the projectile back the other way, faster and stronger, owned by the
    // fighter who reflected it (so it can now hit the one who threw it).
    public void Reflect(Character newOwner, float speedMultiplier, float damageMultiplier)
    {
        if (finished || newOwner == null) return;

        owner = newOwner;
        settings = settings.CloneWithDamage(damageMultiplier);
        // Sent back as a new throw: a stick lying on the floor used to climb away
        // forever (no gravity while resting), a reflected bullet always did its
        // far-range damage, and a piercing shot couldn't hit fighters it had passed.
        resting = false;
        startPosition = transform.position;
        piercedFighters = null;

        float dir = transform.position.x >= newOwner.transform.position.x ? 1f : -1f;
        float speedX = Mathf.Max(Mathf.Abs(velocity.x), settings.speed * 0.5f) * speedMultiplier;
        velocity.x = dir * speedX;
        // Thrown objects get a little lift so they don't drop straight away; shots keep flying straight.
        if (settings.gravity > 0f) velocity.y = Mathf.Max(velocity.y, 2f);
        dieTime = Time.time + Mathf.Max(0.05f, settings.lifetime);

        if (settings.faceFlightDirection && velocity.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(velocity, Vector3.up);
        }
    }

    private void Explode(Vector3 point)
    {
        if (finished) return;
        finished = true;

        int count = Physics.OverlapSphereNonAlloc(point, settings.explosionRadius, overlapHits, ~0, QueryTriggerInteraction.Collide);
        System.Collections.Generic.HashSet<Character> done = new System.Collections.Generic.HashSet<Character>();
        for (int i = 0; i < count; i++)
        {
            Collider c = overlapHits[i];
            if (c == null) continue;
            Character target = c.GetComponentInParent<Character>();
            if (target == null || target == owner || target.IsDead || done.Contains(target)) continue;
            done.Add(target);
            int dir = target.transform.position.x >= point.x ? 1 : -1;
            HitFighter(target, dir);
        }

        PlayImpactSound(point);
        if (settings.explosionColor == new Color(1f, 0.55f, 0.1f, 1f)) ExplosionFlash.Create(point, settings.explosionRadius);
        else ExplosionFlash.Create(point, settings.explosionRadius, settings.explosionColor, 0.4f);
        if (OnExploded != null) OnExploded(point);
        Destroy(gameObject);
    }

    private void PlayImpactSound(Vector3 point)
    {
        if (settings.impactSound == null) return;
        GameObject audioGo = new GameObject("Projectile Sound");
        audioGo.transform.position = point;
        AudioSource source = audioGo.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.clip = settings.impactSound;
        source.Play();
        Destroy(audioGo, settings.impactSound.length + 0.1f);
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        Destroy(gameObject);
    }
}
