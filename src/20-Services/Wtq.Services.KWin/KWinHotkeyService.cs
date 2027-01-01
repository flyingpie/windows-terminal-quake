using Microsoft.Extensions.Options;
using Wtq.Configuration;
using Wtq.Events;

namespace Wtq.Services.KWin;

/// <summary>
/// TODO: DBus-only shortcut registration (we did get listening to key press events working, actual registration proved more difficult).
/// TODO: Fetch known WTQ shortcut names, instead of the fixed index-based names.
/// </summary>
internal sealed class KWinHotkeyService : WtqBackgroundService, IDisposable
{
	/// <summary>
	/// Hotkeys are registered as "shortcuts" in KWin, and they need at least an id, by which they're uniquely identified.<br/>
	/// We're using a prefix for all WTQ-generated shortcuts, so we can easily find them between application restarts and such,
	/// without keeping around state.
	/// </summary>
	private const string WtqShortcutPrefix = "wtq_hotkey";

	private readonly ILogger _log = Log.For<KWinHotkeyService>();
	private readonly WtqSemaphoreSlim _lock = new();

	// Set in constructor.
	private readonly IOptionsMonitor<WtqOptions> _opts;
	private readonly IKWinClient _kwinClient;

	private int _isDisposed;

	/// <summary>
	/// When registering a shortcut with the same id multiple times (in the KWin script),
	/// it seems we're getting key sequence data from the first version.<br/>
	/// <br/>
	/// To work around this, we unregister everything, but use a shortcut id that's
	/// unique across the lifetime of the WTQ process. That solves the problem, basically
	/// by treating shortcut registrations as immutable.
	/// </summary>
	private int _shortcutId;

	public KWinHotkeyService(IOptionsMonitor<WtqOptions> opts, IKWinClient kwinClient, IWtqBus bus)
	{
		_kwinClient = Guard.Against.Null(kwinClient);
		_opts = Guard.Against.Null(opts);
		Guard.Against.Null(bus);

		kwinClient.OnHotkeyPressed(arg => bus.Publish(new WtqHotkeyPressedEvent(arg)));

		// Update registrations every time the settings file is reloaded.
		opts.OnChange(
			(_, _) => _ = Task.Run(async () => await RegisterAllAsync(CancellationToken.None))
		);

		bus.OnEvent<WtqSuspendHotkeysEvent>(async _ =>
			await UnregisterAllAsync(CancellationToken.None)
		);
		bus.OnEvent<WtqResumeHotkeysEvent>(async _ =>
			await RegisterAllAsync(CancellationToken.None)
		);
	}

	public void Dispose()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_lock.Dispose();
	}

	/// <summary>
	/// Register hotkeys on WTQ start.
	/// </summary>
	public override Task StartAsync(CancellationToken ct = default)
	{
		return RegisterAllAsync(ct);
	}

	/// <summary>
	/// Cleanup shortcuts (unless hotkey reset has been disabled).
	/// </summary>
	public override Task StopAsync(CancellationToken ct = default)
	{
		return UnregisterAllAsync(ct);
	}

	public async Task RegisterAllAsync(CancellationToken cancellationToken)
	{
		_log.LogInformation("Registering hotkeys");

		// Make this part thread-safe.
		using var l = await _lock.WaitAsync(cancellationToken);

		// Reset all shortcuts.
		await UnregisterAllAsync(cancellationToken);

		// Global.
		await RegisterGlobalHotkeysAsync(cancellationToken);

		// App-specific.
		await RegisterAppHotkeysAsync(cancellationToken);
	}

	public async Task UnregisterAllAsync(CancellationToken ct = default)
	{
		_log.LogInformation("Unregistering hotkeys");

		// Fetch existing WTQ shortcuts from KWin.
		var shortcutNames = (await _kwinClient.GetShortcutNamesAsync(ct))
			.Where(n => n.StartsWith(WtqShortcutPrefix, StringComparison.OrdinalIgnoreCase))
			.ToArray();

		_log.LogInformation(
			"Existing KWin shortcuts: {Shortcuts}",
			string.Join(", ", shortcutNames)
		);

		foreach (var shortcutName in shortcutNames)
		{
			_log.LogDebug("Unregistering {Name}", shortcutName);
			await _kwinClient.UnregisterShortcutAsync(shortcutName, ct);
		}

		// Some GC-like flush.
		await _kwinClient.CleanUpAsync(ct);
	}

	private async Task RegisterGlobalHotkeysAsync(CancellationToken cancellationToken)
	{
		foreach (var hk in _opts.CurrentValue.Hotkeys)
		{
			// Unique identifier.
			var id = $"{WtqShortcutPrefix}_global_{_shortcutId++}";

			// Descriptive name that shows up in the "Shortcuts" window.
			var name = "WTQ hotkey - Global";

			_log.LogInformation("Registering global hotkey '{Key}' with id '{Id}'", hk, id);

			await _kwinClient.RegisterShortcutAsync(id, name, hk.Sequence, cancellationToken);
		}
	}

	private async Task RegisterAppHotkeysAsync(CancellationToken cancellationToken)
	{
		foreach (var app in _opts.CurrentValue.Apps.OrderBy(a => a.Name))
		{
			var appName = app.Name.ToLowerInvariant();

			foreach (var hk in app.Hotkeys)
			{
				// Unique identifier.
				var id = $"{WtqShortcutPrefix}_app_{appName}_{_shortcutId++}";

				// Descriptive name that shows up in the "Shortcuts" window.
				var name = $"WTQ hotkey - App - {app.Name}";

				_log.LogInformation(
					"Registering app hotkey '{Key}' with id '{Id}', for app '{App}'",
					hk,
					id,
					app
				);

				await _kwinClient.RegisterShortcutAsync(id, name, hk.Sequence, cancellationToken);
			}
		}
	}
}
