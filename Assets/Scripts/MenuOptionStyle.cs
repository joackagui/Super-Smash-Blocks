using UnityEngine;
using TMPro;

// The look of a list of menu options, copied from the main menu: the selected
// option grows to 1.15x and blinks (alpha = |sin(time * 4)|), the others stay
// at their normal size and color. Uses unscaled time so it also blinks while
// the game is paused (Time.timeScale = 0).
//
// Any menu can use it: call Setup once with its option texts, Select when the
// highlighted option changes, and Tick every frame.
[System.Serializable]
public class MenuOptionStyle
{
    public float selectedScale = 1.15f;
    public float unselectedScale = 1f;
    public float blinkSpeed = 4f;

    private TextMeshProUGUI[] options;
    private Vector3[] baseScales;
    private Color[] baseColors;
    private int selectedIndex = -1;

    public int SelectedIndex => selectedIndex;

    public void Setup(TextMeshProUGUI[] optionTexts)
    {
        options = optionTexts ?? new TextMeshProUGUI[0];
        baseScales = new Vector3[options.Length];
        baseColors = new Color[options.Length];

        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] != null)
            {
                baseScales[i] = options[i].transform.localScale;
                baseColors[i] = options[i].color;
            }
            else
            {
                baseScales[i] = Vector3.one;
                baseColors[i] = Color.white;
            }
        }

        selectedIndex = -1;
    }

    public void Select(int index)
    {
        if (options == null)
            return;

        selectedIndex = index;

        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] == null)
                continue;

            float scale = i == selectedIndex ? selectedScale : unselectedScale;
            options[i].transform.localScale = baseScales[i] * scale;
            options[i].color = baseColors[i];
        }

        Tick();
    }

    // Blinks the selected option. Call every frame while the menu is open.
    public void Tick()
    {
        if (options == null || selectedIndex < 0 || selectedIndex >= options.Length)
            return;

        SetBlinking(selectedIndex);
    }

    // Blinks one option without changing which one is selected. Useful for
    // menus where several options can be highlighted at once.
    public void SetBlinking(int index)
    {
        if (options == null || index < 0 || index >= options.Length || options[index] == null)
            return;

        Color c = baseColors[index];
        c.a = BlinkAlpha(blinkSpeed);
        options[index].color = c;
    }

    // Puts every option back to its normal size and color.
    public void Restore()
    {
        if (options == null)
            return;

        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] == null)
                continue;

            options[i].transform.localScale = baseScales[i];
            options[i].color = baseColors[i];
        }

        selectedIndex = -1;
    }

    public static float BlinkAlpha(float speed)
    {
        return Mathf.Abs(Mathf.Sin(Time.unscaledTime * speed));
    }
}
