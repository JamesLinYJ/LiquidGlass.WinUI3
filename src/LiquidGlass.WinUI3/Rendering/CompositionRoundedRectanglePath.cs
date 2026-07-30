// +-------------------------------------------------------------------------
//
//   LiquidGlass.WinUI3 - 四角圆角路径
//
//   文件:       src/LiquidGlass.WinUI3/Rendering/CompositionRoundedRectanglePath.cs
//
//   日期:       2026年07月31日
//   环境:       Microsoft Windows NT 10.0.29634.0 x64；.NET SDK 10.0.202；MSBuild 18.3.3.18118；Visual Studio Build Tools 18.5.11709.299；Windows App SDK 2.3.1
//   作者:       JamesLinYJ
//   协助:       Codex：GPT-5.6 Sol
// --------------------------------------------------------------------------

// 模块职责：把 WinUI 四角 CornerRadius 转换为 Composition 可消费的闭合 Win2D 路径。

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;

namespace LiquidGlass.WinUI3.Rendering;

internal readonly record struct CompositionRoundedRectangleLayout(
    float Inset,
    Vector2 Size,
    Vector4 CornerRadii);

internal static class CompositionRoundedRectanglePath
{
    public static CanvasGeometry Create(
        ICanvasResourceCreator resourceCreator,
        Vector2 size,
        Vector4 cornerRadii,
        float inset)
    {
        ArgumentNullException.ThrowIfNull(resourceCreator);
        CompositionRoundedRectangleLayout layout =
            CalculateLayout(size, cornerRadii, inset);
        float left = layout.Inset;
        float top = layout.Inset;
        float right = left + layout.Size.X;
        float bottom = top + layout.Size.Y;
        float topLeft = layout.CornerRadii.X;
        float topRight = layout.CornerRadii.Y;
        float bottomRight = layout.CornerRadii.Z;
        float bottomLeft = layout.CornerRadii.W;

        using CanvasPathBuilder builder = new(resourceCreator);
        builder.BeginFigure(left + topLeft, top);
        builder.AddLine(right - topRight, top);
        AddCorner(
            builder,
            new Vector2(right, top + topRight),
            topRight);
        builder.AddLine(right, bottom - bottomRight);
        AddCorner(
            builder,
            new Vector2(right - bottomRight, bottom),
            bottomRight);
        builder.AddLine(left + bottomLeft, bottom);
        AddCorner(
            builder,
            new Vector2(left, bottom - bottomLeft),
            bottomLeft);
        builder.AddLine(left, top + topLeft);
        AddCorner(
            builder,
            new Vector2(left + topLeft, top),
            topLeft);
        builder.EndFigure(CanvasFigureLoop.Closed);
        return CanvasGeometry.CreatePath(builder);
    }

    public static CompositionRoundedRectangleLayout CalculateLayout(
        Vector2 size,
        Vector4 cornerRadii,
        float inset)
    {
        Vector2 normalizedSize = Vector2.Max(size, Vector2.One);
        float maximumInset = Math.Max(
            0f,
            (Math.Min(normalizedSize.X, normalizedSize.Y) - 1f) *
                0.5f);
        float normalizedInset = Math.Clamp(
            inset,
            0f,
            maximumInset);
        Vector2 innerSize = Vector2.Max(
            normalizedSize - new Vector2(normalizedInset * 2f),
            Vector2.One);
        float maximumRadius =
            Math.Min(innerSize.X, innerSize.Y) * 0.5f;
        Vector4 normalizedRadii = Vector4.Min(
            Vector4.Max(
                cornerRadii - new Vector4(normalizedInset),
                Vector4.Zero),
            new Vector4(maximumRadius));
        return new CompositionRoundedRectangleLayout(
            normalizedInset,
            innerSize,
            normalizedRadii);
    }

    private static void AddCorner(
        CanvasPathBuilder builder,
        Vector2 endPoint,
        float radius)
    {
        if (radius <= 0.0001f)
        {
            builder.AddLine(endPoint);
            return;
        }

        builder.AddArc(
            endPoint,
            radius,
            radius,
            0f,
            CanvasSweepDirection.Clockwise,
            CanvasArcSize.Small);
    }
}
