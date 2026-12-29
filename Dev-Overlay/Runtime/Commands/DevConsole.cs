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

    private readonly SortedDictionary<string, (string Usage, Func<string[], string> Run)> commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> history = new();
    private readonly List<string> matches = new();
    private readonly ScrollView output;
    private readonly VisualElement suggestions;
    private readonly TextField field;
    private readonly StyleFontDefinition font;

    private int historyIndex;
    private int selectedMatch;
    private bool isCompleting;

    public bool IsTyping { get; private set; }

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

    public void Add(string name, string usage, Func<string[], string> run) {
        commands[name] = (usage, run);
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

        if (!commands.TryGetValue(parts[0], out (string Usage, Func<string[], string> Run) command)) {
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
        if (matches.Count == 0 || field.value.Contains(' ') && !isCompleting) return;

        if (isCompleting) {
            selectedMatch = (selectedMatch + 1) % matches.Count;
        }

        isCompleting = true;
        ReplaceText(matches[selectedMatch] + " ");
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

    /// <summary>Finds the commands that start with the text, or the command itself once its arguments are being typed.</summary>
    private void RefreshSuggestions(string text) {
        isCompleting = false;
        selectedMatch = 0;
        matches.Clear();

        int nameLength = text.IndexOf(' ');
        if (nameLength >= 0) {
            matches.AddRange(commands.Keys.Where(name => name.Equals(text[..nameLength], StringComparison.OrdinalIgnoreCase)));
        } else if (text.Length > 0) {
            matches.AddRange(commands.Keys.Where(name => name.StartsWith(text, StringComparison.OrdinalIgnoreCase)).Take(k_maxSuggestions));
        }

        DrawSuggestions();
    }

    private void DrawSuggestions() {
        suggestions.Clear();
        suggestions.EnableInClassList("suggestions--empty", matches.Count == 0);

        for (int i = 0; i < matches.Count; i++) {
            Label suggestion = new Label(commands[matches[i]].Usage) { enableRichText = false };
            suggestion.AddToClassList("suggestion");
            suggestion.EnableInClassList("suggestion--selected", i == selectedMatch);
            suggestions.Add(suggestion);
        }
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
