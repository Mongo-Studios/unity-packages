using UnityEngine;
using UnityEngine.UIElements;

namespace Systems.Dev {
/// <summary>
/// Lets the pointer reach its children only while it is open, so the overlay never takes clicks from the game's own UI.
/// Needs overflow: hidden, since the panel only skips the children of an element that clips.
/// </summary>
[UxmlElement]
internal partial class InputGate : VisualElement {

    public bool IsOpen { get; set; }

    public override bool ContainsPoint(Vector2 localPoint) {
        return IsOpen && base.ContainsPoint(localPoint);
    }
}
}
