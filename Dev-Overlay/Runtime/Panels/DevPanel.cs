using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Systems.Dev {
/// <summary>One category: its values, its dropdowns, its command buttons, and whether it is pinned, collapsed or hidden.</summary>
internal class DevPanel : VisualElement {

    private const string k_panelClass = "panel";
    private const string k_emptyClass = "panel--empty";
    private const string k_noValuesClass = "panel--no-values";
    private const string k_noDropdownsClass = "panel--no-dropdowns";
    private const string k_noButtonsClass = "panel--no-buttons";
    private const string k_openDropdownClass = "dropdown--open";
    private const string k_pinnedClass = "panel--pinned";
    private const string k_collapsedClass = "panel--collapsed";
    private const string k_hiddenClass = "panel--hidden";

    private readonly SortedList<string, Label> values = new(StringComparer.Ordinal);
    private readonly SortedList<string, VisualElement> dropdowns = new(StringComparer.Ordinal);
    private readonly SortedList<string, Button> buttons = new(StringComparer.OrdinalIgnoreCase);
    private readonly ScrollView valueContainer;
    private readonly VisualElement dropdownContainer;
    private readonly VisualElement buttonContainer;
    private readonly StyleFontDefinition valueFont;

    public event Action OnStateChanged;

    public string Category { get; }
    public VisualElement Header { get; }
    public bool IsPinned => ClassListContains(k_pinnedClass);
    public bool IsCollapsed => ClassListContains(k_collapsedClass);
    public bool IsHidden => ClassListContains(k_hiddenClass);

    public DevPanel(string category, VisualTreeAsset template, StyleFontDefinition valueFont) {
        Category = category;
        this.valueFont = valueFont;

        template.CloneTree(this);
        AddToClassList(k_panelClass);

        Header = this.Q("header");
        valueContainer = this.Q<ScrollView>("values");
        dropdownContainer = this.Q("dropdowns");
        buttonContainer = this.Q("buttons");
        this.Q<Label>("title").text = category;
        this.Q("pin").AddManipulator(new Clickable(() => SetState(!IsPinned, IsCollapsed, IsHidden)));
        this.Q("hide").AddManipulator(new Clickable(() => SetState(IsPinned, IsCollapsed, true)));

        RefreshContentClasses();
    }

    public void SetState(bool isPinned, bool isCollapsed, bool isHidden) {
        EnableInClassList(k_pinnedClass, isPinned);
        EnableInClassList(k_collapsedClass, isCollapsed);
        EnableInClassList(k_hiddenClass, isHidden);
        OnStateChanged?.Invoke();
    }

    public void ToggleCollapsed() {
        SetState(IsPinned, !IsCollapsed, IsHidden);
    }

    public void Show() {
        SetState(IsPinned, IsCollapsed, false);
    }

    public void SetValue(string key, string text) {
        if (!values.TryGetValue(key, out Label value)) {
            value = AddRow(key);
        }

        value.text = text;
    }

    public void RemoveValue(string key) {
        if (!values.TryGetValue(key, out Label value)) return;

        value.parent.RemoveFromHierarchy();
        values.Remove(key);
        RefreshContentClasses();
    }

    public void ClearValues() {
        values.Clear();
        valueContainer.Clear();
        RefreshContentClasses();
    }

    public void AddButton(string text, Action onClick) {
        RemoveButton(text);

        // Not focusable, or Enter would press the last clicked button instead of opening the command field
        Button button = new Button(onClick) { text = text, focusable = false };
        button.AddToClassList("button");
        buttons.Add(text, button);
        buttonContainer.Insert(buttons.IndexOfKey(text), button);
        RefreshContentClasses();
    }

    public void RemoveButton(string text) {
        if (!buttons.TryGetValue(text, out Button button)) return;

        button.RemoveFromHierarchy();
        buttons.Remove(text);
        RefreshContentClasses();
    }

    /// <summary>
    /// The list opens inside the panel. The popup of a DropdownField is placed outside the overlay, so it would miss the overlay's styles,
    /// stay open when the overlay is hidden, and take the keyboard focus.
    /// </summary>
    public void AddDropdown(string name, IEnumerable<string> choices, Action<int> onSelect) {
        VisualElement dropdown = new VisualElement();
        dropdown.AddToClassList("dropdown");

        Label label = new Label(name);
        label.AddToClassList("dropdown__name");
        dropdown.Add(label);

        Button field = new Button(() => dropdown.ToggleInClassList(k_openDropdownClass)) { focusable = false };
        field.AddToClassList("button");
        field.AddToClassList("dropdown__field");
        field.Add(new Label("Select\u2026") { pickingMode = PickingMode.Ignore });
        DevIcon icon = new DevIcon { Shape = EDevIconShape.Chevron, pickingMode = PickingMode.Ignore };
        icon.AddToClassList("icon");
        field.Add(icon);
        dropdown.Add(field);

        ScrollView list = new ScrollView();
        list.AddToClassList("dropdown__choices");
        dropdown.Add(list);

        foreach (string choice in choices) {
            int index = list.childCount;
            Button button = new Button(() => {
                dropdown.RemoveFromClassList(k_openDropdownClass);
                onSelect(index);
            }) { text = choice, focusable = false };
            button.AddToClassList("button");
            button.AddToClassList("dropdown__choice");
            list.Add(button);
        }

        if (dropdowns.TryGetValue(name, out VisualElement old)) {
            old.RemoveFromHierarchy();
            dropdowns.Remove(name);
        }

        dropdowns.Add(name, dropdown);
        dropdownContainer.Insert(dropdowns.IndexOfKey(name), dropdown);
        RefreshContentClasses();
    }

    private Label AddRow(string key) {
        VisualElement row = new VisualElement();
        row.AddToClassList("row");

        Label name = new Label(key);
        name.AddToClassList("row__name");
        row.Add(name);

        Label value = new Label();
        value.AddToClassList("row__value");
        value.style.unityFontDefinition = valueFont;
        row.Add(value);

        values.Add(key, value);
        valueContainer.Insert(values.IndexOfKey(key), row);
        RefreshContentClasses();
        return value;
    }

    private void RefreshContentClasses() {
        EnableInClassList(k_noValuesClass, values.Count == 0);
        EnableInClassList(k_noDropdownsClass, dropdowns.Count == 0);
        EnableInClassList(k_noButtonsClass, buttons.Count == 0);
        EnableInClassList(k_emptyClass, values.Count == 0 && dropdowns.Count == 0 && buttons.Count == 0);
    }
}
}
