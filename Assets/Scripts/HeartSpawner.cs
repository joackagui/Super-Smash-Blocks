using UnityEngine;

// Spawns a healing heart once a fighter passes a damage threshold. Only one
// heart is on the stage at a time, and after one is picked up the next can
// appear only after a delay.
public class HeartSpawner : MonoBehaviour
{
    [SerializeField] private HeartPickup heartPrefab;
    [SerializeField] private Transform spawnPoint;

    [Tooltip("A heart appears once any fighter has more damage than this (%).")]
    [SerializeField] private float damageThreshold = 100f;
    [Tooltip("Seconds after a heart is picked up before another can appear.")]
    [SerializeField] private float respawnDelay = 15f;

    private HeartPickup activeHeart;
    private bool heartWasActive;
    private float nextSpawnAllowedTime;

    private void Update()
    {
        if (activeHeart != null)
        {
            return;
        }

        if (heartWasActive)
        {
            // The heart on stage was picked up (or removed): wait before the next one.
            heartWasActive = false;
            nextSpawnAllowedTime = Time.time + respawnDelay;
        }

        if (Time.time < nextSpawnAllowedTime)
        {
            return;
        }

        // No hearts during the victory screen.
        if (PauseMenuManager.IsPauseDisabled)
        {
            return;
        }

        if (GameManager.Instance == null)
        {
            return;
        }

        // Both fighters come back over the threshold in sudden death: no hearts then.
        if (GameManager.Instance.IsSuddenDeath)
        {
            return;
        }

        if (IsAboveThreshold(GameManager.Instance.GetPlayer1()) || IsAboveThreshold(GameManager.Instance.GetPlayer2()))
        {
            SpawnHeart();
        }
    }

    private bool IsAboveThreshold(Player player)
    {
        return player != null
            && player.character != null
            && player.character.CanAcceptActions
            && player.character.GetDamageReceived() > damageThreshold;
    }

    private void SpawnHeart()
    {
        if (heartPrefab == null)
        {
            return;
        }

        Vector3 position = spawnPoint != null ? spawnPoint.position : transform.position;

        activeHeart = Instantiate(heartPrefab, position, Quaternion.identity);
        heartWasActive = true;
    }
}
