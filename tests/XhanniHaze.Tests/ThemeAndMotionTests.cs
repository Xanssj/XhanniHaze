using System.Drawing;
using XhanniHaze.UI;

namespace XhanniHaze.Tests;

public sealed class ThemeAndMotionTests
{
    [Fact]
    public void CreatePalette_DarkWithTransparency_MatchesExactTokens()
    {
        ThemePalette palette = ThemeService.CreatePalette(
            useLightTheme: false,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: true);

        Assert.Equal(ThemeMode.Dark, palette.Mode);
        Assert.True(palette.TransparencyEnabled);
        Assert.True(palette.AnimationsEnabled);
        Assert.True(palette.UseBlur);
        Assert.False(palette.IsHighContrast);
        Assert.False(palette.IsLight);

        Assert.Equal(Color.FromArgb(184, 0x1C, 0x1C, 0x1E), palette.Background);
        Assert.Equal(Color.FromArgb(255, 0x1C, 0x1C, 0x1E), palette.BackgroundOpaque);
        Assert.Equal(Color.FromArgb(255, 0xF5, 0xF5, 0xF7), palette.TextPrimary);
        Assert.Equal(Color.FromArgb(255, 0x29, 0x97, 0xFF), palette.Accent);
    }

    [Fact]
    public void CreatePalette_LightWithTransparency_MatchesExactTokens()
    {
        ThemePalette palette = ThemeService.CreatePalette(
            useLightTheme: true,
            enableTransparency: true,
            highContrast: false,
            animationsEnabled: true);

        Assert.Equal(ThemeMode.Light, palette.Mode);
        Assert.True(palette.TransparencyEnabled);
        Assert.True(palette.AnimationsEnabled);
        Assert.True(palette.UseBlur);
        Assert.False(palette.IsHighContrast);
        Assert.True(palette.IsLight);

        Assert.Equal(Color.FromArgb(184, 0xF5, 0xF5, 0xF7), palette.Background);
        Assert.Equal(Color.FromArgb(255, 0xF5, 0xF5, 0xF7), palette.BackgroundOpaque);
        Assert.Equal(Color.FromArgb(255, 0x1D, 0x1D, 0x1F), palette.TextPrimary);
        Assert.Equal(Color.FromArgb(255, 0x00, 0x66, 0xCC), palette.Accent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CreatePalette_WithoutTransparency_UsesOpaqueBackgroundAndNoBlur(bool useLightTheme)
    {
        ThemePalette palette = ThemeService.CreatePalette(
            useLightTheme: useLightTheme,
            enableTransparency: false,
            highContrast: false,
            animationsEnabled: false);

        Assert.False(palette.TransparencyEnabled);
        Assert.False(palette.UseBlur);
        Assert.False(palette.AnimationsEnabled);
        Assert.Equal(255, palette.Background.A);
        Assert.Equal(palette.BackgroundOpaque, palette.Background);
    }

    [Fact]
    public void CreatePalette_HighContrast_UsesSystemColorsOpaqueAndNoBlur()
    {
        ThemePalette palette = ThemeService.CreatePalette(
            useLightTheme: false,
            enableTransparency: true,
            highContrast: true,
            animationsEnabled: false);

        Assert.Equal(ThemeMode.HighContrast, palette.Mode);
        Assert.True(palette.IsHighContrast);
        Assert.False(palette.TransparencyEnabled);
        Assert.False(palette.UseBlur);
        Assert.Equal(255, palette.Background.A);

        Assert.Equal(SystemColors.Window, palette.Background);
        Assert.Equal(SystemColors.Window, palette.BackgroundOpaque);
        Assert.Equal(SystemColors.WindowText, palette.TextPrimary);
        Assert.Equal(SystemColors.GrayText, palette.TextSecondary);
        Assert.Equal(SystemColors.Highlight, palette.Accent);
        Assert.Equal(SystemColors.WindowFrame, palette.Border);
    }

    [Fact]
    public void ContrastRatio_DarkAndLightPalettes_MeetWcagAA()
    {
        ThemePalette dark = ThemeService.CreatePalette(false, true, false, true);
        ThemePalette light = ThemeService.CreatePalette(true, true, false, true);

        double darkPrimary = ThemeService.ContrastRatio(dark.TextPrimary, dark.BackgroundOpaque);
        double darkSecondary = ThemeService.ContrastRatio(dark.TextSecondary, dark.BackgroundOpaque);
        double darkAccent = ThemeService.ContrastRatio(dark.Accent, dark.BackgroundOpaque);

        double lightPrimary = ThemeService.ContrastRatio(light.TextPrimary, light.BackgroundOpaque);
        double lightSecondary = ThemeService.ContrastRatio(light.TextSecondary, light.BackgroundOpaque);
        double lightAccent = ThemeService.ContrastRatio(light.Accent, light.BackgroundOpaque);

        Assert.True(darkPrimary >= 4.5, $"Dark primary contrast {darkPrimary:F2}:1 < 4.5:1");
        Assert.True(darkSecondary >= 4.5, $"Dark secondary contrast {darkSecondary:F2}:1 < 4.5:1");
        Assert.True(darkAccent >= 4.5, $"Dark accent contrast {darkAccent:F2}:1 < 4.5:1");

        Assert.True(lightPrimary >= 4.5, $"Light primary contrast {lightPrimary:F2}:1 < 4.5:1");
        Assert.True(lightSecondary >= 4.5, $"Light secondary contrast {lightSecondary:F2}:1 < 4.5:1");
        Assert.True(lightAccent >= 4.5, $"Light accent contrast {lightAccent:F2}:1 < 4.5:1");
    }

    [Fact]
    public void Motion_EaseStandard_EndpointsMonotonicityAndMidpoint()
    {
        Assert.Equal(0.0, Motion.EaseStandard(0.0), precision: 6);
        Assert.Equal(1.0, Motion.EaseStandard(1.0), precision: 6);
        Assert.Equal(0.0, Motion.CubicBezier(0.25, 0.1, 0.25, 1.0, -0.5), precision: 6);
        Assert.Equal(1.0, Motion.CubicBezier(0.25, 0.1, 0.25, 1.0, 1.5), precision: 6);

        double prev = Motion.EaseStandard(0.0);
        for (int i = 1; i <= 100; i++)
        {
            double t = i / 100.0;
            double value = Motion.EaseStandard(t);
            Assert.True(value > prev, $"EaseStandard debe ser estrictamente creciente en t={t:F2} ({value:F6} <= {prev:F6})");
            Assert.InRange(value, 0.0, 1.0);
            prev = value;
        }

        // cubic-bezier(0.25, 0.1, 0.25, 1.0) en t=0.5 vale ~0.802
        double mid = Motion.EaseStandard(0.5);
        Assert.InRange(mid, 0.78, 0.83);
    }

    [Theory]
    [InlineData(-1, 0.0)]
    [InlineData(0, 0.0)]
    [InlineData(1, 15.0)]
    [InlineData(2, 30.0)]
    [InlineData(5, 75.0)]
    [InlineData(9, 135.0)]
    [InlineData(10, 150.0)]
    [InlineData(15, 150.0)]
    [InlineData(50, 150.0)]
    public void Motion_StaggerDelayMs_StepsBy15MsCappedAt150Ms(int index, double expectedMs)
    {
        Assert.Equal(expectedMs, Motion.StaggerDelayMs(index), precision: 6);
    }
}
