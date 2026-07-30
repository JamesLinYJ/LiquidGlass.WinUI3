// +-------------------------------------------------------------------------
//
//   LiquidGlass.WinUI3 - 指针交互状态测试
//
//   文件:       tests/LiquidGlass.WinUI3.Tests/LiquidGlassInteractionStateTests.cs
//
//   日期:       2026年07月31日
//   环境:       Microsoft Windows NT 10.0.29634.0 x64；.NET SDK 10.0.202；MSBuild 18.3.3.18118；Visual Studio Build Tools 18.5.11709.299；Windows App SDK 2.3.1
//   作者:       JamesLinYJ
//   协助:       Codex：GPT-5.6 Sol
// --------------------------------------------------------------------------

// 模块职责：验证交互禁用、取消和重新启用都不会保留悬浮或按压状态。

namespace LiquidGlass.WinUI3.Tests;

public sealed class LiquidGlassInteractionStateTests
{
    [Fact]
    public void DisabledStateRejectsPointerUpdates()
    {
        LiquidGlassInteractionState state = new();

        Assert.False(state.TrySet(1f));
        Assert.Equal(0f, state.Value);
    }

    [Theory]
    [InlineData(0.68f)]
    [InlineData(0.7f)]
    [InlineData(1f)]
    public void ResetClearsEveryActiveInteraction(float interaction)
    {
        LiquidGlassInteractionState state = new();
        state.SetIsInteractive(true);
        Assert.True(state.TrySet(interaction));

        Assert.True(state.Reset());
        Assert.Equal(0f, state.Value);
        Assert.False(state.Reset());
    }

    [Fact]
    public void DisableAndReenableStartsFromNeutralState()
    {
        LiquidGlassInteractionState state = new();
        state.SetIsInteractive(true);
        state.TrySet(1f);

        Assert.True(state.SetIsInteractive(false));
        Assert.Equal(0f, state.Value);
        Assert.False(state.TrySet(0.7f));

        Assert.True(state.SetIsInteractive(true));
        Assert.Equal(0f, state.Value);
    }
}
