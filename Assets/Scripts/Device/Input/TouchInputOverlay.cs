using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

[DefaultExecutionOrder(10000)]
public class TouchInputOverlay : MonoBehaviour {
    private const int ButtonCount = 6;
    private static TouchInputOverlay instance;
    private readonly HashSet<int>[] pointerIds = new HashSet<int>[ButtonCount];
    private readonly UndertaleInput.ButtonState[] buttonStates =
        new UndertaleInput.ButtonState[ButtonCount];
    private readonly int[] stateFrame = new int[ButtonCount];
    private static Sprite buttonSprite;
    private EventSystem persistentEventSystem;
    private bool storageDirectoriesCreated;
    private bool storagePermissionsRequested;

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
        if (instance != null || !Application.isMobilePlatform)
            return;

        GameObject overlay = new GameObject("Touch Input Overlay");
        instance = overlay.AddComponent<TouchInputOverlay>();
        DontDestroyOnLoad(overlay);
    }

    private void Awake() {
        if (instance != null && instance != this) {
            Destroy(gameObject);
            return;
        }

        instance = this;
        for (int i = 0; i < ButtonCount; i++)
            pointerIds[i] = new HashSet<int>();

        CreateCanvas();
        SceneManager.sceneLoaded += OnSceneLoaded;
        RequestStoragePermissions();
    }

    private void OnDestroy() {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this)
            instance = null;
    }

    private void Update() {
        for (int i = 0; i < ButtonCount; i++) {
            if (Time.frameCount <= stateFrame[i])
                continue;

            if (buttonStates[i] == UndertaleInput.ButtonState.PRESSED
             && pointerIds[i].Count > 0)
                buttonStates[i] = UndertaleInput.ButtonState.HELD;
            else if (buttonStates[i] == UndertaleInput.ButtonState.RELEASED
                  && pointerIds[i].Count == 0)
                buttonStates[i] = UndertaleInput.ButtonState.NONE;
        }

        InitializeStorageDirectories();
    }

    private void OnApplicationFocus(bool hasFocus) {
        if (hasFocus)
            InitializeStorageDirectories();
        else
            ReleaseAllButtons();
    }

    public static UndertaleInput.ButtonState GetButtonState(KeyCode key) {
        if (instance == null)
            return UndertaleInput.ButtonState.NONE;

        int index = ButtonIndex(key);
        return index < 0
            ? UndertaleInput.ButtonState.NONE
            : instance.buttonStates[index];
    }

    public static int Horizontal {
        get {
            if (instance == null)
                return 0;

            bool left = instance.pointerIds[(int)TouchButton.Left].Count > 0;
            bool right = instance.pointerIds[(int)TouchButton.Right].Count > 0;
            return left == right ? 0 : (left ? -1 : 1);
        }
    }

    public static int Vertical {
        get {
            if (instance == null)
                return 0;

            bool up = instance.pointerIds[(int)TouchButton.Up].Count > 0;
            bool down = instance.pointerIds[(int)TouchButton.Down].Count > 0;
            return up == down ? 0 : (up ? 1 : -1);
        }
    }

    private void CreateCanvas() {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 999;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        CreateButton(TouchButton.Up, "UP", false, new Vector2(225f, 410f));
        CreateButton(TouchButton.Down, "DOWN", false, new Vector2(225f, 70f));
        CreateButton(TouchButton.Left, "LEFT", false, new Vector2(55f, 240f));
        CreateButton(TouchButton.Right, "RIGHT", false, new Vector2(395f, 240f));
        CreateButton(TouchButton.Confirm, "Z", true, new Vector2(-360f, 90f));
        CreateButton(TouchButton.Cancel, "X", true, new Vector2(-170f, 90f));
    }

    private void CreateButton(TouchButton button, string label, bool rightAnchored, Vector2 position) {
        GameObject buttonObject = new GameObject(
            label + " Touch Button",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(EventTrigger));
        buttonObject.transform.SetParent(transform, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        Vector2 anchor = rightAnchored ? Vector2.right : Vector2.zero;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = new Vector2(170f, 170f);
        rect.anchoredPosition = position;

        Image image = buttonObject.GetComponent<Image>();
        if (buttonSprite == null)
            buttonSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
        image.sprite = buttonSprite;
        image.color = new Color(0.05f, 0.05f, 0.05f, 0.62f);

        Button uiButton = buttonObject.GetComponent<Button>();
        uiButton.targetGraphic = image;
        uiButton.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = uiButton.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 0.9f, 1f, 1f);
        colors.pressedColor = new Color(0.65f, 0.8f, 1f, 1f);
        uiButton.colors = colors;

        GameObject labelObject = new GameObject(label + " Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        labelObject.transform.SetParent(buttonObject.transform, false);
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        Text text = labelObject.GetComponent<Text>();
        text.text = label;
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = 28;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;

        EventTrigger trigger = buttonObject.GetComponent<EventTrigger>();
        AddPointerEvent(trigger, EventTriggerType.PointerDown, data => SetButton(button, data.pointerId, true));
        AddPointerEvent(trigger, EventTriggerType.PointerUp, data => SetButton(button, data.pointerId, false));
        AddPointerEvent(trigger, EventTriggerType.PointerExit, data => SetButton(button, data.pointerId, false));
    }

    private static void AddPointerEvent(EventTrigger trigger, EventTriggerType eventType, System.Action<PointerEventData> action) {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = eventType };
        entry.callback.AddListener(data => action((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    private void SetButton(TouchButton button, int pointerId, bool isPressed) {
        int index = (int)button;
        bool wasPressed = pointerIds[index].Count > 0;

        if (isPressed)
            pointerIds[index].Add(pointerId);
        else
            pointerIds[index].Remove(pointerId);

        bool pressedNow = pointerIds[index].Count > 0;
        if (wasPressed == pressedNow)
            return;

        buttonStates[index] = pressedNow
            ? UndertaleInput.ButtonState.PRESSED
            : UndertaleInput.ButtonState.RELEASED;
        stateFrame[index] = Time.frameCount;
    }

    private void ReleaseAllButtons() {
        for (int i = 0; i < ButtonCount; i++) {
            if (pointerIds[i].Count == 0)
                continue;
            pointerIds[i].Clear();
            buttonStates[i] = UndertaleInput.ButtonState.RELEASED;
            stateFrame[i] = Time.frameCount;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
        EventSystem[] eventSystems = FindObjectsOfType<EventSystem>();
        if (persistentEventSystem == null) {
            if (eventSystems.Length > 0)
                persistentEventSystem = eventSystems[0];
            else {
                GameObject eventSystemObject = new GameObject("Persistent Event System");
                persistentEventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            DontDestroyOnLoad(persistentEventSystem.gameObject);
            if (persistentEventSystem.GetComponent<StandaloneInputModule>() == null)
                persistentEventSystem.gameObject.AddComponent<StandaloneInputModule>();
        }

        foreach (EventSystem eventSystem in eventSystems)
            if (eventSystem != persistentEventSystem)
                Destroy(eventSystem.gameObject);

        EventSystem.current = persistentEventSystem;
    }

    private void RequestStoragePermissions() {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (Permission.HasUserAuthorizedPermission(Permission.ExternalStorageRead)
         && Permission.HasUserAuthorizedPermission(Permission.ExternalStorageWrite)) {
            InitializeStorageDirectories();
            return;
        }

        if (storagePermissionsRequested)
            return;

        storagePermissionsRequested = true;
        Permission.RequestUserPermission(Permission.ExternalStorageRead);
        Permission.RequestUserPermission(Permission.ExternalStorageWrite);
#else
        InitializeStorageDirectories();
#endif
    }

    private void InitializeStorageDirectories() {
        if (storageDirectoriesCreated)
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.ExternalStorageRead)
         || !Permission.HasUserAuthorizedPermission(Permission.ExternalStorageWrite))
            return;
#endif

        Directory.CreateDirectory(FileLoader.StorageRootPath);
        Directory.CreateDirectory(Path.Combine(FileLoader.StorageRootPath, "Mods"));
        storageDirectoriesCreated = true;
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
