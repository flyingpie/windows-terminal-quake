using Wtq.Services.KWin.DBus;
using Wtq.Services.KWin.Dto;
using Wtq.Services.KWin.Exceptions;
using Wtq.Services.KWin.Input;
using Wtq.Services.KWin.Resources;

namespace Wtq.Services.KWin;

/// <summary>
/// Used to interact with the KWin compositor.
/// </summary>
internal sealed class KWinClient : System.IAsyncDisposable, IKWinClient
{
	/// <summary>
	/// Path to a temp directory used to write the wtq.kwin.js script for KWin to pick up.<br/>
	/// We can't statically ship this, as those files are not accessible by KWin when running from within a container, like Flatpak.
	/// </summary>
	private readonly string _pathToTempDir;

	private readonly ILogger _log = Log.For<KWinClient>();

	/// <summary>
	/// Used for thread-safe initialization.
	/// </summary>
	private readonly WtqSemaphoreSlim _initLock = new();

	/// <summary>
	/// Keeps track of hotkey listeners.
	/// </summary>
	private readonly ConcurrentDictionary<Guid, Action<KeySequence>> _onHotkeyPressedHandlers =
		new();

	private readonly WtqDBusConnection _dbus = new();
	private readonly WtqDBusObject _wtqDBusObj = new();

	private bool _isInitialized;
	private int _isDisposed;

	public KWinClient(string pathToTempDir, string id = "a")
	{
		_pathToTempDir = Guard.Against.NullOrWhiteSpace(pathToTempDir);
		DBusServiceName = $"nl.flyingpie.wtq.{id}.svc";

		_wtqDBusObj.OnHotkeyPressed = (arg) =>
		{
			foreach (var h in _onHotkeyPressedHandlers)
			{
				h.Value(arg);
			}
		};
	}

	/// <summary>
	/// Name of the WTQ service as it will be available on DBus.<br/>
	/// This needs to be unique per instance of the KWinClient, so they're distinct on DBus (basically like a host:port).
	/// </summary>
	public string DBusServiceName { get; }

	#region Cursor

	public async Task<Point> GetCursorPosAsync(CancellationToken ct = default)
	{
		return (await SendCommandAsync<KWinPoint>("GET_CURSOR_POS", null, ct)).AsPoint();
	}

	#endregion Cursor

	#region Misc

	public async Task CleanUpAsync(CancellationToken ct = default)
	{
		await InitAsync(ct);

		await _dbus.KWinGlobalAccelComponent.CleanUpAsync();
	}

	#endregion

	#region Screens

	public async Task<KWinSupportInformation> GetSupportInformationAsync(
		CancellationToken ct = default
	)
	{
		await InitAsync(ct);

		var supportInfStr = await _dbus.KWin.SupportInformationAsync();
		return KWinSupportInformation.Parse(supportInfStr);
	}

	#endregion Screens

	#region Shortcuts

	public IDisposable OnHotkeyPressed(Action<KeySequence> handler)
	{
		var id = Guid.NewGuid();

		_onHotkeyPressedHandlers[id] = handler;

		return new DisposableHandle(() => _onHotkeyPressedHandlers.TryRemove(id, out _));
	}

	public async Task RegisterShortcutAsync(
		string name,
		string description,
		KeySequence sequence,
		CancellationToken ct = default
	)
	{
		await SendCommandAsync(
			"REGISTER_HOT_KEY",
			new
			{
				name = name,
				title = description,
				sequence = sequence.ToKWinString(),
				mod = sequence.Modifiers.ToString(),
				keyChar = sequence.KeyChar ?? string.Empty,
				keyCode = sequence.KeyCode.ToString(),
			},
			ct
		);
	}

	public async Task<IReadOnlyList<string>> GetShortcutNamesAsync(CancellationToken ct = default)
	{
		await InitAsync(ct);

		return await _dbus.KWinGlobalAccelComponent.ShortcutNamesAsync();
	}

