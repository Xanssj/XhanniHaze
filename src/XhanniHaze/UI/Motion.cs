namespace XhanniHaze.UI;

/// <summary>
/// Curvas y tiempos de movimiento de Xhanni Haze.
/// Todas las transiciones usan la curva estándar cubic-bezier(0.25, 0.1, 0.25, 1.0).
/// </summary>
internal static class Motion
{
    public const int PanelOpenMs = 220;
    public const int PanelCloseMs = 160;
    public const int StaggerPerItemMs = 15;
    public const int StaggerMaxTotalMs = 150;
    public const int LogoHoverMs = 150;
    public const int SearchExpandMs = 250;
    public const int IconHoverMs = 120;
    public const int SiriPulseMs = 250;

    /// <summary>Evalúa la curva estándar cubic-bezier(0.25, 0.1, 0.25, 1.0) para t en [0, 1].</summary>
    internal static double EaseStandard(double t) => CubicBezier(0.25, 0.1, 0.25, 1.0, t);

    /// <summary>
    /// Evaluador puro de curva cúbica de Bézier para temporización CSS/UI.
    /// Encuentra el parámetro u tal que B_x(u) = t mediante Newton-Raphson con respaldo de bisección,
    /// y devuelve B_y(u).
    /// </summary>
    internal static double CubicBezier(double x1, double y1, double x2, double y2, double t)
    {
        if (t <= 0.0) return 0.0;
        if (t >= 1.0) return 1.0;

        double u = SolveCurveX(x1, x2, t);
        return SampleCurve(y1, y2, u);
    }

    /// <summary>
    /// Retraso escalonado en ms para el elemento en la posición <paramref name="index"/>:
    /// 15 ms por icono, con un tope máximo de 150 ms en total.
    /// </summary>
    internal static double StaggerDelayMs(int index)
    {
        if (index <= 0) return 0.0;
        return Math.Min(index * (double)StaggerPerItemMs, StaggerMaxTotalMs);
    }

    private static double SampleCurve(double p1, double p2, double u)
    {
        // B(u) = 3*(1-u)^2*u*p1 + 3*(1-u)*u^2*p2 + u^3
        double ax = 3.0 * p1 - 3.0 * p2 + 1.0;
        double bx = 3.0 * p2 - 6.0 * p1;
        double cx = 3.0 * p1;
        return ((ax * u + bx) * u + cx) * u;
    }

    private static double SampleCurveDerivative(double p1, double p2, double u)
    {
        double ax = 3.0 * p1 - 3.0 * p2 + 1.0;
        double bx = 3.0 * p2 - 6.0 * p1;
        double cx = 3.0 * p1;
        return (3.0 * ax * u + 2.0 * bx) * u + cx;
    }

    private static double SolveCurveX(double x1, double x2, double targetX)
    {
        const double epsilon = 1e-6;
        double u = targetX;

        // Newton-Raphson rápido (converge en 3-5 pasos para curvas suaves)
        for (int i = 0; i < 8; i++)
        {
            double x = SampleCurve(x1, x2, u) - targetX;
            if (Math.Abs(x) < epsilon) return u;

            double d = SampleCurveDerivative(x1, x2, u);
            if (Math.Abs(d) < 1e-6) break;

            double next = u - x / d;
            if (next < 0.0 || next > 1.0) break;
            u = next;
        }

        // Bisección garantizada en [0, 1]
        double lo = 0.0;
        double hi = 1.0;
        u = targetX;
        for (int i = 0; i < 24; i++)
        {
            double x = SampleCurve(x1, x2, u);
            if (Math.Abs(x - targetX) < epsilon) return u;
            if (targetX > x) lo = u;
            else hi = u;
            u = (lo + hi) * 0.5;
        }

        return u;
    }
}
