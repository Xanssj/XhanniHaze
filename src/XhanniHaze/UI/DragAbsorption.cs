using System.Drawing;

namespace XhanniHaze.UI;

/// <summary>
/// Resultado inmutable de evaluar la proximidad del panel arrastrado respecto a la barra superior.
/// </summary>
internal readonly record struct DragAbsorptionState(
    double Proximity,
    double PanelScale,
    double PanelOpacity,
    bool InDropZone);

/// <summary>
/// Cálculo puro de absorción magnética al arrastrar el panel hacia la barra Liquid Glass.
/// </summary>
internal static class DragAbsorption
{
    public const double AttractRadiusDip = 180.0;
    public const double DropRadiusDip = 95.0;
    public const double MinPanelScale = 0.55;
    public const double DropOpacityFactor = 0.78;

    public static DragAbsorptionState Evaluate(
        Point cursorOrPanelTop,
        Point targetCenter,
        Rectangle targetBounds,
        float dpiScale,
        bool animationsEnabled = true,
        bool highContrast = false)
    {
        double scale = float.IsFinite(dpiScale) ? Math.Clamp(dpiScale, 0.75f, 3.0f) : 1.0;
        double attractRadius = AttractRadiusDip * scale;
        double dropRadius = DropRadiusDip * scale;

        double dx = cursorOrPanelTop.X - targetCenter.X;
        double dy = cursorOrPanelTop.Y - targetCenter.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);

        bool insideBounds = !targetBounds.IsEmpty && targetBounds.Contains(cursorOrPanelTop);
        bool inDropZone = insideBounds || distance <= dropRadius;

        double proximity;
        if (insideBounds || distance <= 0.0)
        {
            proximity = 1.0;
        }
        else if (distance >= attractRadius)
        {
            proximity = 0.0;
        }
        else
        {
            proximity = Math.Clamp(1.0 - distance / attractRadius, 0.0, 1.0);
        }

        if (!animationsEnabled || highContrast)
        {
            return new DragAbsorptionState(proximity, 1.0, 1.0, inDropZone);
        }

        double panelScale = 1.0 - (1.0 - MinPanelScale) * Motion.EaseStandard(proximity);

        double panelOpacity;
        if (inDropZone)
        {
            panelOpacity = DropOpacityFactor;
        }
        else if (distance >= attractRadius)
        {
            panelOpacity = 1.0;
        }
        else
        {
            double opacityT = Math.Clamp((attractRadius - distance) / (attractRadius - dropRadius), 0.0, 1.0);
            panelOpacity = 1.0 - (1.0 - DropOpacityFactor) * Motion.EaseStandard(opacityT);
        }

        return new DragAbsorptionState(proximity, panelScale, panelOpacity, inDropZone);
    }
}