	public async Task UnregisterShortcutAsync(string shortcutName, CancellationToken ct = default)
	{
		await InitAsync(ct);

		await _dbus.KGlobalAccel.UnregisterAsync("kwin", shortcutName);
	}

	#endregion Shortcuts

	#region Taskbar

	public Task SetTaskbarIconVisibleAsync(
		KWinWindow window,
		bool isVisible,
		CancellationToken ct = default
	)
	{
		return SendCommandAsync(
			"SET_WINDOW_TASKBAR_ICON_VISIBLE",
			new { internalId = window.InternalId, isVisible = ToJsBoolean(isVisible) },
			ct
		);
	}

	#endregion Taskbar

	#region Windows

	public Task BringToForegroundAsync(KWinWindow window, CancellationToken ct = default)
	{
		return SendCommandAsync(
			"BRING_WINDOW_TO_FOREGROUND",
			new { internalId = window.InternalId },
			ct
		);
	}

	public Task<KWinWindow?> GetForegroundWindowAsync(CancellationToken ct = default)
	{
		return SendCommandAsync<KWinWindow?>("GET_FOREGROUND_WINDOW", null, ct);
	}

	public Task<KWinWindow?> GetWindowAsync(KWinWindow window, CancellationToken ct = default)
	{
		return SendCommandAsync<KWinWindow?>(
			"GET_WINDOW",
			new { internalId = window.InternalId },
			ct
		);
	}

	public async Task<ICollection<KWinWindow>> GetWindowListAsync(CancellationToken ct = default)
	{
		return (
			await SendCommandAsync<KWinGetWindowListResponse>("GET_WINDOW_LIST", null, ct)
		).Windows;
	}

	public Task MoveWindowAsync(KWinWindow window, Point location, CancellationToken ct = default)
	{
		return SendCommandAsync(
			"MOVE_WINDOW",
			new
			{
				internalId = window.InternalId,
				x = location.X,
				y = location.Y,
			},
			ct
		);
	}

	public Task PinWindowAsync(KWinWindow window, Rectangle rect, CancellationToken ct = default)
	{
		return SendCommandAsync(
			"PIN_WINDOW",
			new
			{
				internalId = window.InternalId,
				x = rect.X,
				y = rect.Y,
				width = rect.Width,
				height = rect.Height,
			},
			ct
		);
	}

	public Task ResizeWindowAsync(KWinWindow window, Size size, CancellationToken ct = default)
	{
		return SendCommandAsync(
			"RESIZE_WINDOW",
			new
			{
				internalId = window.InternalId,
				width = size.Width,
				height = size.Height,
			},
			ct
		);
	}

	public Task SetWindowAlwaysOnTopAsync(
		KWinWindow window,
		bool isAlwaysOnTop,
		CancellationToken ct = default
	)
	{
		return SendCommandAsync(
			"SET_WINDOW_ALWAYS_ON_TOP",
			new { internalId = window.InternalId, isAlwaysOnTop = ToJsBoolean(isAlwaysOnTop) },
			ct
		);
	}

	public Task SetWindowOpacityAsync(
		KWinWindow window,
		float opacity0to1,
		CancellationToken ct = default
	)
	{
		return SendCommandAsync(
			"SET_WINDOW_OPACITY",
			new { internalId = window.InternalId, opacity = opacity0to1 },
			ct
		);
	}

	public Task UnpinWindowAsync(KWinWindow window, CancellationToken ct = default)
	{
		return SendCommandAsync("UNPIN_WINDOW", new { internalId = window.InternalId }, ct);
	}

	#endregion Windows

	public async ValueTask DisposeAsync()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		// Unregister DBus object.
		await _wtqDBusObj.DisposeAsync();

		// Unload KWin script.
		_log.LogDebug("Unloading KWin script with id '{ScriptId}'", DBusServiceName);
		await _dbus.Scripting.UnloadScriptAsync(DBusServiceName);

		// Disconnect DBus.
		_dbus.Dispose();

