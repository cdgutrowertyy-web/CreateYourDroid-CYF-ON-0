using UnityEngine;

public class TouchInputOverlay : MonoBehaviour {
    private const int ButtonCount = 6;
    private static TouchInputOverlay instance;
    private readonly bool[] pressed = new bool[ButtonCount];
    private readonly bool[] wasPressed = new bool[ButtonCount];
    private GUIStyle buttonStyle;

    private enum TouchButton {
        Up,
        Down,
        Left,
        Right,
        Confirm,
        Cancel
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize() {
        if (instance != null)
            return;

        GameObject overlay = new GameObject("Touch Input Overlay");
        instance = overlay.AddComponent<TouchInputOverlay>();
        DontDestroyOnLoad(overlay);
    }

    public static UndertaleInput.ButtonState GetButtonState(KeyCode key) {
        if (instance == null)
            return UndertaleInput.ButtonState.NONE;

        int index = ButtonIndex(key);
        if (index < 0)
            return UndertaleInput.ButtonState.NONE;

        if (instance.pressed[index])
            return instance.wasPressed[index]
                ? UndertaleInput.ButtonState.HELD
                : UndertaleInput.ButtonState.PRESSED;

        return instance.wasPressed[index]
            ? UndertaleInput.ButtonState.RELEASED
            : UndertaleInput.ButtonState.NONE;
    }

    public static int Horizontal {
        get {
            if (instance == null || instance.pressed[(int)TouchButton.Left] == instance.pressed[(int)TouchButton.Right])
                return 0;
            return instance.pressed[(int)TouchButton.Left] ? -1 : 1;
        }
    }

    public static int Vertical {
        get {
            if (instance == null || instance.pressed[(int)TouchButton.Down] == instance.pressed[(int)TouchButton.Up])
                return 0;
            return instance.pressed[(int)TouchButton.Down] ? -1 : 1;
        }
    }

    private void Update() {
        for (int i = 0; i < ButtonCount; i++) {
            wasPressed[i] = pressed[i];
            pressed[i] = false;
        }

        if (!Application.isMobilePlatform)
            return;

        for (int i = 0; i < Input.touchCount; i++) {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                continue;

            RegisterTouch(touch.position);
        }
    }

    private void RegisterTouch(Vector2 screenPosition) {
        Vector2 guiPosition = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
        for (int i = 0; i < ButtonCount; i++)
            if (ButtonRect((TouchButton)i).Contains(guiPosition))
                pressed[i] = true;
    }

    private void OnGUI() {
        if (!Application.isMobilePlatform)
            return;

        if (buttonStyle == null) {
            buttonStyle = new GUIStyle(GUI.skin.button);
            buttonStyle.alignment = TextAnchor.MiddleCenter;
            buttonStyle.fontStyle = FontStyle.Bold;
            buttonStyle.fontSize = Mathf.Clamp(Screen.height / 32, 18, 32);
        }

        Color previousColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.48f);
        DrawButton(TouchButton.Up, "^");
        DrawButton(TouchButton.Down, "v");
        DrawButton(TouchButton.Left, "<");
        DrawButton(TouchButton.Right, ">");
        DrawButton(TouchButton.Confirm, "Z");
        DrawButton(TouchButton.Cancel, "X");
        GUI.color = previousColor;
    }

    private void DrawButton(TouchButton button, string label) {
        GUI.Button(ButtonRect(button), label, buttonStyle);
    }

    private static Rect ButtonRect(TouchButton button) {
        const float margin = 22f;
        float size = Mathf.Min(76f, Mathf.Max(48f, (Screen.width - margin * 2f) / 4f));

        switch (button) {
            case TouchButton.Up:
                return new Rect(margin + size, Screen.height - margin - size * 2f, size, size);
            case TouchButton.Down:
                return new Rect(margin + size, Screen.height - margin - size, size, size);
            case TouchButton.Left:
                return new Rect(margin, Screen.height - margin - size * 1.5f, size, size);
            case TouchButton.Right:
                return new Rect(margin + size * 2f, Screen.height - margin - size * 1.5f, size, size);
            case TouchButton.Confirm:
                return new Rect(Screen.width - margin - size, Screen.height - margin - size * 2f, size, size);
            default:
                return new Rect(Screen.width - margin - size, Screen.height - margin - size, size, size);
        }
    }

    private static int ButtonIndex(KeyCode key) {
        switch (key) {
            case KeyCode.UpArrow: return (int)TouchButton.Up;
            case KeyCode.DownArrow: return (int)TouchButton.Down;
            case KeyCode.LeftArrow: return (int)TouchButton.Left;
            case KeyCode.RightArrow: return (int)TouchButton.Right;
            case KeyCode.Z: return (int)TouchButton.Confirm;
            case KeyCode.X: return (int)TouchButton.Cancel;
            default: return -1;
        }
    }
}
