using System.Drawing;
using System.Reflection;
using XhanniHaze.UI;
using Timer = System.Windows.Forms.Timer;

namespace XhanniHaze.Tests;

public sealed class DragAbsorptionTests
{
    private static readonly BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Point DefaultCenter = new(960, 16);
    private static readonly Rectangle DefaultBounds = new(880, 8, 160, 16);

    [Theory]
    [InlineData(180)]
    [InlineData(181)]
    [InlineData(250)]
    [InlineData(600)]
    public void Evaluate_OutOfRange_ReturnsNeutralState(int verticalDistance)
    {
        Point cursor = new(DefaultCenter.X, DefaultCenter.Y + verticalDistance);

        DragAbsorptionState state = DragAbsorption.Evaluate(
            cursor,
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f);

        Assert.Equal(0.0, state.Proximity, precision: 6);
        Assert.Equal(1.0, state.PanelScale, precision: 6);
        Assert.Equal(1.0, state.PanelOpacity, precision: 6);
        Assert.False(state.InDropZone);
    }

    [Fact]
    public void Evaluate_OutOfRange_DiagonalBeyondRadius_ReturnsNeutralState()
    {
        // sqrt(130^2 + 130^2) ≈ 183.85 >= 180
        Point cursor = new(DefaultCenter.X + 130, DefaultCenter.Y + 130);

        DragAbsorptionState state = DragAbsorption.Evaluate(
            cursor,
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f);

        Assert.Equal(0.0, state.Proximity, precision: 6);
        Assert.Equal(1.0, state.PanelScale, precision: 6);
        Assert.Equal(1.0, state.PanelOpacity, precision: 6);
        Assert.False(state.InDropZone);
    }

    [Theory]
    [InlineData(96)]
    [InlineData(110)]
    [InlineData(140)]
    [InlineData(170)]
    [InlineData(179)]
    public void Evaluate_Approaching_InterpolatesSmoothlyOutsideDropZone(int verticalDistance)
    {
        Point cursor = new(DefaultCenter.X, DefaultCenter.Y + verticalDistance);

        DragAbsorptionState state = DragAbsorption.Evaluate(
            cursor,
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f);

        Assert.True(state.Proximity > 0.0 && state.Proximity < 1.0,
            $"Se esperaba 0 < Proximity < 1 para distancia {verticalDistance}, pero fue {state.Proximity}.");
        Assert.True(state.PanelScale > DragAbsorption.MinPanelScale && state.PanelScale < 1.0,
            $"Se esperaba 0.55 < PanelScale < 1.0 para distancia {verticalDistance}, pero fue {state.PanelScale}.");
        Assert.True(state.PanelOpacity > DragAbsorption.DropOpacityFactor && state.PanelOpacity < 1.0,
            $"Se esperaba 0.78 < PanelOpacity < 1.0 para distancia {verticalDistance}, pero fue {state.PanelOpacity}.");
        Assert.False(state.InDropZone);
    }

    [Fact]
    public void Evaluate_Approaching_PanelScaleDecreasesMonotonicallyAsDistanceShrinks()
    {
        int[] distances = { 179, 165, 150, 135, 120, 105, 96 };
        double previousScale = 1.0;
        double previousProximity = 0.0;

        foreach (int d in distances)
        {
            Point cursor = new(DefaultCenter.X, DefaultCenter.Y + d);
            DragAbsorptionState state = DragAbsorption.Evaluate(
                cursor,
                DefaultCenter,
                DefaultBounds,
                dpiScale: 1.0f);

            Assert.False(state.InDropZone);
            Assert.True(state.PanelScale < previousScale,
                $"PanelScale debía decrecer monotónicamente en d={d}: anterior={previousScale}, actual={state.PanelScale}.");
            Assert.True(state.Proximity > previousProximity,
                $"Proximity debía crecer monotónicamente en d={d}: anterior={previousProximity}, actual={state.Proximity}.");

            previousScale = state.PanelScale;
            previousProximity = state.Proximity;
        }
    }

    [Theory]
    [InlineData(95)]
    [InlineData(80)]
    [InlineData(50)]
    [InlineData(20)]
    public void Evaluate_InsideDropRadius_MarksDropZoneAndAppliesDropOpacity(int verticalDistance)
    {
        Point cursor = new(DefaultCenter.X, DefaultCenter.Y + verticalDistance);

        DragAbsorptionState state = DragAbsorption.Evaluate(
            cursor,
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f);

        Assert.True(state.InDropZone);
        Assert.Equal(DragAbsorption.DropOpacityFactor, state.PanelOpacity, precision: 4);
        Assert.True(state.PanelScale >= DragAbsorption.MinPanelScale && state.PanelScale < 1.0,
            $"Se esperaba 0.55 <= PanelScale < 1.0 para distancia {verticalDistance}, pero fue {state.PanelScale}.");
        Assert.True(state.Proximity > 0.0 && state.Proximity <= 1.0);
    }

