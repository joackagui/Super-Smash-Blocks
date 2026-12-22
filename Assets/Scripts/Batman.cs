using UnityEngine;

public class Batman : Character
{
    [Tooltip("Batarang model. Its own scripts and physics are switched off; the projectile moves it.")]
    [SerializeField] private GameObject batarangPrefab;
    [Tooltip("How the batarang flies. Speed and gravity match Joker's throwables.")]
    [SerializeField] private Projectile.Settings batarang =
        new Projectile.Settings(9f, 13f, 15f, 12f, 0f, 1.5f, 0.4f, 0f, 0f, new AttackKnockback(35f, 20f, 50f))
        {
            // The batarang's own Spin animation turns it, as before.
            faceFlightDirection = false
        };
    [Tooltip("Animator state on the batarang model that spins it.")]
    [SerializeField] private string batarangSpinState = "Base Layer.Spin";

    private Transform throwHand;

    // Batman fights with the full Smash moveset (jab combo, tilts, smash attacks,
    // aerials and specials). Joker and Red Hood share his Attack moves but keep
    // their own Special button for now (see CharacterMoveset).
    protected override bool UsesSmashMoveset => true;

    // Ring of the C-hand from the middle of the fist while hanging (see CharacterStage).
    protected override Vector2 LedgeHandRingOffset => new Vector2(0.2f, 0.155f);

    protected override void LongDistanceAttack()
    {
        if (throwHand == null) throwHand = FindDeepChild("RightHand");

        // Leaves from the hand (at body height), not from the feet, so on the
        // ground it no longer touches the floor the moment it appears.
        Vector3 spawn = GetProjectileSpawnPoint(throwHand, 0.5f);
        Projectile p = Projectile.Spawn(this, batarangPrefab, spawn, FacingDirection, batarang);

        Animator spin = p != null && p.Visual != null ? p.Visual.GetComponentInChildren<Animator>() : null;
        if (spin != null)
        {
            foreach (AnimatorControllerParameter param in spin.parameters)
            {
                if (param.name == "Spin" && param.type == AnimatorControllerParameterType.Bool)
                {
                    spin.SetBool("Spin", true);
                }
            }
            int hash = Animator.StringToHash(batarangSpinState);
            if (spin.HasState(0, hash)) spin.Play(hash, 0, 0f);
        }
    }
}
