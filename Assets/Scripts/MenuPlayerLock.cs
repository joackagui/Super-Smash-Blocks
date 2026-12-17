using UnityEngine;

// Decides which player is driving a menu. The first player to press one of
// their menu keys takes control; the other player's presses are ignored until
// the owner has been idle for InactivitySeconds or the lock is released
// (for example when an option is chosen or the menu closes).
//
// In single player, Player 2 never gets control.
public class MenuPlayerLock
{
    public float InactivitySeconds { get; set; }

    public bool HasOwner => owner.HasValue && !IsExpired();
    public Player.PlayerSlot? Owner => HasOwner ? owner : null;

    private Player.PlayerSlot? owner;
    private float lastInputTime;

    public MenuPlayerLock(float inactivitySeconds)
    {
        InactivitySeconds = inactivitySeconds;
    }

    public static bool IsSinglePlayer => GameManager.Instance != null && GameManager.Instance.IsSinglePlayer;

    // Player 2 can't touch any menu in single player.
    public static bool IsPlayerAllowed(Player.PlayerSlot slot)
    {
        return slot == Player.PlayerSlot.Player1 || !IsSinglePlayer;
    }

    // True when this player may use the menu right now (without taking it).
    public bool CanUse(Player.PlayerSlot slot)
    {
        if (!IsPlayerAllowed(slot))
            return false;

        return !HasOwner || owner.Value == slot;
    }

    // Takes or keeps control for this player and restarts the idle timer.
    // Returns false when the other player holds the menu.
    public bool TryUse(Player.PlayerSlot slot)
    {
        if (!CanUse(slot))
            return false;

        owner = slot;
        lastInputTime = Time.unscaledTime;
        return true;
    }

    public void Release()
    {
        owner = null;
    }

    private bool IsExpired()
    {
        return Time.unscaledTime - lastInputTime >= InactivitySeconds;
    }
}
