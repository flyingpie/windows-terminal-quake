namespace Wtq.Services;

/// <summary>
/// Runs in the background, keeping track of what window has focus.<br/>
/// Fires <see cref="WtqWindowFocusChangedEvent"/> events when focus changes from window to the next.
/// </summary>
///
/// - background service to keep polling fg app
public sealed class WtqFocusTracker : WtqBackgroundService
{
	private readonly IWtqBus _bus;
	private readonly IWtqWindowService _windowService;
	private readonly ILogger _log = Log.For<WtqFocusTracker>();
	private readonly IWtqBus bus;
	private WtqWindow? _prev;
	private readonly CancellationTokenSource _cts = new();

	public WtqFocusTracker(IWtqBus bus, IWtqWindowService windowService)
	{
		this.bus = bus;
		_bus = Guard.Against.Null(bus);
		_windowService = Guard.Against.Null(windowService);
	}

	protected override Task OnStartAsync(CancellationToken cancellationToken)
	{
		_ = Task.Run(async () =>
		{
			static bool IsWtqGui(WtqWindow? w) =>
				w?.Name?.Equals("wtqgui", StringComparison.OrdinalIgnoreCase) ?? false;

			while (!_cts.Token.IsCancellationRequested)
			{
				// Get current foreground window (could be null).
				var curr = await _windowService.GetForegroundWindowAsync(cancellationToken).NoCtx();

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
					_log.LogDebug(
						"Focus went from window '{LostFocus}' to window {GotFocus})",
						_prev,
						curr
					);

					bus.Publish(
						new WtqWindowFocusChangedEvent()
						{
							GotFocusWindow = curr,
							LostFocusWindow = _prev,
						}
					);
				}

				// Store for next cycle.
				_prev = curr;

				await Task.Delay(333, _cts.Token);
			}
		});

		return Task.CompletedTask;
	}
}