    [Fact]
    public void Evaluate_AtTargetCenter_ReturnsFullAbsorption()
    {
        DragAbsorptionState state = DragAbsorption.Evaluate(
            DefaultCenter,
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f);

        Assert.Equal(1.0, state.Proximity, precision: 6);
        Assert.Equal(DragAbsorption.MinPanelScale, state.PanelScale, tolerance: 1e-4);
        Assert.Equal(DragAbsorption.DropOpacityFactor, state.PanelOpacity, precision: 6);
        Assert.True(state.InDropZone);
    }

    [Fact]
    public void Evaluate_AtTargetCenterWithEmptyBounds_ReturnsFullAbsorption()
    {
        DragAbsorptionState state = DragAbsorption.Evaluate(
            DefaultCenter,
            DefaultCenter,
            Rectangle.Empty,
            dpiScale: 1.0f);

        Assert.Equal(1.0, state.Proximity, precision: 6);
        Assert.Equal(DragAbsorption.MinPanelScale, state.PanelScale, tolerance: 1e-4);
        Assert.Equal(DragAbsorption.DropOpacityFactor, state.PanelOpacity, precision: 6);
        Assert.True(state.InDropZone);
    }

    [Theory]
    [InlineData(880, 8)]
    [InlineData(900, 12)]
    [InlineData(1039, 23)]
    public void Evaluate_InsideTargetBounds_ReturnsFullAbsorption(int x, int y)
    {
        Point cursor = new(x, y);
        Assert.True(DefaultBounds.Contains(cursor));

        DragAbsorptionState state = DragAbsorption.Evaluate(
            cursor,
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f);

        Assert.Equal(1.0, state.Proximity, precision: 6);
        Assert.Equal(DragAbsorption.MinPanelScale, state.PanelScale, tolerance: 1e-4);
        Assert.Equal(DragAbsorption.DropOpacityFactor, state.PanelOpacity, precision: 6);
        Assert.True(state.InDropZone);
    }

