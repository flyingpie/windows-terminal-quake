using Wtq.Services;

namespace Wtq;

/// <summary>
/// An "app" represents a single window that can be toggled (such as Windows Terminal).<br/>
/// <br/>
/// Some traits of an "app":
/// - It is defined through the WTQ settings;
/// - It tracks its own state;
/// - It does not necessarily have a window attached;
/// - It can start a process, if configured as such;
/// - It has methods to do actions like open/close the window, set opacity, etc.
/// </summary>
public sealed class WtqApp : System.IAsyncDisposable
{
	private readonly WtqSemaphoreSlim _updateLock = new(1, 1);

	private readonly ILogger _log;

	private readonly Func<WtqAppOptions> _optionsAccessor;
	private readonly IWtqAppToggleService _toggler;
	private readonly IWtqScreenInfoProvider _screenInfoProvider;
	private readonly IWtqWindowResolver _windowResolver;

	private readonly Dictionary<Rectangle, Rectangle> _prevPositions = [];
	private Point? _lastLoc;
	private int _isDisposed;

	public WtqApp(
		IWtqAppToggleService toggler,
		IWtqScreenInfoProvider screenInfoProvider,
		IWtqWindowResolver windowResolver,
		Func<WtqAppOptions> optionsAccessor,
		string name
	)
	{
		_log = Log.For($"{GetType()}|{name}");

		_windowResolver = Guard.Against.Null(windowResolver);
		_toggler = Guard.Against.Null(toggler);
		_screenInfoProvider = Guard.Against.Null(screenInfoProvider);
		_optionsAccessor = Guard.Against.Null(optionsAccessor);

		Name = Guard.Against.NullOrWhiteSpace(name);
	}

	/// <summary>
	/// Whether an active process is being tracked by this app instance.
	/// </summary>
	public Task<bool> IsAttachedAsync() => _window?.IsValidAsync() ?? Task.FromResult(false);

	public async Task<bool> IsOnCurrentVirtualDesktopAsync()
	{
		return await _window.IsOnCurrentVirtualDesktopAsync();
	}

	public async Task MoveToCurrentVirtualDesktopAsync()
	{
		await _window.MoveToCurrentVirtualDesktopAsync();
	}

