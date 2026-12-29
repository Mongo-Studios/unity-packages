using UnityEngine;
using UnityEngine.UIElements;

namespace Systems.Dev {
/// <summary>Small line icon drawn in the element's text color, so the package needs no images.</summary>
[UxmlElement]
internal partial class DevIcon : VisualElement {

    private const float k_lineWidth = 1.5f;

    [UxmlAttribute] public EDevIconShape Shape { get; set; }

    public DevIcon() {
        generateVisualContent += Draw;
    }

    private void Draw(MeshGenerationContext context) {
        Painter2D painter = context.painter2D;
        painter.strokeColor = resolvedStyle.color;
        painter.lineWidth = k_lineWidth;
        painter.lineCap = LineCap.Round;
        painter.lineJoin = LineJoin.Round;
        painter.BeginPath();

        switch (Shape) {
            case EDevIconShape.Chevron:
                painter.MoveTo(GetPoint(0.25f, 0.38f));
                painter.LineTo(GetPoint(0.5f, 0.63f));
                painter.LineTo(GetPoint(0.75f, 0.38f));
                break;
            case EDevIconShape.Pin:
                painter.MoveTo(GetPoint(0.28f, 0.12f));
                painter.LineTo(GetPoint(0.72f, 0.12f));
                painter.MoveTo(GetPoint(0.38f, 0.12f));
                painter.LineTo(GetPoint(0.38f, 0.42f));
                painter.LineTo(GetPoint(0.22f, 0.62f));
                painter.LineTo(GetPoint(0.78f, 0.62f));
                painter.LineTo(GetPoint(0.62f, 0.42f));
                painter.LineTo(GetPoint(0.62f, 0.12f));
                painter.MoveTo(GetPoint(0.5f, 0.62f));
                painter.LineTo(GetPoint(0.5f, 0.92f));
                break;
            case EDevIconShape.Close:
                painter.MoveTo(GetPoint(0.25f, 0.25f));
                painter.LineTo(GetPoint(0.75f, 0.75f));
                painter.MoveTo(GetPoint(0.75f, 0.25f));
                painter.LineTo(GetPoint(0.25f, 0.75f));
                break;
        }

        painter.Stroke();
    }

    private Vector2 GetPoint(float x, float y) {
        return new Vector2(contentRect.width * x, contentRect.height * y);
    }
}

internal enum EDevIconShape {
    Chevron,
    Pin,
    Close
}
}
