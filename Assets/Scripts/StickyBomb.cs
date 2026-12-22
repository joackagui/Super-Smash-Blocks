using UnityEngine;

// Joker's down special (Snake's C4): a gift-box bomb that sticks to the floor, a
// wall or an opponent and goes off when Joker presses Down + Special again. It
// hurts Joker too if he stands in the blast, like Snake's.
public class StickyBomb : MonoBehaviour
{
    private Character owner;
    private float damage;
    private float radius;
    private float selfDamageScale;
    private AttackKnockback knockback;
    private Vector3 velocity;
    private float gravity = 25f;
    private bool stuck;
    private Character stuckTo;
    private Vector3 stuckOffset;
    private float dieTime;
    private bool done;
    private Renderer blinkLight;
    private static readonly Collider[] overlapHits = new Collider[16];

    public bool IsDone => done;
    public Character StuckTo => stuckTo;

    public static StickyBomb Spawn(Character owner, Vector3 position, Vector3 velocity, float damage, float radius,
                                   AttackKnockback knockback, float selfDamageScale, float lifetime, Character stickTo)
    {
        GameObject go = new GameObject("Joker C4");
        go.transform.position = position;
        StickyBomb bomb = go.AddComponent<StickyBomb>();
        bomb.owner = owner;
        bomb.damage = damage;
        bomb.radius = radius;
        bomb.knockback = knockback;
        bomb.selfDamageScale = selfDamageScale;
        bomb.velocity = velocity;
        bomb.dieTime = Time.time + Mathf.Max(1f, lifetime);
        bomb.BuildVisual();
        if (stickTo != null) bomb.StickTo(stickTo);
        return bomb;
    }

    private void BuildVisual()
    {
        // A purple gift box with a green ribbon and a blinking light on top.
        SpecialVisuals.Shape(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(0.32f, 0.26f, 0.32f),
            new Color(0.5f, 0.15f, 0.7f), false, "Box");
        SpecialVisuals.Shape(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(0.34f, 0.27f, 0.08f),
            new Color(0.2f, 0.85f, 0.25f), false, "Ribbon");
        SpecialVisuals.Shape(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(0.08f, 0.27f, 0.34f),
            new Color(0.2f, 0.85f, 0.25f), false, "Ribbon");
        GameObject lamp = SpecialVisuals.Shape(PrimitiveType.Sphere, transform, new Vector3(0f, 0.17f, 0f),
            Vector3.one * 0.09f, Color.red, false, "Light");
        blinkLight = lamp.GetComponent<Renderer>();
    }

    private void StickTo(Character target)
    {
        stuck = true;
        stuckTo = target;
        stuckOffset = transform.position - target.BodyBounds.center;
        stuckOffset.z = 0f;
        // Kept on the body's outline, not deep inside it.
        stuckOffset.x = Mathf.Clamp(stuckOffset.x, -target.BodyBounds.extents.x, target.BodyBounds.extents.x);
        stuckOffset.y = Mathf.Clamp(stuckOffset.y, -target.BodyBounds.extents.y * 0.8f, target.BodyBounds.extents.y * 0.8f);
        velocity = Vector3.zero;
    }

    void Update()
    {
        if (done) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // paused

        if (Time.time >= dieTime)
        {
            Fizzle();
            return;
        }

        if (blinkLight != null)
        {
            bool on = Mathf.Repeat(Time.time, 0.5f) < 0.25f;
            SpecialVisuals.SetColor(blinkLight, on ? Color.red : new Color(0.3f, 0f, 0f));
        }

        if (stuck)
        {
            if (stuckTo != null)
            {
                // The fighter it sticks to was KO'd: it falls off and fizzles.
                if (stuckTo.IsDead) { Fizzle(); return; }
                Vector3 p = stuckTo.BodyBounds.center + stuckOffset;
                p.z = stuckTo.transform.position.z;
                transform.position = p;
            }
            return;
        }

        Vector3 from = transform.position;
        velocity.y -= gravity * dt;
        Vector3 to = from + velocity * dt;
        if (CheckStick(to)) return;
        transform.position = to;

        // Fell off the bottom of the stage.
        if (transform.position.y < -40f) Fizzle();
    }

    private bool CheckStick(Vector3 point)
    {
        int count = Physics.OverlapSphereNonAlloc(point, 0.2f, overlapHits, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider c = overlapHits[i];
            if (c == null || c.transform.IsChildOf(transform)) continue;

            Character ch = c.GetComponentInParent<Character>();
            if (ch != null)
            {
                if (ch == owner || ch.IsDead) continue;
                transform.position = point;
                StickTo(ch);
                return true;
            }

            GameObject go = c.gameObject;
            bool solid = go.CompareTag("Ground") || go.CompareTag("Barrier");
            bool platform = go.CompareTag("Platform") && velocity.y < 0f;
            if (solid || platform)
            {
                Bounds b = c.bounds;
                // Lands on top when falling onto it, else sticks to its side.
                if (velocity.y < 0f && point.y >= b.max.y - 0.3f) point.y = b.max.y + 0.13f;
                transform.position = point;
                stuck = true;
                velocity = Vector3.zero;
                return true;
            }
        }
        return false;
    }

    // Joker pressed Down + Special again: it goes off.
    public void Detonate()
    {
        if (done) return;
        done = true;
        Vector3 point = transform.position;

        foreach (Character target in Character.AllFighters)
        {
            if (target == null || target.IsDead) continue;
            Bounds b = target.BodyBounds;
            if (b.SqrDistance(point) > radius * radius) continue;
            int dir = b.center.x >= point.x ? 1 : -1;
            if (target == owner)
            {
                target.TakeSelfHit(damage * selfDamageScale, knockback, dir);
                continue;
            }
            target.TakeHit(new HitData
            {
                damage = damage,
                attacker = owner,
                directionX = dir,
                knockback = knockback,
                knockbackMultiplier = 1f,
                attackerFreezes = false,
                isProjectile = true,
                moveId = StaleMoveIds.Projectile,
                moveInstance = GetEntityId().GetHashCode(),
                hasHitPoint = true,
                hitPoint = b.ClosestPoint(point)
            });
        }

        ExplosionFlash.Create(point, radius);
        Destroy(gameObject);
    }

    // Goes away without a blast (too old, or the fighter it stuck to was KO'd).
    public void Fizzle()
    {
        if (done) return;
        done = true;
        ExplosionFlash.Create(transform.position, 0.3f, new Color(0.6f, 0.6f, 0.6f, 0.6f), 0.3f);
        Destroy(gameObject);
    }
}