		_initLock.Dispose();
	}

	/// <summary>
	/// TODO: Maybe use a custom converter to write booleans as "true" instead of "True" (without quotes).
	/// </summary>
	private static string ToJsBoolean(bool b) => b.ToString().ToLowerInvariant();

	private async Task InitAsync(CancellationToken ct = default)
	{
		// See if we're already initialized.
		if (_isInitialized)
		{
			_log.LogTrace("Already initialized");
			return;
		}

		// Take a lock so we do this thread-safe.
		using var d = await _initLock.WaitAsync(ct);

		// See if another thread initialized while this one was waiting.
		if (_isInitialized)
		{
			_log.LogTrace("Already initialized 2");
			return;
		}

		// Connect to DBus.
		try
		{
			_log.LogInformation("Connecting to DBus");
			await _dbus.ConnectAsync(ct);
		}
		catch (Exception ex)
		{
			throw new KWinException($"Error connecting to DBus: '{ex.Message}'", ex);
		}

		// Register DBus object.
		try
		{
			await _dbus.RegisterServiceAsync(DBusServiceName, _wtqDBusObj, ct);
		}
		catch (Exception ex)
		{
			throw new KWinException($"Error registering WTQ DBus object: '{ex.Message}'", ex);
		}

		// Load KWin script.
		try
		{
			await LoadScriptAsync(ct);
		}
		catch (Exception ex)
		{
			throw new KWinException($"Error loading KWin script: '{ex.Message}'", ex);
		}

		_isInitialized = true;
	}

	/// <summary>
	/// Sends the wtq.kwin.js script to KWin and starts it, which we use
	/// to send commands to KWin for which no DBus endpoints exist.
	/// </summary>
	private async Task LoadScriptAsync(CancellationToken ct = default)
	{
		// Construct path to where we're gonna put the KWin JS file.
		// This is at a temp location that can be read by KWin, even if we're running in a container (i.e. Flatpak).
		// The ".js" extension is mostly so we can easily see what kind of file it is on disk.
		var pathToJs = Path.GetFullPath(Path.Combine(_pathToTempDir, DBusServiceName + ".js"));

		// Load KWin script.
		// Note that we're copying the KWin script to the cache dir, as that will be available
		// to both the host and the sandbox, in the case we're running as a Flatpak.
		// For non-Flatpak, we could use the path to the KWin script directly,
		// but that cannot be seen by KWin since KWin can't see in our sandbox.
		_log.LogDebug("Writing KWin script to '{Path}'", pathToJs);

		// Replace placeholders in KWin script.
		var wtqKwinJs = _Resources
			.wtq_kwin_js
			// DBus service name.
			.Replace("__WTQ_DBUS_SERVICE_NAME__", DBusServiceName);

		await File.WriteAllTextAsync(pathToJs, wtqKwinJs, ct);

		// Make sure the script hasn't been loaded yet.
		if (await _dbus.Scripting.IsScriptLoadedAsync(DBusServiceName))
		{
			await _dbus.Scripting.UnloadScriptAsync(DBusServiceName);
		}

		_log.LogDebug("Loading KWin script from path '{Path}'", pathToJs);

		// Send script to KWin.
		await _dbus.Scripting.LoadScriptAsync(pathToJs, DBusServiceName);

		// Tell KWin to load the script.
		await _dbus.Scripting.StartAsync();
	}

	/// <summary>
	/// Version of SendCommandAsync with no return value.
	/// </summary>
	private async Task SendCommandAsync(
		string commandType,
		object? parameters,
		CancellationToken ct = default
	) => await SendCommandAsync<object>(commandType, parameters, ct);

	/// <summary>
	/// Sends a command to the WTQ KWin script and returns its response.
	/// </summary>
	private async Task<TResult> SendCommandAsync<TResult>(
		string commandType,
		object? parameters,
		CancellationToken ct = default
	)
	{
		await InitAsync(ct);

		return await _wtqDBusObj.SendCommandAsync<TResult>(
			new CommandInfo(commandType) { Params = parameters },
			ct
		);
	}
}
