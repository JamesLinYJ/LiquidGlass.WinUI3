// +-------------------------------------------------------------------------
//
//   LiquidGlass.WinUI3 - 宿主附加生命周期测试
//
//   文件:       tests/LiquidGlass.WinUI3.Tests/LiquidGlassHostLifecycleTests.cs
//
//   日期:       2026年07月31日
//   环境:       Microsoft Windows NT 10.0.29634.0 x64；.NET SDK 10.0.202；MSBuild 18.3.3.18118；Visual Studio Build Tools 18.5.11709.299；Windows App SDK 2.3.1
//   作者:       JamesLinYJ
//   协助:       Codex：GPT-5.6 Sol
// --------------------------------------------------------------------------

// 模块职责：验证附加单航班、失败重试、目标窗口约束以及释放取消语义。

namespace LiquidGlass.WinUI3.Tests;

public sealed class LiquidGlassHostLifecycleTests
{
    [Fact]
    public async Task ConcurrentAttachmentsShareOneInFlightTask()
    {
        LiquidGlassHostLifecycle lifecycle = new();
        object target = new();
        TaskCompletionSource<bool> attachment = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        int attempts = 0;

        Task first = lifecycle.AttachAsync(
            target,
            cancellationToken =>
            {
                attempts++;
                return attachment.Task;
            });
        Task second = lifecycle.AttachAsync(
            target,
            cancellationToken =>
            {
                attempts++;
                return Task.FromResult(true);
            });

        Assert.Same(first, second);
        Assert.Equal(1, attempts);
        Assert.Equal(
            LiquidGlassHostLifecycleState.Attaching,
            lifecycle.State);

        attachment.SetResult(true);
        await first;

        Assert.Equal(
            LiquidGlassHostLifecycleState.Attached,
            lifecycle.State);
    }

    [Fact]
    public async Task ReentrantAttachmentReceivesTheStableInFlightTask()
    {
        LiquidGlassHostLifecycle lifecycle = new();
        object target = new();
        Task? reentrant = null;

        Task attachment = lifecycle.AttachAsync(
            target,
            cancellationToken =>
            {
                reentrant = lifecycle.AttachAsync(
                    target,
                    nestedCancellationToken =>
                        Task.FromResult(true));
                return Task.FromResult(true);
            });

        Assert.Same(attachment, reentrant);
        await attachment;
        Assert.Equal(
            LiquidGlassHostLifecycleState.Attached,
            lifecycle.State);
    }

    [Fact]
    public async Task RetryableFailureReturnsToDetachedState()
    {
        LiquidGlassHostLifecycle lifecycle = new();
        object target = new();
        int attempts = 0;

        await lifecycle.AttachAsync(
            target,
            cancellationToken =>
            {
                attempts++;
                return Task.FromResult(false);
            });

        Assert.Equal(
            LiquidGlassHostLifecycleState.Detached,
            lifecycle.State);

        await lifecycle.AttachAsync(
            target,
            cancellationToken =>
            {
                attempts++;
                return Task.FromResult(true);
            });

        Assert.Equal(2, attempts);
        Assert.Equal(
            LiquidGlassHostLifecycleState.Attached,
            lifecycle.State);
    }

    [Fact]
    public async Task FailedAttachmentCanBeRetried()
    {
        LiquidGlassHostLifecycle lifecycle = new();
        object target = new();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => lifecycle.AttachAsync(
                target,
                cancellationToken =>
                    Task.FromException<bool>(
                        new InvalidOperationException(
                            "Injected attachment failure."))));

        Assert.Equal(
            LiquidGlassHostLifecycleState.Detached,
            lifecycle.State);

        await lifecycle.AttachAsync(
            target,
            cancellationToken =>
                Task.FromResult(true));
        Assert.Equal(
            LiquidGlassHostLifecycleState.Attached,
            lifecycle.State);
    }

    [Fact]
    public async Task DisposalCancelsAndWaitsForInFlightAttachment()
    {
        LiquidGlassHostLifecycle lifecycle = new();
        object target = new();
        TaskCompletionSource entered = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        Task attachment = lifecycle.AttachAsync(
            target,
            async cancellationToken =>
            {
                entered.SetResult();
                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    cancellationToken);
                return true;
            });
        await entered.Task;

        Task? inFlight = lifecycle.BeginDispose();

        Assert.Same(attachment, inFlight);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => attachment);
        Assert.Equal(
            LiquidGlassHostLifecycleState.Disposing,
            lifecycle.State);

        lifecycle.CompleteDispose();
        Assert.Equal(
            LiquidGlassHostLifecycleState.Disposed,
            lifecycle.State);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => lifecycle.AttachAsync(
                target,
                cancellationToken =>
                    Task.FromResult(true)));
    }

    [Fact]
    public async Task InFlightAttachmentRejectsAnotherTarget()
    {
        LiquidGlassHostLifecycle lifecycle = new();
        TaskCompletionSource<bool> attachment = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        Task first = lifecycle.AttachAsync(
            new object(),
            cancellationToken => attachment.Task);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => lifecycle.AttachAsync(
                new object(),
                cancellationToken =>
                    Task.FromResult(true)));

        attachment.SetResult(false);
        await first;
    }
}
