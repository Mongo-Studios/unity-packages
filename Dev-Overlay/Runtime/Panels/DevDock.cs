using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Systems.Dev {
/// <summary>
/// Places the panels. The left, right and bottom zones each hold a row of columns, and a column holds a stack of panels.
/// Panels stay in their column when they are empty or hidden, so the element tree is the layout and a category that comes back returns to its place.
/// </summary>
internal class DevDock {

    private const string k_layoutKey = "DevOverlay.Layout";
    private const int k_rightZone = 1;
    private const int k_bottomZone = 2;
    private const int k_sideZoneCount = 2;
    private const int k_autoColumnSize = 4;
    private const float k_dragThreshold = 5f;
    private const float k_columnEdge = 0.2f;
    private const float k_bottomZoneTop = 0.66f;
    private const float k_bottomZoneSide = 0.25f;
    private const float k_markerSize = 3f;

    private readonly Dictionary<string, DevPanel> panels = new(StringComparer.Ordinal);
    private readonly VisualTreeAsset panelTemplate;
    private readonly StyleFontDefinition valueFont;
    private readonly VisualElement dock;
    private readonly VisualElement[] zones;
    private readonly VisualElement marker;
    private readonly Label dragLabel;

    private Vector2 dragStart;
    private bool isDragging;
    private bool isRestoring;
    private DropTarget? dropTarget;

    /// <summary>A panel was moved, pinned, collapsed, hidden or shown.</summary>
    public event Action OnLayoutChanged;

    public IEnumerable<DevPanel> HiddenPanels => panels.Values.Where(panel => panel.IsHidden);

    /// <summary>Column is null when the panel gets a new column. Index is then the place in the zone, otherwise the place in the column.</summary>
    internal readonly struct DropTarget {
        public readonly VisualElement Zone;
        public readonly VisualElement Column;
        public readonly int Index;
        public readonly Rect Marker;

        public DropTarget(VisualElement zone, VisualElement column, int index, Rect marker) {
            Zone = zone;
            Column = column;
            Index = index;
            Marker = marker;
        }
    }

    public DevDock(VisualElement root, VisualTreeAsset panelTemplate, StyleFontDefinition valueFont) {
        this.panelTemplate = panelTemplate;
        this.valueFont = valueFont;

        dock = root.Q("dock");
        zones = new[] { root.Q("left"), root.Q("right"), root.Q("bottom") };
        marker = root.Q("dropMarker");
        dragLabel = root.Q<Label>("dragLabel");

        Load();
    }

    public DevPanel GetOrAdd(string category) {
        if (panels.TryGetValue(category, out DevPanel panel)) return panel;

        panel = CreatePanel(category);
        FindFreeColumn().Add(panel);
        return panel;
    }

    public bool TryGet(string category, out DevPanel panel) {
        return panels.TryGetValue(category, out panel);
    }

    public void RemoveButton(string text) {
        foreach (DevPanel panel in panels.Values) {
            panel.RemoveButton(text);
        }
    }

    /// <summary>Places every panel as if it was new, and shows the hidden ones.</summary>
    public void Reset() {
        foreach (VisualElement zone in zones) {
            zone.Clear();
        }

        foreach (DevPanel panel in panels.Values.OrderBy(panel => panel.Category, StringComparer.Ordinal)) {
            FindFreeColumn().Add(panel);
            panel.SetState(false, false, false);
        }
    }

    internal void Move(DevPanel panel, DropTarget target) {
        VisualElement column = target.Column;
        int index = target.Index;

        if (column == null) {
            column = AddColumn(target.Zone, index);
            index = 0;
        } else if (panel.parent == column && column.IndexOf(panel) < index) {
            index--; // Taking the panel out moves the ones below it up
        }

        VisualElement oldColumn = panel.parent;
        panel.RemoveFromHierarchy();
        column.Insert(index, panel);

        if (oldColumn.childCount == 0) {
            oldColumn.RemoveFromHierarchy();
        }

        HandleLayoutChanged();
    }

    /// <summary>Where a panel lands when it is dropped at position, or null when it is still over its own place.</summary>
    internal DropTarget? FindDropTarget(DevPanel dragged, Vector2 position) {
        if (dragged.worldBound.Contains(position)) return null;

        foreach (DevPanel panel in panels.Values) {
            if (panel == dragged || panel.resolvedStyle.display == DisplayStyle.None) continue;
            if (!panel.worldBound.Contains(position)) continue;

            return FindDropTargetAtPanel(panel, position);
        }

        VisualElement zone = GetZone(position);
        foreach (VisualElement column in zone.Children()) {
            Rect bounds = column.worldBound;
            if (position.x < bounds.xMin || position.x > bounds.xMax || bounds.height <= 0f) continue;

            bool isBelow = position.y > bounds.center.y;
            return new DropTarget(zone, column, isBelow ? column.childCount : 0, GetRowMarker(bounds, isBelow));
        }

        int index = zone.Children().Count(column => column.worldBound.center.x < position.x);
        return new DropTarget(zone, null, index, GetAreaMarker(zone, dragged.worldBound.size, index));
    }

    private static DropTarget FindDropTargetAtPanel(DevPanel panel, Vector2 position) {
        VisualElement column = panel.parent;
        VisualElement zone = column.parent;
        Rect bounds = panel.worldBound;
        float x = Mathf.InverseLerp(bounds.xMin, bounds.xMax, position.x);

        if (x < k_columnEdge || x > 1f - k_columnEdge) {
            bool isAfter = x > 0.5f;
            Rect columnBounds = column.worldBound;
            float markerX = (isAfter ? columnBounds.xMax : columnBounds.xMin) - k_markerSize * 0.5f;
            Rect columnMarker = new Rect(markerX, columnBounds.y, k_markerSize, columnBounds.height);
            return new DropTarget(zone, null, zone.IndexOf(column) + (isAfter ? 1 : 0), columnMarker);
        }

        bool isBelow = position.y > bounds.center.y;
        return new DropTarget(zone, column, column.IndexOf(panel) + (isBelow ? 1 : 0), GetRowMarker(bounds, isBelow));
    }

    private static Rect GetRowMarker(Rect bounds, bool isBelow) {
        return new Rect(bounds.x, (isBelow ? bounds.yMax : bounds.yMin) - k_markerSize * 0.5f, bounds.width, k_markerSize);
    }

    /// <summary>The area a new column takes up when there is no panel under the pointer.</summary>
    private Rect GetAreaMarker(VisualElement zone, Vector2 size, int index) {
        Rect area = dock.worldBound;
        Rect zoneBounds = zone.worldBound;
        bool isFirst = index == 0;

        if (zone == zones[k_bottomZone]) {
            float bottomX = zoneBounds.height <= 0f ? area.center.x - size.x * 0.5f : isFirst ? GetContentStart(zone) - size.x : GetContentEnd(zone);
            return new Rect(bottomX, area.yMax - size.y, size.x, size.y);
        }

        bool isRight = zone == zones[k_rightZone];
        float x = isRight ? (isFirst ? zoneBounds.xMin - size.x : zoneBounds.xMax) : (isFirst ? area.xMin : zoneBounds.xMax);
        return new Rect(Mathf.Clamp(x, area.xMin, area.xMax - size.x), area.yMin, size.x, size.y);
    }

    // The bottom zone fills the whole width, so its columns tell where the content is
    private static float GetContentStart(VisualElement zone) {
        return zone.Children().Min(column => column.worldBound.xMin);
    }

    private static float GetContentEnd(VisualElement zone) {
        return zone.Children().Max(column => column.worldBound.xMax);
    }

    private VisualElement GetZone(Vector2 position) {
        Rect area = dock.worldBound;
        float x = Mathf.InverseLerp(area.xMin, area.xMax, position.x);
        float y = Mathf.InverseLerp(area.yMin, area.yMax, position.y);

        if (y > k_bottomZoneTop && x > k_bottomZoneSide && x < 1f - k_bottomZoneSide) return zones[k_bottomZone];

        return zones[x < 0.5f ? 0 : k_rightZone];
    }

    private DevPanel CreatePanel(string category) {
        DevPanel panel = new DevPanel(category, panelTemplate, valueFont);
        panel.OnStateChanged += HandlePanelStateChanged;
        AddDragging(panel);
        panels.Add(category, panel);
        return panel;
    }

    private static VisualElement AddColumn(VisualElement zone, int index) {
        VisualElement column = new VisualElement { pickingMode = PickingMode.Ignore };
        column.AddToClassList("column");
        zone.Insert(index, column);
        return column;
    }

    /// <summary>The first side column with room, taking left and right in turn from the screen edges and inwards.</summary>
    private VisualElement FindFreeColumn() {
        for (int i = 0; ; i++) {
            int zoneIndex = i % k_sideZoneCount;
            int depth = i / k_sideZoneCount;
            VisualElement zone = zones[zoneIndex];
            bool isRight = zoneIndex == k_rightZone;

            if (depth >= zone.childCount) return AddColumn(zone, isRight ? 0 : zone.childCount);

            VisualElement column = zone[isRight ? zone.childCount - 1 - depth : depth];
            if (column.childCount < k_autoColumnSize) return column;
        }
    }

    private void AddDragging(DevPanel panel) {
        VisualElement header = panel.Header;

        header.RegisterCallback<PointerDownEvent>(e => {
            if (e.button != 0) return;

            dragStart = e.position;
            header.CapturePointer(e.pointerId);
            e.StopPropagation();
        });

        header.RegisterCallback<PointerMoveEvent>(e => {
            if (!header.HasPointerCapture(e.pointerId)) return;

            Drag(panel, e.position);
        });

        header.RegisterCallback<PointerUpEvent>(e => {
            if (!header.HasPointerCapture(e.pointerId)) return;

            // Releasing the pointer ends the drag, so read the result first
            bool wasDragging = isDragging;
            DropTarget? target = dropTarget;
            header.ReleasePointer(e.pointerId);

            if (!wasDragging) {
                panel.ToggleCollapsed();
            } else if (target.HasValue) {
                Move(panel, target.Value);
            }
        });

        header.RegisterCallback<PointerCaptureOutEvent>(_ => StopDragging(panel));
    }

    private void Drag(DevPanel panel, Vector2 position) {
        if (!isDragging) {
            if (Vector2.Distance(dragStart, position) < k_dragThreshold) return;

            isDragging = true;
            panel.AddToClassList("panel--dragged");
            dragLabel.text = panel.Category;
            dragLabel.style.display = DisplayStyle.Flex;
        }

        dragLabel.style.left = position.x;
        dragLabel.style.top = position.y;

        dropTarget = FindDropTarget(panel, position);
        marker.style.display = dropTarget.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
        if (!dropTarget.HasValue) return;

        Rect rect = dropTarget.Value.Marker;
        marker.EnableInClassList("drop-marker--area", rect.width > k_markerSize && rect.height > k_markerSize);
        marker.style.left = rect.x;
        marker.style.top = rect.y;
        marker.style.width = rect.width;
        marker.style.height = rect.height;
    }

    private void StopDragging(DevPanel panel) {
        isDragging = false;
        dropTarget = null;
        panel.RemoveFromClassList("panel--dragged");
        dragLabel.style.display = DisplayStyle.None;
        marker.style.display = DisplayStyle.None;
    }

    private void HandlePanelStateChanged() {
        if (isRestoring) return;

        HandleLayoutChanged();
    }

    private void HandleLayoutChanged() {
        Save();
        OnLayoutChanged?.Invoke();
    }

    private void Save() {
        DevLayout layout = new DevLayout();

        for (int i = 0; i < zones.Length; i++) {
            foreach (VisualElement column in zones[i].Children()) {
                DevLayout.Column savedColumn = new DevLayout.Column { Zone = i };
                layout.Columns.Add(savedColumn);

                foreach (DevPanel panel in column.Children().Cast<DevPanel>()) {
                    savedColumn.Panels.Add(new DevLayout.Panel {
                        Category = panel.Category,
                        IsPinned = panel.IsPinned,
                        IsCollapsed = panel.IsCollapsed,
                        IsHidden = panel.IsHidden
                    });
                }
            }
        }

        PlayerPrefs.SetString(k_layoutKey, JsonUtility.ToJson(layout));
    }

    private void Load() {
        DevLayout layout = JsonUtility.FromJson<DevLayout>(PlayerPrefs.GetString(k_layoutKey, "{}"));

        isRestoring = true; // Restoring a panel's state would otherwise save the half-built layout
        foreach (DevLayout.Column savedColumn in layout.Columns) {
            VisualElement zone = zones[savedColumn.Zone];
            VisualElement column = AddColumn(zone, zone.childCount);

            foreach (DevLayout.Panel saved in savedColumn.Panels) {
                DevPanel panel = CreatePanel(saved.Category);
                column.Add(panel);
                panel.SetState(saved.IsPinned, saved.IsCollapsed, saved.IsHidden);
            }
        }
        isRestoring = false;
    }
}
}
