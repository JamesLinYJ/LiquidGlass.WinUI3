// +-------------------------------------------------------------------------
//
//   LiquidGlass.WinUI3 - 宿主附加生命周期
//
//   文件:       src/LiquidGlass.WinUI3/Controls/LiquidGlassHostLifecycle.cs
//
//   日期:       2026年07月31日
//   环境:       Microsoft Windows NT 10.0.29634.0 x64；.NET SDK 10.0.202；MSBuild 18.3.3.18118；Visual Studio Build Tools 18.5.11709.299；Windows App SDK 2.3.1
//   作者:       JamesLinYJ
//   协助:       Codex：GPT-5.6 Sol
// --------------------------------------------------------------------------

// 模块职责：串行化宿主附加与释放，合并并发附加请求，并以取消令牌阻止释放后的资源提交。

namespace LiquidGlass.WinUI3;

internal enum LiquidGlassHostLifecycleState
{
    Detached,
    Attaching,
    Attached,
    Disposing,
    Disposed
}

internal sealed class LiquidGlassHostLifecycle
{
    private object? _target;
    private CancellationTokenSource? _attachmentCancellation;
    private Task? _attachmentTask;

    public LiquidGlassHostLifecycleState State { get; private set; }

    public Task AttachAsync(
        object target,
        Func<CancellationToken, Task<bool>> attachAsync)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(attachAsync);

        if (State is LiquidGlassHostLifecycleState.Disposing or
            LiquidGlassHostLifecycleState.Disposed)
        {
            throw new ObjectDisposedException(nameof(LiquidGlassHost));
        }

        if (State is LiquidGlassHostLifecycleState.Attaching or
            LiquidGlassHostLifecycleState.Attached)
        {
            if (!ReferenceEquals(_target, target))
            {
                throw new InvalidOperationException(
                    "A LiquidGlassHost can only be attached to one Window.");
            }

            return State == LiquidGlassHostLifecycleState.Attached
                ? Task.CompletedTask
                : _attachmentTask!;
        }

        State = LiquidGlassHostLifecycleState.Attaching;
        _target = target;
        CancellationTokenSource cancellation = new();
        _attachmentCancellation = cancellation;
        TaskCompletionSource completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _attachmentTask = completion.Task;
        _ = CompleteAttachmentAsync(
            target,
            cancellation,
            attachAsync,
            completion);
        return completion.Task;
    }

    public Task? BeginDispose()
    {
        if (State == LiquidGlassHostLifecycleState.Disposed)
        {
            return null;
        }

        Task? inFlightAttachment =
            State == LiquidGlassHostLifecycleState.Attaching
                ? _attachmentTask
                : null;
        if (State != LiquidGlassHostLifecycleState.Disposing)
        {
            State = LiquidGlassHostLifecycleState.Disposing;
            _attachmentCancellation?.Cancel();
        }

        return inFlightAttachment;
    }

    public void CompleteDispose()
    {
        _attachmentCancellation?.Cancel();
        _attachmentCancellation?.Dispose();
        _attachmentCancellation = null;
        _attachmentTask = null;
        _target = null;
        State = LiquidGlassHostLifecycleState.Disposed;
    }

    private async Task CompleteAttachmentAsync(
        object target,
        CancellationTokenSource cancellation,
        Func<CancellationToken, Task<bool>> attachAsync,
        TaskCompletionSource completion)
    {
        bool attached = false;
        Exception? failure = null;
        bool canceled = false;
        CancellationToken canceledToken = default;
        try
        {
            attached = await attachAsync(cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            if (State != LiquidGlassHostLifecycleState.Attaching ||
                !ReferenceEquals(_target, target))
            {
                throw new OperationCanceledException(
                    "The LiquidGlassHost attachment was superseded by disposal.",
                    cancellation.Token);
            }

            if (attached)
            {
                State = LiquidGlassHostLifecycleState.Attached;
            }
        }
        catch (OperationCanceledException exception)
        {
            canceled = true;
            canceledToken =
                exception.CancellationToken.CanBeCanceled
                    ? exception.CancellationToken
                    : cancellation.Token;
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            if (ReferenceEquals(
                    _attachmentCancellation,
                    cancellation))
            {
                _attachmentCancellation = null;
                cancellation.Dispose();
            }

            if (!attached &&
                State == LiquidGlassHostLifecycleState.Attaching &&
                ReferenceEquals(_target, target))
            {
                _target = null;
                State = LiquidGlassHostLifecycleState.Detached;
            }
        }

        if (canceled)
        {
            completion.TrySetCanceled(canceledToken);
        }
        else if (failure is not null)
        {
            completion.TrySetException(failure);
        }
        else
        {
            completion.TrySetResult();
        }
    }
}
