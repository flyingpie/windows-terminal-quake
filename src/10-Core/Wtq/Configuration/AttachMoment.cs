namespace Wtq.Configuration;

/// <summary>
/// When to attach to an app (e.g., when WTQ starts, or on first hotkey press).
/// </summary>
public enum AttachMoment
{
	/// <summary>
	/// Used to detect serialization issues.
	/// </summary>
	[DisplayFlags(IsVisible = false)] // Don't show this in the GUI, it's purely for internal use.
	None = 0,

	/// <summary>
	/// When WTQ starts.
	/// </summary>
	[Display(Name = "On WTQ start")]
	OnWtqStart,

	/// <summary>
	/// The first time a relevant hotkey is pressed.
	/// </summary>
	[Display(Name = "On hotkey press")]
	OnHotkeyPress,
}
