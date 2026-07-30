// +-------------------------------------------------------------------------
//
//   LiquidGlass.WinUI3 - 四角圆角路径测试
//
//   文件:       tests/LiquidGlass.WinUI3.Tests/CompositionRoundedRectanglePathTests.cs
//
//   日期:       2026年07月31日
//   环境:       Microsoft Windows NT 10.0.29634.0 x64；.NET SDK 10.0.202；MSBuild 18.3.3.18118；Visual Studio Build Tools 18.5.11709.299；Windows App SDK 2.3.1
//   作者:       JamesLinYJ
//   协助:       Codex：GPT-5.6 Sol
// --------------------------------------------------------------------------

// 模块职责：验证 Composition 路径保留 WinUI 四角顺序、独立钳制和描边内缩语义。

using System.Numerics;
using LiquidGlass.WinUI3.Rendering;

namespace LiquidGlass.WinUI3.Tests;

public sealed class CompositionRoundedRectanglePathTests
{
    [Fact]
    public void LayoutPreservesFourDistinctCornerRadii()
    {
        CompositionRoundedRectangleLayout layout =
            CompositionRoundedRectanglePath.CalculateLayout(
                new Vector2(160f, 96f),
                new Vector4(32f, 4f, 20f, 0f),
                0f);

        Assert.Equal(
            new Vector4(32f, 4f, 20f, 0f),
            layout.CornerRadii);
    }

    [Fact]
    public void OversizedCornerRadiiAreClampedIndependently()
    {
        CompositionRoundedRectangleLayout layout =
            CompositionRoundedRectanglePath.CalculateLayout(
                new Vector2(100f, 60f),
                new Vector4(80f, 12f, 44f, -8f),
                0f);

        Assert.Equal(
            new Vector4(30f, 12f, 30f, 0f),
            layout.CornerRadii);
    }

    [Fact]
    public void InsetShrinksEveryCornerWithoutCollapsingItsOrder()
    {
        CompositionRoundedRectangleLayout layout =
            CompositionRoundedRectanglePath.CalculateLayout(
                new Vector2(160f, 96f),
                new Vector4(32f, 4f, 20f, 0f),
                2f);

        Assert.Equal(2f, layout.Inset);
        Assert.Equal(
            new Vector2(156f, 92f),
            layout.Size);
        Assert.Equal(
            new Vector4(30f, 2f, 18f, 0f),
            layout.CornerRadii);
    }

    [Fact]
    public void InsetCannotInvertAOnePixelSurface()
    {
        CompositionRoundedRectangleLayout layout =
            CompositionRoundedRectanglePath.CalculateLayout(
                new Vector2(2f, 2f),
                new Vector4(10f),
                8f);

        Assert.Equal(0.5f, layout.Inset);
        Assert.Equal(Vector2.One, layout.Size);
        Assert.Equal(new Vector4(0.5f), layout.CornerRadii);
    }
}
