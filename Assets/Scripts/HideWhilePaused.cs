using UnityEngine;

// Hides a screen-space canvas (a banner, a splash) while the game is paused, so
// it doesn't draw on top of the pause menu.
[RequireComponent(typeof(Canvas))]
public class HideWhilePaused : MonoBehaviour
{
    private Canvas canvas;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
    }

    private void LateUpdate()
    {
        if (canvas != null) canvas.enabled = !PauseMenuManager.IsPaused;
    }
}
