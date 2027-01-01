using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Systems.Dev {
/// <summary>
/// Runtime overlay that shows values pushed from any system. Each category gets its own panel. Toggle with F3.
/// Usage: DevOverlay.Set("Power", "Fuel", fuel);
/// F4 frees the mouse, so panels can be dragged, pinned, collapsed and hidden, and command buttons can be clicked.
/// Enter opens the command field while the overlay is visible. Commands are added with AddCommand.
/// Only exists in the Editor and development builds; calls are no-ops otherwise.
/// </summary>
public partial class DevOverlay : MonoBehaviour {

    private const Key k_toggleKey = Key.F3;
    private const Key k_mouseKey = Key.F4;
    private const string k_resourceFolder = "DevOverlay/";
    private const float k_referenceHeight = 1080f;
    private const int k_fontSize = 32;

    [AutoStaticsCleanup]
    private static DevOverlay instance;

    private PanelSettings panelSettings;
    private InputGate root;
    private DevDock dock;
    private DevConsole console;
    private Label hint;
    private VisualElement hiddenPanels;
    private bool isVisible;
    private bool isMouseMode;
    private CursorLockMode gameCursorLock;
    private bool isGameCursorVisible;

    /// <summary>True while the command field has focus or the overlay has the mouse. Gameplay input should be ignored then.</summary>
    public static bool IsTyping => instance != null && (instance.console.IsTyping || instance.isMouseMode);

    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void Set<T>(string category, string key, T value) {
        if (instance == null) return;

        instance.dock.GetOrAdd(category).SetValue(key, value switch {
            float f => f.ToString("0.##"),
            double d => d.ToString("0.##"),
            null => "null",
            _ => value.ToString()
        });
    }

    /// <summary>Removes one value, or all values in the category when key is null.</summary>
    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void Remove(string category, string key = null) {
        if (instance == null || !instance.dock.TryGet(category, out DevPanel panel)) return;

        if (key == null) {
            panel.ClearValues();
        } else {
            panel.RemoveValue(key);
        }
    }

    /// <summary>
    /// Adds a command. run gets the arguments after the name and returns the text to print, or null.
    /// Exceptions thrown by run are printed together with usage.
    /// With a category, a command without arguments (usage is just the name) also gets a button in that category's panel.
    /// Tab completes arguments from the lists in usage, as in "phase &lt;peak|relax&gt;". For lists that change, options gets the arguments
    /// before the one being typed and returns the choices, or null when there are none.
    /// </summary>
    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void AddCommand(string name, string usage, Func<string[], string> run, string category = null, Func<string[], IEnumerable<string>> options = null) {
        if (instance == null) return;

        instance.console.Add(name, usage, run, options);
        instance.dock.RemoveButton(name);

        if (category != null && usage.Trim() == name) {
            instance.dock.GetOrAdd(category).AddButton(name, () => instance.console.Execute(name));
        }
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void RemoveCommand(string name) {
        if (instance == null) return;

        instance.console.Remove(name);
        instance.dock.RemoveButton(name);
    }

    /// <summary>
    /// Adds a dropdown to the category's panel. onSelect gets the index of the choice as soon as it is clicked.
    /// Nothing stays selected, so the same choice can be clicked again. A dropdown with the same name in the category is replaced.
    /// </summary>
    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void AddDropdown(string category, string name, IEnumerable<string> choices, Action<int> onSelect) {
        if (instance == null) return;

        instance.dock.GetOrAdd(category).AddDropdown(name, choices, onSelect);
    }

#if UNITY_EDITOR || DEV_BUILD || LOCAL_DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateInstance() {
        GameObject go = new GameObject(nameof(DevOverlay));
        DontDestroyOnLoad(go);
        DevOverlay overlay = go.AddComponent<DevOverlay>();
        overlay.Initialize();
        instance = overlay;
    }
#endif

    private void Initialize() {
        // A copy, so changing the scale does not change the asset
        panelSettings = Instantiate(Resources.Load<PanelSettings>(k_resourceFolder + "DevOverlayPanelSettings"));

        UIDocument document = gameObject.AddComponent<UIDocument>();
        document.panelSettings = panelSettings;
        document.visualTreeAsset = Resources.Load<VisualTreeAsset>(k_resourceFolder + "DevOverlay");

        root = document.rootVisualElement.Q<InputGate>("overlay");
        hint = root.Q<Label>("hint");
        hiddenPanels = root.Q("hiddenPanels");

        StyleFontDefinition monospaceFont = LoadMonospaceFont();
        console = new DevConsole(root, monospaceFont);
        dock = new DevDock(root, Resources.Load<VisualTreeAsset>(k_resourceFolder + "DevPanel"), monospaceFont);
        dock.OnLayoutChanged += RefreshHiddenPanels;

        console.Add("layout", "layout reset", args => {
            if (args.Length != 1 || args[0] != "reset") throw new ArgumentException("Expected reset.");

            dock.Reset();
            return "Layout is reset.";
        });

        RefreshHiddenPanels();
        SetVisible(false);
    }

    private void OnDestroy() {
        Destroy(panelSettings);
    }

    // Late, so IsTyping stays true for the rest of the frame when Escape is pressed and the game does not react to the same key
    private void LateUpdate() {
        panelSettings.scale = Mathf.Max(1f, Screen.height / k_referenceHeight);

        if (Keyboard.current != null) {
            HandleKeys(Keyboard.current);
        }

        if (isMouseMode) {
            KeepCursorFree();
        }
    }

    private void HandleKeys(Keyboard keyboard) {
        if (keyboard[k_toggleKey].wasPressedThisFrame) {
            SetVisible(!isVisible);
        } else if (keyboard[k_mouseKey].wasPressedThisFrame) {
            if (!isVisible) {
                SetVisible(true);
            }
            SetMouseMode(!isMouseMode);
        }

        if (!isVisible) return;

        if (keyboard.escapeKey.wasPressedThisFrame) {
            if (console.IsTyping) {
                console.StopTyping();
            } else {
                SetMouseMode(false);
            }
        } else if (!console.IsTyping && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) {
            console.StartTyping();
        }

        if (keyboard.pageUpKey.wasPressedThisFrame) {
            console.Scroll(-1);
        } else if (keyboard.pageDownKey.wasPressedThisFrame) {
            console.Scroll(1);
        }
    }

    private void SetVisible(bool isVisible) {
        this.isVisible = isVisible;
        root.EnableInClassList("overlay--closed", !isVisible);

        if (!isVisible) {
            console.StopTyping();
            SetMouseMode(false);
        }
    }

    private void SetMouseMode(bool isMouseMode) {
        root.IsOpen = isMouseMode;
        root.EnableInClassList("overlay--mouse", isMouseMode);
        hint.text = isMouseMode ? "F4: lock mouse" : "F3: hide \u00b7 F4: use mouse";

        if (this.isMouseMode == isMouseMode) return;

        this.isMouseMode = isMouseMode;
        if (isMouseMode) {
            gameCursorLock = Cursor.lockState;
            isGameCursorVisible = Cursor.visible;
        } else {
            Cursor.lockState = gameCursorLock;
            Cursor.visible = isGameCursorVisible;
        }
    }

    /// <summary>The game may lock the cursor while the overlay has it. That lock is kept for when the mouse is given back.</summary>
    private void KeepCursorFree() {
        if (Cursor.lockState != CursorLockMode.None) {
            gameCursorLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
        }

        Cursor.visible = true;
    }

    /// <summary>Lists the hidden panels next to the command field, where a click brings them back.</summary>
    private void RefreshHiddenPanels() {
        hiddenPanels.Clear();

        foreach (DevPanel panel in dock.HiddenPanels) {
            Button button = new Button(panel.Show) { text = "+ " + panel.Category, focusable = false };
            button.AddToClassList("button");
            hiddenPanels.Add(button);
        }
    }

    /// <summary>A font from the system, so the package does not have to ship one. Falls back to the theme's font.</summary>
    private static StyleFontDefinition LoadMonospaceFont() {
        foreach (string family in new[] { "Consolas", "Menlo", "DejaVu Sans Mono" }) {
            FontAsset font = FontAsset.CreateFontAsset(family, "Regular", k_fontSize);
            if (font != null) return new StyleFontDefinition(font);
        }

        return new StyleFontDefinition(StyleKeyword.Null);
    }
}
}
