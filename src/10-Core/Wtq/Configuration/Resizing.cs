namespace Wtq.Configuration;

/// <summary>
/// Whether- and when to resize app windows.
/// </summary>
public enum Resizing
{
	/// <summary>
	/// Used for detecting serialization issues.
	/// </summary>
	[DisplayFlags(IsVisible = false)] // Don't show this in the GUI, it's purely for internal use.
	None = 0,

	/// <summary>
	/// Always resize the app window to match the alignment settings.
	/// </summary>
	Always,

	/// <summary>
	/// Never resize the app window, ignoring alignment settings.<br/>
	/// Useful for apps that don't respond well to resizes (seems to be most common with Electron apps).
	/// </summary>
	Never,
}
