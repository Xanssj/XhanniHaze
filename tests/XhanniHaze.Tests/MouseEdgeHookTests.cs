using System.Drawing;
using XhanniHaze.Input;
using XhanniHaze.Native;

namespace XhanniHaze.Tests;

public sealed class MouseEdgeHookTests
{
    [Fact]
    public void ComputeEdgeZones_SingleMonitor_CalculatesCenteredTopZone()
    {
        RECT[] monitors =
        {
            new() { Left = 0, Top = 0, Right = 1920, Bottom = 1080 }
        };

        Rectangle[] zones = MouseEdgeHook.ComputeEdgeZones(monitors, edgeHeightPx: 4, edgeZoneWidthPx: 240);

        Rectangle zone = Assert.Single(zones);
        // Centro X = 960, halfZone = 120 -> X = 840, ancho = 241 (inclusive hasta 1080), alto = 5 (inclusive hasta 4).
        Assert.Equal(new Rectangle(840, 0, 241, 5), zone);
        Assert.True(zone.Contains(new Point(840, 0)));
        Assert.True(zone.Contains(new Point(960, 4)));
        Assert.True(zone.Contains(new Point(1080, 4)));
        Assert.False(zone.Contains(new Point(839, 0)));
        Assert.False(zone.Contains(new Point(1081, 0)));
        Assert.False(zone.Contains(new Point(960, 5)));
    }

    [Fact]
    public void ComputeEdgeZones_MultiMonitorWithNegativeAndOffsetCoordinates_CalculatesAllZones()
    {
        RECT[] monitors =
        {
            // Monitor a la izquierda con desplazamiento vertical positivo
            new() { Left = -1920, Top = 120, Right = 0, Bottom = 1200 },
            // Monitor principal
            new() { Left = 0, Top = 0, Right = 2560, Bottom = 1440 },
            // Monitor a la derecha con desplazamiento vertical negativo
            new() { Left = 2560, Top = -200, Right = 4480, Bottom = 880 }
        };

        Rectangle[] zones = MouseEdgeHook.ComputeEdgeZones(monitors, edgeHeightPx: 6, edgeZoneWidthPx: 200);

        Assert.Equal(3, zones.Length);

        // Izquierdo: centro X = -960, halfZone = 100 -> X = -1060, Y = 120, W = 201, H = 7
        Assert.Equal(new Rectangle(-1060, 120, 201, 7), zones[0]);
        Assert.True(zones[0].Contains(new Point(-960, 120)));
        Assert.True(zones[0].Contains(new Point(-1060, 126)));
        Assert.False(zones[0].Contains(new Point(-960, 119)));

        // Principal: centro X = 1280, halfZone = 100 -> X = 1180, Y = 0, W = 201, H = 7
        Assert.Equal(new Rectangle(1180, 0, 201, 7), zones[1]);
        Assert.True(zones[1].Contains(new Point(1280, 3)));
        Assert.False(zones[1].Contains(new Point(1280, 7)));

        // Derecho: centro X = 3520, halfZone = 100 -> X = 3420, Y = -200, W = 201, H = 7
        Assert.Equal(new Rectangle(3420, -200, 201, 7), zones[2]);
        Assert.True(zones[2].Contains(new Point(3520, -194)));
        Assert.False(zones[2].Contains(new Point(3520, -193)));
    }

    [Fact]
    public void ComputeEdgeZones_WhenEmpty_ReturnsEmptyArray()
    {
        Rectangle[] zones = MouseEdgeHook.ComputeEdgeZones(ReadOnlySpan<RECT>.Empty, edgeHeightPx: 4, edgeZoneWidthPx: 240);

        Assert.Empty(zones);
    }

    [Fact]
    public void ComputeEdgeZones_WithTooSmallDimensions_ClampsMinimums()
    {
        RECT[] monitors =
        {
            new() { Left = 0, Top = 0, Right = 1000, Bottom = 800 }
        };

        Rectangle[] zones = MouseEdgeHook.ComputeEdgeZones(monitors, edgeHeightPx: 0, edgeZoneWidthPx: 10);

        Rectangle zone = Assert.Single(zones);
        // height mínimo = 1 (+1 => 2), halfZone mínimo = 20 (20*2 + 1 => 41)
        Assert.Equal(new Rectangle(480, 0, 41, 2), zone);
    }
}
