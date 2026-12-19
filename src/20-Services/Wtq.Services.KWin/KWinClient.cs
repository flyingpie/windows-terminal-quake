using Wtq.Services.KWin.DBus;
using Wtq.Services.KWin.DBus.Generated;
using Wtq.Services.KWin.Dto;
using Wtq.Services.KWin.Input;
using Wtq.Services.KWin.Resources;
using Wtq.Services.KWin.Scripting;

namespace Wtq.Services.KWin;

/// <summary>
/// Used to interact with the KWin compositor.
/// </summary>
internal sealed class KWinClient : IDisposable, IKWinClient
{
	private readonly string _pathToTempDir;
	private readonly ILogger _log = Log.For<KWinClient>();

	private readonly WtqSemaphoreSlim _initLock = new();

	private readonly WtqDBusConnection _dbus;
	private readonly WtqDBusObject _wtqBusObj;

	private KGlobalAccel _kGlobalAccel = null!;
	private Component _kwinComponent = null!;

	private Guid _kwinClientInstance = Guid.CreateVersion7();

	private string _dbusServiceName = "nl.flyingpie.wtq.{TODO}";

	// private string _kwinPluginName;

	private bool _isInitialized;
	private int _isDispose;

	public KWinClient(string pathToTempDir)
	{
		_pathToTempDir = Guard.Against.NullOrWhiteSpace(pathToTempDir);
		// _dbus = Guard.Against.Null(dbus);
		// _wtqBusObj = Guard.Against.Null(wtqBusObj);
	}

	public Action<KeySequence>? OnHotkeyPressed
	{
		get => _wtqBusObj.OnHotkeyPressed;
		set => _wtqBusObj.OnHotkeyPressed = value;
	}

	#region Cursor

	public async Task<Point> GetCursorPosAsync(CancellationToken ct = default)
	{
		return (await _wtqBusObj.SendCommandAsync("GET_CURSOR_POS", null, ct))
			.GetParamsAs<KWinPoint>()
			.ToPoint();
	}

	#endregion Cursor

	#region Misc

	public async Task CleanUpAsync(CancellationToken ct = default)
	{
		await InitAsync(ct);

		await _kwinComponent.CleanUpAsync().NoCtx();
	}

	#endregion

	#region Screens

	public async Task<KWinSupportInformation> GetSupportInformationAsync(
		CancellationToken ct = default
	)
	{
		var kwin = await _dbus.GetKWinAsync().NoCtx();

		var supportInfStr = await kwin.SupportInformationAsync().NoCtx();

		return KWinSupportInformation.Parse(supportInfStr);
	}

	#endregion Screens

	#region Shortcuts