    [Theory]
    [InlineData(1.5f, 270, 200, 142)]
    [InlineData(2.0f, 360, 250, 190)]
    public void Evaluate_DpiScale_ScalesAttractAndDropRadiiProportionally(
        float dpiScale,
        int outOfRangeDist,
        int approachingDist,
        int dropZoneDist)
    {
        DragAbsorptionState outState = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + outOfRangeDist),
            DefaultCenter,
            DefaultBounds,
            dpiScale);

        Assert.Equal(0.0, outState.Proximity, precision: 6);
        Assert.Equal(1.0, outState.PanelScale, precision: 6);
        Assert.Equal(1.0, outState.PanelOpacity, precision: 6);
        Assert.False(outState.InDropZone);

        DragAbsorptionState approachState = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + approachingDist),
            DefaultCenter,
            DefaultBounds,
            dpiScale);

        Assert.True(approachState.Proximity > 0.0 && approachState.Proximity < 1.0);
        Assert.True(approachState.PanelScale > DragAbsorption.MinPanelScale && approachState.PanelScale < 1.0);
        Assert.True(approachState.PanelOpacity > DragAbsorption.DropOpacityFactor && approachState.PanelOpacity < 1.0);
        Assert.False(approachState.InDropZone);

        DragAbsorptionState dropState = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + dropZoneDist),
            DefaultCenter,
            DefaultBounds,
            dpiScale);

        Assert.True(dropState.InDropZone);
        Assert.Equal(DragAbsorption.DropOpacityFactor, dropState.PanelOpacity, precision: 4);
        Assert.True(dropState.PanelScale >= DragAbsorption.MinPanelScale && dropState.PanelScale < 1.0);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Evaluate_NonFiniteDpiScale_FallsBackToOneWithoutNaN(float badDpiScale)
    {
        DragAbsorptionState atDropEdge = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + 95),
            DefaultCenter,
            DefaultBounds,
            badDpiScale);

        DragAbsorptionState atAttractEdge = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + 180),
            DefaultCenter,
            DefaultBounds,
            badDpiScale);

        Assert.True(double.IsFinite(atDropEdge.Proximity));
        Assert.True(double.IsFinite(atDropEdge.PanelScale));
        Assert.True(double.IsFinite(atDropEdge.PanelOpacity));
        Assert.True(atDropEdge.InDropZone);
        Assert.Equal(DragAbsorption.DropOpacityFactor, atDropEdge.PanelOpacity, precision: 4);

        Assert.Equal(0.0, atAttractEdge.Proximity, precision: 6);
        Assert.Equal(1.0, atAttractEdge.PanelScale, precision: 6);
        Assert.Equal(1.0, atAttractEdge.PanelOpacity, precision: 6);
        Assert.False(atAttractEdge.InDropZone);
    }

    [Theory]
    [InlineData(-1.0f, 135, 71)]
    [InlineData(0.0f, 135, 71)]
    [InlineData(0.25f, 135, 71)]
    [InlineData(5.0f, 540, 285)]
    public void Evaluate_OutOfRangeDpiScale_ClampsBetween075And3(
        float dpiScale,
        int clampedAttractEdge,
        int clampedDropInside)
    {
        DragAbsorptionState outside = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + clampedAttractEdge),
            DefaultCenter,
            DefaultBounds,
            dpiScale);

        DragAbsorptionState insideDrop = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + clampedDropInside),
            DefaultCenter,
            DefaultBounds,
            dpiScale);

        Assert.Equal(0.0, outside.Proximity, precision: 6);
        Assert.False(outside.InDropZone);
        Assert.True(insideDrop.InDropZone);
        Assert.Equal(DragAbsorption.DropOpacityFactor, insideDrop.PanelOpacity, precision: 4);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Evaluate_AccessibilityModes_KeepScaleAndOpacityAtOneWhilePreservingDropZone(
        bool animationsEnabled,
        bool highContrast)
    {
        DragAbsorptionState outside = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + 220),
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f,
            animationsEnabled: animationsEnabled,
            highContrast: highContrast);

        DragAbsorptionState approaching = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + 130),
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f,
            animationsEnabled: animationsEnabled,
            highContrast: highContrast);

        DragAbsorptionState inDrop = DragAbsorption.Evaluate(
            new Point(DefaultCenter.X, DefaultCenter.Y + 60),
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f,
            animationsEnabled: animationsEnabled,
            highContrast: highContrast);

        DragAbsorptionState onBar = DragAbsorption.Evaluate(
            DefaultCenter,
            DefaultCenter,
            DefaultBounds,
            dpiScale: 1.0f,
            animationsEnabled: animationsEnabled,
            highContrast: highContrast);

        foreach (DragAbsorptionState s in new[] { outside, approaching, inDrop, onBar })
        {
            Assert.Equal(1.0, s.PanelScale, precision: 6);
            Assert.Equal(1.0, s.PanelOpacity, precision: 6);
        }

        Assert.False(outside.InDropZone);
        Assert.False(approaching.InDropZone);
        Assert.True(inDrop.InDropZone);
        Assert.True(onBar.InDropZone);
        Assert.Equal(1.0, onBar.Proximity, precision: 6);
    }

    [Fact]
    public void EdgeTab_AndMenuPanel_AfterDragEndAndRelease_LeaveZeroActiveTimersAndAnimations()
    {
        ThemePalette noAnim = ThemeService.CreatePalette(false, true, false, animationsEnabled: false);
        using var tab = new EdgeTab();
        using var panel = new MenuPanel();
        tab.ApplyTheme(noAnim);
        panel.ApplyTheme(noAnim);

        tab.UpdateDragProximity(0.75, inDropZone: true);
        tab.EndDragTarget(absorbed: false);
        tab.ReleaseResources();

        panel.SetDragAbsorption(0.7, 0.8);
        panel.HideMenu(immediate: true);
        panel.ReleaseResources();

        Assert.False(tab.IsAnimating);
        Assert.False(panel.IsAnimating);

        var hideTimer = (Timer)typeof(EdgeTab).GetField("_hideTimer", NonPublicInstance)!.GetValue(tab)!;
        var leaveTimer = (Timer)typeof(EdgeTab).GetField("_leaveTimer", NonPublicInstance)!.GetValue(tab)!;
        var caretTimer = (Timer)typeof(MenuPanel).GetField("_caretTimer", NonPublicInstance)!.GetValue(panel)!;

        Assert.False(hideTimer.Enabled);
        Assert.False(leaveTimer.Enabled);
        Assert.False(caretTimer.Enabled);
    }
}
