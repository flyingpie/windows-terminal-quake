using Wtq.Services.KWin.Dto;

namespace Wtq.Services.KWin;

/// <summary>
/// High-level interface to the KWin compositor.
/// </summary>
public interface IKWinClient
{
	#region Cursor

	/// <summary>
	/// Returns a point with X- and Y coords of where the cursor is.<br/>
	/// Note that the coords are relative to the primary screen, and hence can be negative.
	/// </summary>
	Task<Point> GetCursorPosAsync(CancellationToken ct = default);

	#endregion Cursor

	#region Misc

	/// <summary>
	/// Does some cleanup after removing global shortcuts.
	/// </summary>
	Task CleanUpAsync(CancellationToken ct = default);

	#endregion

	#region Screens

	/// <summary>
	/// Returns information about the compositor, including active screens.
	/// </summary>
	Task<KWinSupportInformation> GetSupportInformationAsync(CancellationToken ct = default);

	#endregion

	#region Shortcuts

	/// <summary>
	/// Add a handler to be called when a registered hotkey is pressed.<br/>
	/// The specific hotkey that was pressed is passed back as arguments.
	/// </summary>
	IDisposable OnHotkeyPressed(Action<KeySequence> handler);

	/// <summary>
	/// Returns a list of registered global shortcuts.<br/>
	/// Note that these are all global shortcuts, not just the ones registered by WTQ.
	/// </summary>
	Task<IReadOnlyList<string>> GetShortcutNamesAsync(CancellationToken ct = default);

	/// <summary>
	/// Register a global shortcut with KWin, to notify us when pressed.<br/>
	/// </summary>
	/// Handling of the pressed hotkeys is done through <see cref="OnHotkeyPressed(Action{KeySequence})"/>.
	Task RegisterShortcutAsync(
		string name,
		string description,
		KeySequence sequence,
		CancellationToken ct = default
	);

	/// <summary>
	/// Remove a registered hotkey, so it no longer sends pressed events.
	/// </summary>
	Task UnregisterShortcutAsync(string shortcutName, CancellationToken ct = default);

	#endregion Shortcuts

	#region Taskbar

	/// <summary>
	/// Sets whether a window's icon is visible on the desktop taskbar.<br/>
	/// Used to hide icons when their window is not on screen (depending on user configuration).
	/// </summary>
	Task SetTaskbarIconVisibleAsync(
		KWinWindow window,
		bool isVisible,
		CancellationToken ct = default
	);

	#endregion Taskbar

	#region Windows

	/// <summary>
	/// Sets a window to be on the "foreground", meaning it has input focus.
	/// </summary>
	Task BringToForegroundAsync(KWinWindow window, CancellationToken ct = default);

	/// <summary>
	/// Returns which window currently has focus, or null if no such window was found.
	/// </summary>
	Task<KWinWindow?> GetForegroundWindowAsync(CancellationToken ct = default);

	/// <summary>
	/// Returns information about the specified window, such as its position and size.
	/// TODO: Kinda weird that we're expecting an entire KWinWindow as parameter, while we only need an internal window id.
	/// </summary>
	Task<KWinWindow?> GetWindowAsync(KWinWindow window, CancellationToken ct = default);

	/// <summary>
	/// Returns a list of windows currently known by the compositor.
	/// </summary>
	Task<ICollection<KWinWindow>> GetWindowListAsync(CancellationToken ct = default);

	/// <summary>
	/// Sets the location of a window.
	/// </summary>
	Task MoveWindowAsync(KWinWindow window, Point location, CancellationToken ct = default);

	/// <summary>
	/// Fixes a window position to a specific location, until unpinned.<br/>
	/// This is used to keep a window at a certain location, especially when it's outside of the visible screen canvas.<br/>
	/// In such cases, KWin may decided to push the window back on screen, since it's normally weird to have that happen.
	/// </summary>
	Task PinWindowAsync(KWinWindow window, Rectangle rect, CancellationToken ct = default);

	/// <summary>
	/// Sets the size of a window.
	/// </summary>
	Task ResizeWindowAsync(KWinWindow window, Size size, CancellationToken ct = default);

	/// <summary>
	/// Sets a window to always be above others ("Keep Above Others" in Plasma).
	/// </summary>
	Task SetWindowAlwaysOnTopAsync(
		KWinWindow window,
		bool isAlwaysOnTop,
		CancellationToken ct = default
	);

	/// <summary>
	/// Makes a window translucent. Value from 0 to 1.
	/// </summary>
	Task SetWindowOpacityAsync(
		KWinWindow window,
		float opacity0to1,
		CancellationToken ct = default
	);

	/// <summary>
	/// Releases a pinned window so it can be moved again. Note that includes movement by KWin itself.
	/// </summary>
	Task UnpinWindowAsync(KWinWindow window, CancellationToken ct = default);

	#endregion Windows
}