	public async Task RegisterShortcutAsync(
		string name,
		string description,
		KeySequence sequence,
		CancellationToken ct = default
	)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
				new("REGISTER_HOT_KEY")
				{
					Params = new
					{
						name = name,
						title = description,
						sequence = sequence.ToKWinString(),
						mod = sequence.Modifiers.ToString(),
						keyChar = sequence.KeyChar ?? string.Empty,
						keyCode = sequence.KeyCode.ToString(),
					},
				},
				ct
			)
			.NoCtx();
	}

	public async Task<IReadOnlyList<string>> GetShortcutNamesAsync(CancellationToken ct = default)
	{
		return await _kwinComponent.ShortcutNamesAsync();
	}

	public async Task UnregisterShortcutAsync(string shortcutName, CancellationToken ct = default)
	{
		await _kGlobalAccel.UnregisterAsync("kwin", shortcutName);
	}

	#endregion Shortcuts

	#region Taskbar

	public async Task SetTaskbarIconVisibleAsync(
		KWinWindow window,
		bool isVisible,
		CancellationToken ct = default
	)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
				"SET_WINDOW_TASKBAR_ICON_VISIBLE",
				new { internalId = window.InternalId, isVisible = JsUtils.ToJsBoolean(isVisible) },
				ct
			)
			.NoCtx();
	}

	#endregion Taskbar

	#region Windows

	public async Task BringToForegroundAsync(KWinWindow window, CancellationToken ct = default)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
				"BRING_WINDOW_TO_FOREGROUND",
				new { internalId = window.InternalId },
				ct
			)
			.NoCtx();
	}

	public async Task<KWinWindow?> GetForegroundWindowAsync(CancellationToken ct = default)
	{
		return (
			await _wtqBusObj.SendCommandAsync("GET_FOREGROUND_WINDOW", null, ct)
		).GetParamsAs<KWinWindow>();
	}

	public async Task<KWinWindow?> GetWindowAsync(KWinWindow window, CancellationToken ct = default)
	{
		var resp = await _wtqBusObj
			.SendCommandAsync("GET_WINDOW", new { internalId = window.InternalId }, ct)
			.NoCtx();

		return resp.GetParamsAs<KWinWindow>();
	}

	public async Task<ICollection<KWinWindow>> GetWindowListAsync(CancellationToken ct = default)
	{
		var resp = await _wtqBusObj.SendCommandAsync("GET_WINDOW_LIST", null, ct).NoCtx();

		return resp.GetParamsAs<KWinGetWindowListResponse>().Windows;
	}

	public async Task MoveWindowAsync(
		KWinWindow window,
		Point location,
		CancellationToken ct = default
	)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
				"MOVE_WINDOW",
				new
				{
					internalId = window.InternalId,
					x = location.X,
					y = location.Y,
				},
				ct
			)
			.NoCtx();
	}

	public async Task PinWindowAsync(
		KWinWindow window,
		Rectangle rect,
		CancellationToken ct = default
	)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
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
			)
			.NoCtx();
	}

	public async Task ResizeWindowAsync(
		KWinWindow window,
		Size size,
		CancellationToken ct = default
	)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
				"RESIZE_WINDOW",
				new
				{
					internalId = window.InternalId,
					width = size.Width,
					height = size.Height,
				},
				ct
			)
			.NoCtx();
	}

	public async Task SetWindowAlwaysOnTopAsync(
		KWinWindow window,
		bool isAlwaysOnTop,
		CancellationToken ct = default
	)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
				"SET_WINDOW_ALWAYS_ON_TOP",
				new
				{
					internalId = window.InternalId,
					isAlwaysOnTop = JsUtils.ToJsBoolean(isAlwaysOnTop),
				},
				ct
			)
			.NoCtx();
	}

	public async Task SetWindowOpacityAsync(
		KWinWindow window,
		float opacity,
		CancellationToken ct = default
	)
	{
		_ = await _wtqBusObj
			.SendCommandAsync(
				"SET_WINDOW_OPACITY",
				new { internalId = window.InternalId, opacity = opacity },
				ct
			)
			.NoCtx();
	}

	public async Task UnpinWindowAsync(KWinWindow window, CancellationToken ct = default)
	{
		_ = await _wtqBusObj
			.SendCommandAsync("UNPIN_WINDOW", new { internalId = window.InternalId }, ct)
			.NoCtx();
	}

	#endregion Windows

	public void Dispose() { }

	////////////////

	private async Task InitAsync(CancellationToken ct = default)
	{
		// See if we're already initialized.
		if (_isInitialized)
		{
			return;
		}

		// Take a lock so we do this thread-safe.
		using var d = await _initLock.WaitAsync(ct);

		// See if another thread initialized while this one was waiting.
		if (_isInitialized)
		{
			return;
		}

		// TODO: INIT

		// DBus
		var kwinService = await _dbus.GetKWinServiceAsync().NoCtx();
		_kGlobalAccel = kwinService.CreateKGlobalAccel("/kglobalaccel");
		_kwinComponent = kwinService.CreateComponent("/component/kwin");

		// Register DBus object
		await RegisterDBusServiceAsync();

		// Load KWin script
		await LoadScriptAsync();

		//////////

		// _dbus = new DBusConnection();

		//////////

		//////////

		_isInitialized = true;
	}

	private async Task RegisterDBusServiceAsync()
	{
		// Register this object as a DBus service.
		await _dbus.RegisterServiceAsync(_dbusServiceName, _wtqBusObj).NoCtx();

		// _script = await _scriptService.LoadScriptAsync(_pathToWtqKwinJsCache).NoCtx();
		await LoadScriptAsync();
	}

	private async Task<KWinScript> LoadScriptAsync(CancellationToken ct = default)
	{
		var pathToWtqKwinJs = Path.Combine(_pathToTempDir, "wtq.kwin.js");

		// Load KWin script.
		// Note that we're copying the KWin script to the cache dir, as that will be available to both the host and the sandbox, in the case we're running as a Flatpak.
		// For non-Flatpak, we could use the path to the KWin script directly, but that cannot be seen by KWin since KWin can't see in our sandbox.
		_log.LogDebug("Writing KWin script to '{Dst}'", pathToWtqKwinJs);

		await File.WriteAllTextAsync(pathToWtqKwinJs, _Resources.wtq_kwin_js, ct);

		return await LoadScriptAsync(pathToWtqKwinJs, ct);
	}

	private async Task<KWinScript> LoadScriptAsync(string path, CancellationToken ct = default)
	{
		Guard.Against.NullOrWhiteSpace(path);

		path = Path.GetFullPath(path);

		// TODO: Use hash as script id.
		var id = Path.GetFileName(path);

		var scr = await _dbus.GetScriptingAsync().NoCtx();

		if (await scr.IsScriptLoadedAsync(id).NoCtx())
		{
			await scr.UnloadScriptAsync(id).NoCtx();
		}

		_log.LogDebug("Loading KWin script from path '{Path}'", path);

		if (!File.Exists(path))
		{
			throw new WtqException($"No such script file at path '{path}'.");
		}

		await scr.LoadScriptAsync(path, id).NoCtx();
		await scr.StartAsync().NoCtx();

		return new KWinScript(() => scr.UnloadScriptAsync(id));
	}
}
