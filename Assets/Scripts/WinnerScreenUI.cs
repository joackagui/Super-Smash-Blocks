using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections;

public class WinnerScreenUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI promptText;
    [Tooltip("Starts a rematch with the same fighters and stage (Enter, or the controller's bottom button).")]
    [SerializeField] private InputActionReference nextAction;
    [Tooltip("Goes back to character selection. Left empty, it uses \"Return Button\" from the same input asset as Next (Escape, or the controller's right button).")]
    [SerializeField] private InputActionReference changeCharactersAction;
    [SerializeField] private string changeCharactersActionName = "Return Button";
    [TextArea]
    [SerializeField] private string promptMessage = "ENTER: REMATCH\nESC: CHANGE CHARACTERS";
    [SerializeField] private float blinkSpeed = 1.2f;

    private bool isLoading;
    private bool canInteract;
    private Coroutine blinkRoutine;
    private InputAction resolvedChangeCharactersAction;

    private void Awake()
    {
        if (promptText != null)
        {
            SetAlphaTMP(promptText, 0f);
            promptText.gameObject.SetActive(false);
        }
        
        canInteract = false;
    }

    private void OnEnable()
    {
        BindAction(nextAction, OnNextPerformed);

        resolvedChangeCharactersAction = ResolveChangeCharactersAction();
        if (resolvedChangeCharactersAction != null)
        {
            resolvedChangeCharactersAction.performed += OnChangeCharactersPerformed;
            resolvedChangeCharactersAction.Enable();
        }
    }

    private void OnDisable()
    {
        UnbindAction(nextAction, OnNextPerformed);

        if (resolvedChangeCharactersAction != null)
        {
            resolvedChangeCharactersAction.performed -= OnChangeCharactersPerformed;
            resolvedChangeCharactersAction = null;
        }
    }

    private InputAction ResolveChangeCharactersAction()
    {
        if (changeCharactersAction != null && changeCharactersAction.action != null)
        {
            return changeCharactersAction.action;
        }

        if (nextAction == null || nextAction.action == null || nextAction.action.actionMap == null)
        {
            return null;
        }

        return nextAction.action.actionMap.FindAction(changeCharactersActionName, false);
    }

    public void ShowPrompt()
    {
        if (promptText != null)
        {
            promptText.gameObject.SetActive(true);

            if (!string.IsNullOrEmpty(promptMessage))
            {
                // Two choices take more room than the old single line, so let
                // the text shrink to fit its box instead of overflowing.
                promptText.fontSizeMax = promptText.fontSize;
                promptText.enableAutoSizing = true;
                promptText.text = promptMessage;
            }

            SetAlphaTMP(promptText, 1f);
            
            if (blinkRoutine != null)
            {
                StopCoroutine(blinkRoutine);
            }
            
            blinkRoutine = StartCoroutine(BlinkText(promptText));
            canInteract = true;
        }
    }

    private IEnumerator BlinkText(TextMeshProUGUI tmp)
    {
        while (true)
        {
            float alpha = (Mathf.Sin(Time.time * blinkSpeed * Mathf.PI * 2f) + 1f) / 2f;
            SetAlphaTMP(tmp, alpha);
            yield return null;
        }
    }

    private void SetAlphaTMP(TextMeshProUGUI tmp, float alpha)
    {
        if (tmp == null) return;
        Color c = tmp.color;
        c.a = alpha;
        tmp.color = c;
    }

    private static void BindAction(InputActionReference r, System.Action<InputAction.CallbackContext> cb)
    {
        if (r == null || r.action == null) return;
        r.action.performed += cb;
        r.action.Enable();
    }

    private static void UnbindAction(InputActionReference r, System.Action<InputAction.CallbackContext> cb)
    {
        if (r == null || r.action == null) return;
        r.action.performed -= cb;
    }

    private void OnNextPerformed(InputAction.CallbackContext context)
    {
        if (isLoading || !canInteract || GameManager.Instance == null) return;
        isLoading = true;

        MusicManager.Instance?.PlayMenuSelect();
        GameManager.Instance.Rematch();
    }

    private void OnChangeCharactersPerformed(InputAction.CallbackContext context)
    {
        if (isLoading || !canInteract || GameManager.Instance == null) return;
        isLoading = true;

        MusicManager.Instance?.PlayMenuBack();
        GameManager.Instance.GoToCharacterSelection();
    }
}