using System.Collections;
using UnityEngine;

// Red Hood's ranged attack (Attack 2 standing still): quick pistol shots,
// first from the right gun, then from the left.
public class RedHood : Character
{
    // Red Hood fights with Batman's Smash Attack moves for now (jab combo, tilts,
    // smash attacks, dash attack, aerials: same animations and frame data).
    // His Special button stays his own: pistol shots standing still, his kick
    // with left or right. Set UsesSmashSpecials to true (and add his own special
    // moves) once his Smash specials are chosen.
    protected override bool UsesSmashMoveset => true;
    protected override bool UsesSmashSpecials => false;

    // Ring of the C-hand from the middle of the fist while hanging (see CharacterStage).
    protected override Vector2 LedgeHandRingOffset => new Vector2(0.065f, 0.245f);

    [Header("Ranged: pistol shots")]
    [Tooltip("Shots fired each time.")]
    [SerializeField] private int shotsPerAttack = 2;
    [Tooltip("Seconds between shots.")]
    [SerializeField] private float timeBetweenShots = 0.1f;
    [Tooltip("Sound of each shot.")]
    [SerializeField] private AudioClip shotClip;
    [Tooltip("Optional bullet model. Empty = a small glowing slug.")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Projectile.Settings bullet = new Projectile.Settings(
        damage: 4f, speed: 30f, launchAngle: 0f, gravity: 0f, spinSpeed: 0f,
        lifetime: 0.5f, hitRadius: 0.2f, explosionRadius: 0f, visualSize: 0.3f,
        knockback: new AttackKnockback(20f, 12f, 35f));

    private Transform rightGun;
    private Transform leftGun;
    private bool gunsFound;

    // Character has its own Start, so the guns are looked up on first use.
    private void FindGuns()
    {
        if (gunsFound) return;
        gunsFound = true;
        Transform rightHand = FindDeepChild("RightHand");
        Transform leftHand = FindDeepChild("LeftHand");
        rightGun = rightHand != null ? FindDeepChild(rightHand, "Gun") : null;
        leftGun = leftHand != null ? FindDeepChild(leftHand, "Gun") : null;
        if (rightGun == null) rightGun = rightHand;
        if (leftGun == null) leftGun = leftHand != null ? leftHand : rightGun;
    }

    protected override void LongDistanceAttack()
    {
        FindGuns();
        StartCoroutine(FireShots());
    }

    private IEnumerator FireShots()
    {
        for (int i = 0; i < shotsPerAttack; i++)
        {
            if (!IsActingFree) yield break;

            Transform gun = i % 2 == 0 ? rightGun : leftGun;
            Vector3 spawn = GetProjectileSpawnPoint(gun, 0.4f);
            Projectile.Spawn(this, bulletPrefab, spawn, FacingDirection, bullet);
            PlaySound(shotClip);

            if (i < shotsPerAttack - 1) yield return new WaitForSeconds(timeBetweenShots);
        }
    }
}
