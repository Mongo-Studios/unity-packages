using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Systems.Dev {
/// <summary>The command field with its output, history and suggestions.</summary>
internal class DevConsole {

    private const int k_maxOutputLines = 100;
    private const int k_maxSuggestions = 10;
    private const float k_scrollStep = 100f;

    private readonly SortedDictionary<string, Command> commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> history = new();
    private readonly List<(string Value, string Label)> matches = new();
    private readonly ScrollView output;
    private readonly VisualElement suggestions;
    private readonly TextField field;
    private readonly StyleFontDefinition font;

    private int historyIndex;
    private int selectedMatch;
    private bool isCompleting;
    private string completionStart = "";

    public bool IsTyping { get; private set; }

    private readonly struct Command {
        public readonly string Usage;
        public readonly Func<string[], string> Run;
        public readonly Func<string[], IEnumerable<string>> Options;

        public Command(string usage, Func<string[], string> run, Func<string[], IEnumerable<string>> options) {
            Usage = usage;
            Run = run;
            Options = options;
        }
    }

    public DevConsole(VisualElement root, StyleFontDefinition font) {
        this.font = font;
        output = root.Q<ScrollView>("output");
        suggestions = root.Q("suggestions");
        field = root.Q<TextField>("input");

        // New lines have no size until the next layout, so scroll to them then
        output.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => output.verticalScroller.value = output.verticalScroller.highValue);

        field.style.unityFontDefinition = font;
        field.textSelection.selectAllOnFocus = false;
        field.textSelection.selectAllOnMouseUp = false;
        field.RegisterCallback<FocusInEvent>(_ => HandleFocusChanged(true));
        field.RegisterCallback<FocusOutEvent>(_ => HandleFocusChanged(false));
        field.RegisterCallback<KeyDownEvent>(HandleKeyDown, TrickleDown.TrickleDown);
        field.RegisterValueChangedCallback(e => RefreshSuggestions(e.newValue));

        // Arrows, Tab, Enter and Escape are handled as keys. As navigation they would move the focus out of the field
        field.RegisterCallback<NavigationMoveEvent>(IgnoreNavigation, TrickleDown.TrickleDown);
        field.RegisterCallback<NavigationSubmitEvent>(IgnoreNavigation, TrickleDown.TrickleDown);
        field.RegisterCallback<NavigationCancelEvent>(IgnoreNavigation, TrickleDown.TrickleDown);

        Add("help", "help", _ => string.Join("\n", commands.Values.Select(command => command.Usage)));
        Add("clear", "clear", _ => {
            ClearOutput();
            return null;
        });

        ClearOutput();
        RefreshSuggestions("");
    }

    public void Add(string name, string usage, Func<string[], string> run, Func<string[], IEnumerable<string>> options = null) {
        commands[name] = new Command(usage, run, options);
    }

    public void Remove(string name) {
        commands.Remove(name);
    }

    public void StartTyping() {
        historyIndex = history.Count;
        field.Focus();
    }

    public void StopTyping() {
        if (!IsTyping) return;

        SetInput("");
        (field.focusController?.focusedElement as VisualElement)?.Blur();
    }

    public void Scroll(int direction) {
        output.verticalScroller.value += direction * k_scrollStep;
    }

    public void Execute(string line) {
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;

        if (history.Count == 0 || history[^1] != line) {
            history.Add(line);
        }
        historyIndex = history.Count;

        AddOutput("> " + line, "output__line--command");

        if (!commands.TryGetValue(parts[0], out Command command)) {
            AddOutput($"Unknown command '{parts[0]}'. Type help.", "output__line--error");
            return;
        }

        try {
            string result = command.Run(parts[1..]);
            if (result != null) {
                AddOutput(result);
            }
        } catch (Exception exception) {
            AddOutput($"{exception.Message}  Usage: {command.Usage}", "output__line--error");
        }
    }

    private void HandleFocusChanged(bool isFocused) {
        IsTyping = isFocused;
    }

    private static void IgnoreNavigation(EventBase e) {
        e.StopImmediatePropagation();
        ((VisualElement)e.currentTarget).focusController?.IgnoreEvent(e);
    }

    private void HandleKeyDown(KeyDownEvent e) {
        // Enter and Tab arrive as a key event and then a character event. Both are eaten so the field never sees them
        bool isEaten = e.character is '\n' or '\r' or '\t' or '\u0019';

        switch (e.keyCode) {
            case KeyCode.Return or KeyCode.KeypadEnter:
                Execute(field.value);
                SetInput("");
                isEaten = true;
                break;
            case KeyCode.UpArrow:
                BrowseHistory(-1);
                isEaten = true;
                break;
            case KeyCode.DownArrow:
                BrowseHistory(1);
                isEaten = true;
                break;
            case KeyCode.Tab:
                Complete();
                isEaten = true;
                break;
            case KeyCode.Escape: // DevOverlay closes the field
                isEaten = true;
                break;
        }

        if (!isEaten) return;

        e.StopImmediatePropagation();
        field.focusController.IgnoreEvent(e);
    }

    /// <summary>Moves through earlier commands. Going past the newest clears the field.</summary>
    private void BrowseHistory(int direction) {
        if (history.Count == 0) return;

        historyIndex = Mathf.Clamp(historyIndex + direction, 0, history.Count);
        SetInput(historyIndex < history.Count ? history[historyIndex] : "");
    }

    /// <summary>Fills in the selected suggestion. Pressing Tab again goes on to the next one.</summary>
    private void Complete() {
        if (matches.Count == 0) return;

        if (isCompleting) {
            selectedMatch = (selectedMatch + 1) % matches.Count;
        }

        isCompleting = true;
        ReplaceText(completionStart + matches[selectedMatch].Value + " ");
        DrawSuggestions();
    }

    private void SetInput(string text) {
        ReplaceText(text);
        RefreshSuggestions(text);
    }

    private void ReplaceText(string text) {
        field.SetValueWithoutNotify(text);
        field.textSelection.SelectRange(text.Length, text.Length);
    }

    /// <summary>Finds what the last word can become: a command name, or one of the options for the argument.</summary>
    private void RefreshSuggestions(string text) {
        isCompleting = false;
        selectedMatch = 0;
        matches.Clear();

        completionStart = text[..(text.LastIndexOf(' ') + 1)];
        string word = text[completionStart.Length..];
        string[] parts = completionStart.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string hint = null;

        if (parts.Length == 0) {
            if (word.Length > 0) {
                matches.AddRange(commands.Where(command => command.Key.StartsWith(word, StringComparison.OrdinalIgnoreCase)).Select(command => (command.Key, command.Value.Usage)));
            }
        } else if (commands.TryGetValue(parts[0], out Command command)) {
            matches.AddRange(FindOptions(command, parts[1..], word).Select(option => (option, option)));
            hint = command.Usage;
        }

        DrawSuggestions(hint);
    }

    /// <summary>The options that contain the word, with the ones that start with it first.</summary>
    private static IEnumerable<string> FindOptions(Command command, string[] args, string word) {
        IEnumerable<string> options = null;

        try {
            options = command.Options?.Invoke(args)?.ToArray();
        } catch (Exception exception) {
            Debug.LogException(exception); // A broken list must not stop the typing
        }

        // Arguments are split at spaces, so an option with a space could never be passed on
        return (options ?? GetUsageOptions(command.Usage, args.Length))
            .Where(option => !string.IsNullOrEmpty(option) && !option.Contains(' ') && option.Contains(word, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(option => option.StartsWith(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Reads the options from the usage: "a|b" in "name &lt;a|b&gt;", or a plain word as in "layout reset".</summary>
    private static string[] GetUsageOptions(string usage, int index) {
        string[] parameters = usage.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1..];
        if (index >= parameters.Length) return Array.Empty<string>();

        string parameter = parameters[index];
        string options = parameter.Trim('<', '>', '[', ']');
        bool isPlaceholder = options != parameter && !options.Contains('|');
        return isPlaceholder ? Array.Empty<string>() : options.Split('|');
    }

    /// <summary>Shows the page of matches with the selected one, or the hint when nothing matches.</summary>
    private void DrawSuggestions(string hint = null) {
        suggestions.Clear();
        suggestions.EnableInClassList("suggestions--empty", matches.Count == 0 && hint == null);

        if (matches.Count == 0) {
            if (hint != null) {
                AddSuggestion(hint, false);
            }
            return;
        }

        int first = selectedMatch / k_maxSuggestions * k_maxSuggestions;
        int end = Mathf.Min(first + k_maxSuggestions, matches.Count);
        for (int i = first; i < end; i++) {
            AddSuggestion(matches[i].Label, i == selectedMatch);
        }

        int hiddenCount = matches.Count - (end - first);
        if (hiddenCount > 0) {
            AddSuggestion("+" + hiddenCount, false);
        }
    }

    private void AddSuggestion(string text, bool isSelected) {
        Label suggestion = new Label(text) { enableRichText = false };
        suggestion.AddToClassList("suggestion");
        suggestion.EnableInClassList("suggestion--selected", isSelected);
        suggestions.Add(suggestion);
    }

    private void AddOutput(string text, string className = null) {
        Label line = new Label(text);
        line.AddToClassList("output__line");
        line.AddToClassList(className);
        line.style.unityFontDefinition = font;
        output.Add(line);

        while (output.childCount > k_maxOutputLines) {
            output.RemoveAt(0);
        }

        output.RemoveFromClassList("output--empty");
    }

    private void ClearOutput() {
        output.Clear();
        output.AddToClassList("output--empty");
    }
}
}
