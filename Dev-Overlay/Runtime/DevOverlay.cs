using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Systems.Dev {
/// <summary>
/// Runtime overlay that shows values pushed from any system. Toggle with F3.
/// Usage: DevOverlay.Set("Power", "Fuel", fuel);
/// Enter opens a command field while the overlay is visible. Commands are added with AddCommand.
/// In the command field, Up/Down browse history and Tab completes the command name. PageUp/PageDown scroll the values.
/// Only exists in the Editor and development builds; calls are no-ops otherwise.
/// </summary>
public partial class DevOverlay : MonoBehaviour {

    private const Key k_toggleKey = Key.F3;
    private const float k_width = 360f;
    private const int k_maxOutputLines = 10;
    private const string k_inputControlName = "DevOverlayInput";
    private const float k_scrollStep = 200f;

    [AutoStaticsCleanup]
    private static DevOverlay instance;

    private readonly SortedDictionary<string, SortedDictionary<string, string>> values = new();
    private readonly SortedDictionary<string, (string Usage, Func<string[], string> Run)> commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> output = new();
    private readonly List<string> history = new();
    private int historyIndex;
    private bool isVisible;
    private bool isTyping;
    private bool focusInput;
    private bool moveCursorToEnd;
    private string input = "";
    private Vector2 scrollPosition;

    /// <summary>True while the command field has focus. Gameplay input should be ignored then.</summary>
    public static bool IsTyping => instance != null && instance.isTyping;

    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void Set<T>(string category, string key, T value) {
        if (instance == null) return;

        if (!instance.values.TryGetValue(category, out SortedDictionary<string, string> entries)) {
            entries = new SortedDictionary<string, string>();
            instance.values[category] = entries;
        }

        entries[key] = value switch {
            float f => f.ToString("0.##"),
            double d => d.ToString("0.##"),
            null => "null",
            _ => value.ToString()
        };
    }

    /// <summary>Removes one value, or the whole category when key is null.</summary>
    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void Remove(string category, string key = null) {
        if (instance == null) return;

        if (key == null) {
            instance.values.Remove(category);
        } else if (instance.values.TryGetValue(category, out SortedDictionary<string, string> entries)) {
            entries.Remove(key);
        }
    }

    /// <summary>
    /// Adds a command. run gets the arguments after the name and returns the text to print, or null.
    /// Exceptions thrown by run are printed together with usage.
    /// </summary>
    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void AddCommand(string name, string usage, Func<string[], string> run) {
        if (instance == null) return;

        instance.commands[name] = (usage, run);
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEV_BUILD"), Conditional("LOCAL_DEVELOPMENT_BUILD")]
    public static void RemoveCommand(string name) {
        if (instance == null) return;

        instance.commands.Remove(name);
    }

#if UNITY_EDITOR || DEV_BUILD || LOCAL_DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateInstance() {
        GameObject go = new GameObject(nameof(DevOverlay));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DevOverlay>();
    }
#endif

    private void Awake() {
        commands["help"] = ("help", _ => string.Join("\n", GetUsages()));
        commands["clear"] = ("clear", _ => {
            output.Clear();
            return null;
        });
    }

    private void Update() {
        if (Keyboard.current != null && Keyboard.current[k_toggleKey].wasPressedThisFrame) {
            isVisible = !isVisible;
            isTyping = false;
        }
    }

    private void OnGUI() {
        if (!isVisible) return;

        // Key handling changes the layout, so it must happen before any GUILayout call and skip this event.
        if (HandleKey(Event.current)) {
            Event.current.Use();
            return;
        }

        GUILayout.BeginArea(new Rect(10f, 10f, k_width, Screen.height - 20f));
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("<b>Dev Overlay</b>  (F3, Enter: command, PgUp/PgDn: scroll)");

        // ExpandHeight(false) keeps the view at content height and only shrinks it when the screen runs out
        scrollPosition = GUILayout.BeginScrollView(scrollPosition, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.ExpandHeight(false));

        foreach (KeyValuePair<string, SortedDictionary<string, string>> category in values) {
            GUILayout.Space(4f);
            GUILayout.Label($"<b>{category.Key}</b>");

            foreach (KeyValuePair<string, string> entry in category.Value) {
                GUILayout.BeginHorizontal();
                GUILayout.Label("  " + entry.Key);
                GUILayout.FlexibleSpace();
                GUILayout.Label(entry.Value);
                GUILayout.EndHorizontal();
            }
        }

        GUILayout.EndScrollView();

        if (output.Count > 0 || isTyping) {
            GUILayout.Space(8f);
        }

        foreach (string line in output) {
            GUILayout.Label(line);
        }

        if (isTyping) {
            GUI.SetNextControlName(k_inputControlName);
            input = GUILayout.TextField(input);

            if (focusInput) {
                GUI.FocusControl(k_inputControlName);
                focusInput = false;
            }

            // IMGUI keeps the cursor where it was when the text is replaced from code
            if (moveCursorToEnd && GUIUtility.keyboardControl != 0) {
                TextEditor editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                editor.MoveTextEnd();
                moveCursorToEnd = false;
            }
        }

        GUILayout.EndVertical();
        GUILayout.EndArea();
    }

    private bool HandleKey(Event e) {
        if (e.type != EventType.KeyDown) return false;

        bool isEnter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;

        if (e.keyCode == KeyCode.PageUp || e.keyCode == KeyCode.PageDown) {
            float step = e.keyCode == KeyCode.PageUp ? -k_scrollStep : k_scrollStep;
            scrollPosition.y = Mathf.Max(0f, scrollPosition.y + step);
            return true;
        }

        if (!isTyping) {
            if (!isEnter) return false;

            isTyping = true;
            focusInput = true;
            historyIndex = history.Count;
            return true;
        }

        if (e.keyCode == KeyCode.Escape) {
            isTyping = false;
            input = "";
            return true;
        }

        if (e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow) {
            BrowseHistory(e.keyCode == KeyCode.UpArrow ? -1 : 1);
            return true;
        }

        // Tab arrives as a key event and then a '\t' character event. Both are eaten so the field never gets a tab.
        if (e.keyCode == KeyCode.Tab) {
            Autocomplete();
            return true;
        }

        if (e.character == '\t') return true;

        if (!isEnter) return false;

        Execute(input);
        input = "";
        focusInput = true;
        return true;
    }

    private void Execute(string line) {
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;

        if (history.Count == 0 || history[^1] != line) {
            history.Add(line);
        }
        historyIndex = history.Count;

        AddOutput("> " + line);

        if (!commands.TryGetValue(parts[0], out (string Usage, Func<string[], string> Run) command)) {
            AddOutput($"Unknown command '{parts[0]}'. Type help.");
            return;
        }

        try {
            string result = command.Run(parts[1..]);
            if (result != null) {
                AddOutput(result);
            }
        } catch (Exception exception) {
            AddOutput($"<color=red>{exception.Message}</color>  Usage: {command.Usage}");
        }
    }

    /// <summary>Moves through earlier commands. Going past the newest clears the field.</summary>
    private void BrowseHistory(int direction) {
        if (history.Count == 0) return;

        historyIndex = Mathf.Clamp(historyIndex + direction, 0, history.Count);
        input = historyIndex < history.Count ? history[historyIndex] : "";
        moveCursorToEnd = true;
    }

    /// <summary>Completes the command name when one command matches, otherwise lists the matches.</summary>
    private void Autocomplete() {
        if (input.Contains(' ')) return;

        string[] matches = commands.Keys.Where(name => name.StartsWith(input, StringComparison.OrdinalIgnoreCase)).ToArray();

        if (matches.Length == 1) {
            input = matches[0] + " ";
            moveCursorToEnd = true;
        } else if (matches.Length > 1) {
            AddOutput(string.Join("  ", matches));
        }
    }

    private void AddOutput(string line) {
        output.Add(line);

        while (output.Count > k_maxOutputLines) {
            output.RemoveAt(0);
        }
    }

    private IEnumerable<string> GetUsages() {
        foreach ((string Usage, Func<string[], string> Run) command in commands.Values) {
            yield return command.Usage;
        }
    }
}
}
