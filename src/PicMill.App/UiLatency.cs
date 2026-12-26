using System.Diagnostics;
using Avalonia.Threading;

namespace PicMill.App;

/// <summary>화면 스레드가 응답하지 않은 가장 긴 시간을 잰다. 확인용이다.</summary>
internal sealed class UiLatency : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _thread;
    private long _longest;

    public UiLatency()
    {
        _thread = new(() =>
        {
            while (!_stop.IsCancellationRequested)
            {
                var watch = Stopwatch.StartNew();
                try
                {
                    // 마우스와 키보드 입력이 기다리는 시간과 같다
                    Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Input).GetTask().Wait(_stop.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                _longest = Math.Max(_longest, watch.ElapsedMilliseconds);
                Thread.Sleep(5);
            }
        }) { IsBackground = true };
        _thread.Start();
    }

    /// <summary>재기를 멈추고 가장 길었던 시간(밀리초)을 돌려준다.</summary>
    public long Stop()
    {
        _stop.Cancel();
        _thread.Join();
        return _longest;
    }

    public void Dispose()
    {
        if (!_stop.IsCancellationRequested) Stop();
        _stop.Dispose();
    }
}
