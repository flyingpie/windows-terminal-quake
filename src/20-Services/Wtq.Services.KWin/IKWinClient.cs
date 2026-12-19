using Wtq.Services.KWin.Dto;

namespace Wtq.Services.KWin;

/// <summary>
/// High-level interface to the KWin compositor.
/// </summary>
public interface IKWinClient
{
	Action<KeySequence>? OnHotkeyPressed { get; set; }

	#region Cursor

	Task<Point> GetCursorPosAsync(CancellationToken ct = default);

	#endregion Cursor

	#region Misc

	Task CleanUpAsync(CancellationToken ct = default);

	#endregion

	#region Screens

	Task<KWinSupportInformation> GetSupportInformationAsync(CancellationToken ct = default);

	#endregion

	#region Shortcuts

	Task<IReadOnlyList<string>> GetShortcutNamesAsync(CancellationToken ct = default);

	Task RegisterShortcutAsync(
		string name,
		string description,
		KeySequence sequence,
		CancellationToken ct = default
	);

	Task UnregisterShortcutAsync(string shortcutName, CancellationToken ct = default);

	#endregion Shortcuts

	#region Taskbar

	Task SetTaskbarIconVisibleAsync(
		KWinWindow window,
		bool isVisible,
		CancellationToken ct = default
	);

	#endregion Taskbar

	#region Windows

	Task BringToForegroundAsync(KWinWindow window, CancellationToken ct = default);

	Task<KWinWindow?> GetForegroundWindowAsync(CancellationToken ct = default);

	Task<KWinWindow?> GetWindowAsync(KWinWindow window, CancellationToken ct = default);

	Task<ICollection<KWinWindow>> GetWindowListAsync(CancellationToken ct = default);

	Task MoveWindowAsync(KWinWindow window, Point location, CancellationToken ct = default);

	Task PinWindowAsync(KWinWindow window, Rectangle rect, CancellationToken ct = default);

	Task ResizeWindowAsync(KWinWindow window, Size size, CancellationToken ct = default);

	Task SetWindowAlwaysOnTopAsync(
		KWinWindow window,
		bool isAlwaysOnTop,
		CancellationToken ct = default
	);

	Task SetWindowOpacityAsync(KWinWindow window, float opacity, CancellationToken ct = default);

	Task UnpinWindowAsync(KWinWindow window, CancellationToken ct = default);

	#endregion Windows
}