	/// <summary>
	/// Whether the app is currently toggled onto the screen.<br/>
	/// An app is considered "open" if it is visible on any screens.
	/// </summary>
	public async Task<bool> IsOpenAsync()
	{
		if (!await IsAttachedAsync())
		{
			return false;
		}

		var rect = await GetWindowRectAsync();
		var screens = await _screenInfoProvider.GetScreenRectsAsync();

		// See if the app window is overlapping with any screen, have a little margin so we ignore
		foreach (var scr in screens)
		{
			var area = Rectangle.Intersect(scr, rect);
			var overlap = area.Area();

			if (overlap > 50f)
			{
				_log.LogInformation(
					"App is on screen {Screen}, with an overlap of {Overlap} ({Area})",
					scr,
					overlap,
					area
				);

				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The name of the app, as configured in the settings file.<br/>
	/// Used for logging purposes, and correlating across configuration changes.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Returns the <see cref="WtqAppOptions"/> associated with this app.
	/// </summary>
	public WtqAppOptions Options => _optionsAccessor();

	/// <summary>
	/// The <see cref="WtqWindow"/> that is tracked by this app (if any).
	/// </summary>
	private WtqWindow? _window;

	/// <summary>
	/// Attempt to attach to an app, optionally starting a new process, depending on app settings.
	/// </summary>
	public async Task<bool> AttachAsync()
	{
		if (await IsAttachedAsync())
		{
			_log.LogDebug(
				"Window handle '{Window}' for app '{App}' is still active, skipping update",
				_window,
				this
			);
			return true;
		}

		// If we don't have a window handle, see if we can get one.
		_log.LogDebug("No window attached to app {App}, asking window resolver for one now", this);

		// Ask the window resolver for a new handle.
		var window = await _windowResolver.GetWindowHandleAsync(Options);

		// Log a warning if we don't have a window handle at this point.
		if (window == null)
		{
			_log.LogDebug("No window found for app '{App}'", Options);
			return false;
		}

		// We didn't have a window handle when we got into this method, but we have one now,
		// so attach to the newly acquired handle.
		_log.LogInformation("Got window for app {App}, attaching", this);

		_log.LogInformation("Attaching to window handle '{Window}' for app '{App}'", window, this);

		_window = window;

		// Ask window to update its state.
		// await UpdateAsync();

		// Move the window off the screen ASAP (e.g. without animating).
		await CloseAsync(ToggleModifiers.Instant);

		return true;
	}

	/// <summary>
	/// Toggle the app off the screen.
	/// </summary>
	public async Task CloseAsync(ToggleModifiers mods = ToggleModifiers.None)
	{
		if (!await IsOpenAsync())
		{
			return;
		}

		if (!await IsAttachedAsync())
		{
			_log.LogWarning("Attempted to close inactive app {App}", this);
			return;
		}

		_log.LogInformation("Closing app '{App}'", this);

		// Move window off-screen.
		await _toggler.ToggleOffAsync(this, mods);

		await UpdateAsync();
	}

	public async ValueTask DisposeAsync()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		// TODO: Add ability to close attached processes when app closes.
		if (!await IsAttachedAsync())
		{
			_log.LogDebug("App is not attached, not doing anything for cleanup");
			return;
		}

		// Reset window location & size.
		await ResetLocationAndSizeAsync();

		// Reset app props.
		await ResetPropsAsync();

		_updateLock.Dispose();
	}

	/// <summary>
	/// Returns the position of the app, last time it was sent to the screen identified by the specified screen.<br/>
	/// Returns null if the app hasn't been on that screen yet (as far as WTQ knows at least).
	/// </summary>
	public Rectangle? GetPrevPosition(Rectangle screen)
	{
		return _prevPositions.TryGetValue(screen, out var wnd) ? wnd : null;
	}

	public async Task<bool> IsWindowAsync(WtqWindow window)
	{
		return _window == window;
	}

	/// <summary>
	/// Updates the position the window has/should have on the specified screen.
	/// </summary>
	public void SetPrevPosition(Rectangle screen, Rectangle window)
	{
		if (!screen.Contains(window))
		{
			_log.LogWarning(
				"Attempted to store previous position for screen '{Screen}' and window '{Window}', while screen did not contain window",
				screen,
				window
			);
			return;
		}

		_prevPositions[screen] = window;
	}

	/// <summary>
	/// Returns the rectangle of the screen that the app is on.<br/>
	/// Uses the top-left corner of the app window to look for the corresponding screen,
	/// which is useful to keep in mind when using multiple screens.
	/// </summary>
	public async Task<Rectangle> GetScreenRectAsync()
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		_log.LogDebug("Looking for current screen rect for app {App}", this);

		// Get all screen rects.
		var screenRects = await _screenInfoProvider.GetScreenRectsAsync();

		// Get window rect of this app.
		var windowRect = await GetWindowRectAsync();

		// Look for screen rect that contains the left-top corner of the app window.
		// TODO: Use screen with largest overlap instead?
		foreach (var screenRect in screenRects)
		{
			if (screenRect.Contains(windowRect.Location))
			{
				_log.LogDebug("Got screen {Screen}, for app {App}", screenRect, this);
				return screenRect;
			}

			_log.LogDebug("Screen {Screen} does NOT contain app {App}", screenRect, this);
		}

		_log.LogWarning(
			"Could not find screen for app {App} ({Rectangle}), returning primary screen",
			this,
			windowRect
		);

		return await _screenInfoProvider.GetPrimaryScreenRectAsync();
	}

	public async Task<Rectangle> GetWindowRectAsync()
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		return await _window.GetWindowRectAsync();
	}

	public async Task MoveWindowAsync(Point location)
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		await _window.UnpinAsync();
		await _window.SetLocationAsync(location);

