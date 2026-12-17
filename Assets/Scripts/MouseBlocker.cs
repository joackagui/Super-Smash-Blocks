using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

// The game is played with keyboard and controllers only. This hides the mouse
// cursor everywhere and stops menus from reacting to the mouse: no clicks,
// no hover, no scroll. It starts by itself; nothing needs to be added to a scene.
//
// Mouse buttons used as fighter controls (Player 2's attacks) still work,
// because those are read by the fighters' own input actions, not the UI.
public class MouseBlocker : MonoBehaviour
{
    private static MouseBlocker instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateInstance()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject("MouseBlocker");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MouseBlocker>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        Apply();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            HideCursor();
    }

    private void LateUpdate()
    {
        // In the Unity Editor, Escape gives the cursor back; hide it again.
        if (Cursor.visible)
            Cursor.visible = false;
    }

    public static void Apply()
    {
        HideCursor();
        BlockPointerInput();
    }

    public static void HideCursor()
    {
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    // Removes the mouse actions from every UI input module, so UI buttons
    // can't be clicked, hovered or scrolled.
    public static void BlockPointerInput()
    {
        InputSystemUIInputModule[] modules = FindObjectsByType<InputSystemUIInputModule>(FindObjectsInactive.Include);
        foreach (InputSystemUIInputModule module in modules)
        {
            if (module == null)
                continue;

            module.point = null;
            module.leftClick = null;
            module.rightClick = null;
            module.middleClick = null;
            module.scrollWheel = null;
        }
    }
}
