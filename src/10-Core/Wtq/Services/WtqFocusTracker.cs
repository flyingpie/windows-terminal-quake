namespace Wtq.Services;

/// <summary>
/// Runs in the background, keeping track of what window has focus.<br/>
/// Fires <see cref="WtqWindowFocusChangedEvent"/> events when focus changes from window to the next.
/// </summary>
public sealed class WtqFocusTracker : WtqBackgroundService, IDisposable
{
	private readonly ILogger _log = Log.For<WtqFocusTracker>();
	private readonly CancellationTokenSource _cts = new();
	private readonly TaskCompletionSource _endOfLoop = new(
		TaskCreationOptions.RunContinuationsAsynchronously
	);
	private readonly IWtqBus _bus;
	private readonly IWtqWindowService _windowService;
	private WtqWindow? _prev;
	private readonly CancellationTokenSource _cts = new();

	private int _isDisposed;

	public WtqFocusTracker(IWtqBus bus, IWtqWindowService windowService)
	{
		_bus = Guard.Against.Null(bus);
		_windowService = Guard.Against.Null(windowService);
	}

	public override Task StartAsync(CancellationToken ct = default)
	{
		_ = Task.Run(async () =>
		{
			while (!_cts.IsCancellationRequested)
			{
				try
				{
					_log.LogDebug("Updating focussed window state");

					await UpdateAsync(_cts.Token);
				}
				catch (Exception ex)
				{
					_log.LogError(ex, "Error running focus tracker update: {Message}", ex.Message);
				}

				await Task.Delay(333, _cts.Token);
			}

			_endOfLoop.TrySetResult();
		});

		return Task.CompletedTask;
	}

	public override async Task StopAsync(CancellationToken ct = default)
	{
		// Stop update loop.
		await _cts.CancelAsync();

		// Wait for loop to end.
		await _endOfLoop.Task;
	}

	public void Dispose()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_cts.Dispose();
	}

	private static bool IsWtqGui(WtqWindow? w) =>
		w?.Name?.Equals("wtqgui", StringComparison.OrdinalIgnoreCase) ?? false;

	private async Task UpdateAsync(CancellationToken ct = default)
	{
		// Get current foreground window (could be null).
		var curr = await _windowService.GetForegroundWindowAsync(ct).NoCtx();

		if (IsWtqGui(curr) && !IsWtqGui(_prev))
		{
			_log.LogInformation("Focus went to WTQ GUI, suspending hotkey handling");
			_bus.Publish<WtqSuspendHotkeysEvent>();
		}
		else if (!IsWtqGui(curr) && IsWtqGui(_prev))
		{
			_log.LogInformation("Focus returned from WTQ GUI, resuming hotkey handling");
			_bus.Publish<WtqResumeHotkeysEvent>();
		}

		// If the window that has focus now, is not the one that had focus last cycle, focus has changed.
		// Note that both the past- and the future window can be null.
		if (_prev != curr)
		{
			_log.LogInformation(
				"Focus went from window '{LostFocus}' to window {GotFocus})",
				_prev,
				curr
			);

			_bus.Publish(
				new WtqWindowFocusChangedEvent() { GotFocusWindow = curr, LostFocusWindow = _prev }
			);
		}

		// Store for next cycle.
		_prev = curr;
	}
}