		_lastLoc = location;
	}

	public async Task<bool> OpenAsync(ToggleModifiers mods = ToggleModifiers.None)
	{
		if (!IsOptionsValid())
		{
			return false;
		}

		_log.LogInformation("Opening app '{App}'", this);

		if (await IsOpenAsync())
		{
			_log.LogWarning("App '{App}' is already open, skipping further actions", this);
			return false;
		}

		await AttachAsync();

		// If we are not attached to any window, stop the "Open" action, as we don't have anything to open.
		if (!await IsAttachedAsync())
		{
			_log.LogWarning("App '{App}' is not attached, skipping further action", this);
			return false;
		}

		// Make sure the app has focus.
		await _window.BringToForegroundAsync();

		// Move app onto screen.
		await _toggler.ToggleOnAsync(this, mods);

		// IsOpen = true;

		await UpdateAsync();

		return true;
	}

	public async Task BringToForegroundAsync()
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		await _window.BringToForegroundAsync();
	}

	public async Task<bool> HasFocusAsync()
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		return await _window.HasFocusAsync();
	}

	public async Task ResizeWindowAsync(Size size)
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		await _window.SetSizeAsync(size);
	}

	public async Task SetPinnedAsync(Rectangle rect)
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		await _window.SetPinnedAsync(rect);
	}

	public async Task UnpinAsync()
	{
		if (!await IsAttachedAsync())
		{
			throw new InvalidOperationException($"App '{this}' does not have a process attached.");
		}

		await _window.UnpinAsync();
	}

	public override string ToString() => Name;

	/// <summary>
	/// Updates the state of the <see cref="WtqApp"/> object to reflect running processes on the system.
	/// </summary>
	public async Task UpdateAsync()
	{
		// Make sure app options are valid.
		if (!IsOptionsValid())
		{
			return;
		}

		// Check that if we have a process handle, the process is still active.
		if (!await IsAttachedAsync())
		{
			return;
		}

		// Thread-safety.
		using var l = await _updateLock.Wait15SecondsAsync();

		// Ask window to update its state first.
		await (_window?.UpdateAsync() ?? Task.CompletedTask);

		// Apply configure props, such as taskbar icon visibility and transparency.
		await UpdateWindowPropsAsync();
	}

	/// <summary>
	/// App windows can sometimes move around the screen due to external interaction.<br/>
	/// For example, when the screen resolution changes, a monitor is (dis)connected, or when the shell restarts.<br/>
	/// <br/>
	/// Compares the current location of the app window, to the one we last set it to.<br/>
	/// If they don't match, moves it back to where we last put it.
	/// </summary>
	private async Task CheckAndRestoreWindowRectAsync(WtqWindow window, Point lastLoc)
	{
		if (!await IsAttachedAsync())
		{
			return;
		}

		// Fetch current window location.
		var rect = await window.GetWindowRectAsync();

		// Check the distance between where we last left the window, and where it is now.
		var dist = rect.Location.DistanceTo(lastLoc);

		// Allow a little bit of drift, but restore location when the distance gets too large.
		if (dist > 10)
		{
			_log.LogWarning(
				"Window seems to have moved externally, restoring position (moved from {LastLoc} to {CurrentLoc}, distance of {Distance})",
				lastLoc,
				rect,
				dist
			);

			// Have the toggle re-do the toggling, with the current (possibly changed) screen setup.
			if (await IsOpenAsync())
			{
				await _toggler.ToggleOnAsync(this, ToggleModifiers.Instant);
			}
			else
			{
				await _toggler.ToggleOffAsync(this, ToggleModifiers.Instant);
			}
		}
	}

	/// <summary>
	/// Updates app properties such as taskbar icon visibility and opacity.
	/// </summary>
	private async Task UpdateWindowPropsAsync()
	{
		if (!await IsAttachedAsync())
		{
			return;
		}

		// Maintain WTQ-managed position.
		if (Options.GetMaintainPositionAndSize() && _lastLoc != null)
		{
			await CheckAndRestoreWindowRectAsync(_window, _lastLoc.Value);
		}

		// Always on top.
		await _window.SetAlwaysOnTopAsync(Options.GetAlwaysOnTop());

		// Opacity.
		await _window.SetTransparencyAsync(Options.GetOpacity());

		// Window Title.
		var title = Options.WindowTitleOverride;
		if (!string.IsNullOrWhiteSpace(title))
		{
			await _window.SetWindowTitleAsync(title);
		}

		// Taskbar icon visibility.
		switch (Options.GetTaskbarIconVisibility())
		{
			case TaskbarIconVisibility.AlwaysHidden:
				await _window.SetTaskbarIconVisibleAsync(false);
				break;
			case TaskbarIconVisibility.AlwaysVisible:
				await _window.SetTaskbarIconVisibleAsync(true);
				break;
			case TaskbarIconVisibility.WhenAppVisible:
				await _window.SetTaskbarIconVisibleAsync(await IsOpenAsync());
				break;
			default:
				await _window.SetTaskbarIconVisibleAsync(true);
				break;
		}
	}

	/// <summary>
	/// Resets app properties such as taskbar icon visibility and opacity.
	/// </summary>
	private async Task ResetPropsAsync()
	{
		if (!await IsAttachedAsync())
		{
			return;
		}

		// Restore "always on top" state.
		await _window.SetAlwaysOnTopAsync(false);

		// Restore taskbar icon visibility.
		await _window.SetTaskbarIconVisibleAsync(true);

		// Restore opacity.
		await _window.SetTransparencyAsync(100);
	}

	/// <summary>
	/// Moves window back to the center of a screen, and resets to a (hopefully) convenient size.
	/// </summary>
	private async Task ResetLocationAndSizeAsync()
	{
		// Get the screen with the cursor, to move the window to.
		var scr = await _screenInfoProvider.GetScreenWithCursorAsync();

		// Calculate a convenient target location & size for the window.
		var dstSize = scr.Size.MultiplyF(.9f);
		var dstLoc = dstSize.CenterInRectangle(scr);

		_log.LogInformation(
			"Resetting window location to {Location} and size to {Size}",
			dstLoc,
			dstSize
		);

		// Move first.
		await MoveWindowAsync(dstLoc);

		// ...then resize, since in some cases (at least on KWin), we can only resize visible windows it seems.
		await ResizeWindowAsync(dstSize);
	}

	private bool IsOptionsValid()
	{
		if (Options.IsValid)
		{
			return true;
		}

		_log.LogWarning(
			"Options for app {App} not valid. Please check settings, and/or the GUI for suggestions",
			this
		);

		return false;
	}
}
