using System.Collections;
using UnityEngine;

// Joker's ranged attack (Attack 2 standing still): he throws something at
// random, never the same thing twice in a row. A knife flies fast and
// straight, a pistol tumbles in an arc and goes off when it hits, and
// dynamite lobs in a high arc and blows up everyone nearby.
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

    // Joker fights with Batman's Smash Attack moves for now (jab combo, tilts,
    // smash attacks, dash attack, aerials: same animations and frame data).
    // His Special button stays his own: the random throw standing still, his
    // kick with left or right. Set UsesSmashSpecials to true (and add his own
    // special moves) once his Smash specials are chosen.
    protected override bool UsesSmashMoveset => true;
    protected override bool UsesSmashSpecials => false;

    [Header("Ranged: random throw")]
    [Tooltip("Things Joker can throw. Add more models here to widen the surprise. Speed 13 and gravity 12 match Batman's batarang.")]
    [SerializeField] private Throwable[] throwables = new Throwable[]
    {
        new Throwable("Knife", 1f, new Projectile.Settings(
            damage: 7f, speed: 13f, launchAngle: 5f, gravity: 12f, spinSpeed: 1080f,
            lifetime: 1f, hitRadius: 0.4f, explosionRadius: 0f, visualSize: 1.85f,
            knockback: new AttackKnockback(30f, 18f, 45f))),
        new Throwable("Pistol", 1f, new Projectile.Settings(
            damage: 5f, speed: 13f, launchAngle: 20f, gravity: 12f, spinSpeed: 720f,
            lifetime: 1.5f, hitRadius: 0.4f, explosionRadius: 0f, visualSize: 1.2f,
            knockback: new AttackKnockback(45f, 25f, 40f))),
        new Throwable("Dynamite", 1f, new Projectile.Settings(
            damage: 12f, speed: 13f, launchAngle: 35f, gravity: 12f, spinSpeed: 540f,
            lifetime: 1.8f, hitRadius: 0.4f, explosionRadius: 1.8f, visualSize: 1.85f,
            knockback: new AttackKnockback(50f, 40f, 95f))),
    };
    [Tooltip("Never throw the same thing twice in a row.")]
    [SerializeField] private bool neverSameTwiceInARow = true;
    [Tooltip("Name of the knife he holds in his hand. It hides while a knife is flying.")]
    [SerializeField] private string heldKnifeName = "Knife";

    private int lastThrowIndex = -1;
    private Transform throwHand;
    private Transform heldKnife;
    private bool partsFound;
    private Coroutine showKnifeRoutine;

    // Character has its own Start, so the hand is looked up on first use.
    private void FindParts()
    {
        if (partsFound) return;
        partsFound = true;
        throwHand = FindDeepChild("RightHand");
        heldKnife = FindDeepChild(heldKnifeName);
    }

    protected override void LongDistanceAttack()
    {
        if (throwables == null || throwables.Length == 0) return;
        FindParts();

        int index = PickThrowable();
        lastThrowIndex = index;
        Throwable t = throwables[index];
        if (t == null) return;

        Vector3 spawn = GetProjectileSpawnPoint(throwHand, 0.35f);
        Projectile.Spawn(this, t.model, spawn, FacingDirection, t.settings);

        if (heldKnife != null && t.name == "Knife")
        {
            heldKnife.gameObject.SetActive(false);
            if (showKnifeRoutine != null) StopCoroutine(showKnifeRoutine);
            showKnifeRoutine = StartCoroutine(ShowKnifeAgain(t.settings.lifetime));
        }
    }

    private int PickThrowable()
    {
        float total = 0f;
        for (int i = 0; i < throwables.Length; i++)
        {
            if (!CanPick(i)) continue;
            total += Mathf.Max(0f, throwables[i].chance);
        }

        if (total <= 0f) return Random.Range(0, throwables.Length);

        float roll = Random.value * total;
        int lastPickable = 0;
        for (int i = 0; i < throwables.Length; i++)
        {
            if (!CanPick(i)) continue;
            lastPickable = i;
            roll -= Mathf.Max(0f, throwables[i].chance);
            if (roll <= 0f) return i;
        }

        return lastPickable;
    }

    private bool CanPick(int i)
    {
        if (throwables[i] == null) return false;
        return !(neverSameTwiceInARow && throwables.Length > 1 && i == lastThrowIndex);
    }

    // The match ended while the knife was out of his hand: it's back for the victory pose.
    protected override void OnLockedForMatchEnd()
    {
        showKnifeRoutine = null;
        if (heldKnife != null) heldKnife.gameObject.SetActive(true);
    }

    private IEnumerator ShowKnifeAgain(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (heldKnife != null) heldKnife.gameObject.SetActive(true);
        showKnifeRoutine = null;
    }
}
