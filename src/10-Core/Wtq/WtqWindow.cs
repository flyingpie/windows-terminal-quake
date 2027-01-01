using System.Reflection;

namespace Wtq;

/// <summary>
/// Represents a single application window, provides information about it such as position and size, and allows operations such as moving and setting opacity.
/// </summary>
public abstract partial class WtqWindow : IEquatable<WtqWindow>, IEqualityComparer<WtqWindow>
{
	private readonly List<PropertyInfo> _canBeFilteredOnProps;

	protected WtqWindow()
	{
		// Build a list of properties that can be filtered on, so we don't have to do this when actually matching.
		_canBeFilteredOnProps = GetType()
			.GetProperties()
			.Where(p => p.GetCustomAttribute<CanBeMatchedOnAttribute>() != null)
			.ToList();
	}

	/// <summary>
	/// A string that uniquely identifies this window across the system.
	/// </summary>
	[CanBeMatchedOn]
	public abstract string Id { get; }

	/// <summary>
	/// A descriptive name of the window, often (close to) the process name.
	/// </summary>
	[CanBeMatchedOn]
	public abstract string? Name { get; }

	[CanBeMatchedOn]
	public abstract string? WindowTitle { get; }

	/// <summary>
	/// Pulls the window to the foreground, so that it receives input (from e.g. the mouse and keyboard).
	/// </summary>
	public abstract Task BringToForegroundAsync();

	/// <summary>
	/// Used for filtering windows for troubleshooting purposes, such as through the "Windows" page in the GUI.
	/// </summary>
	public virtual bool Filter(string searchTerm)
	{
		// If no search term was specified, match anything.
		if (string.IsNullOrWhiteSpace(searchTerm))
		{
			return true;
		}

		foreach (var prop in _canBeFilteredOnProps)
		{
			// Fetch the property value from the current window.
			var val = prop.GetValue(this)?.ToString();

			// We only attempt to match if the propery has a value.
			if (string.IsNullOrWhiteSpace(val))
			{
				continue;
			}

			// If the value of this property matches the search term, we match and don't need to look further.
			if (val.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The rectangle of the window itself, includes both position and size.
	/// </summary>
	public abstract Task<Rectangle> GetWindowRectAsync();

	/// <summary>
	/// Returns whether this window currently has focus (i.e., receives input).
	/// </summary>
	public abstract Task<bool> HasFocusAsync();

	/// <summary>
	/// Returns whether the app is visible on the currently active virtual desktop.
	/// </summary>
	public abstract Task<bool> IsOnCurrentVirtualDesktopAsync();

	/// <summary>
	/// Whether the window handle is still pointing to an existing window.
	/// </summary>
	public abstract Task<bool> IsValidAsync();

	/// <summary>
	/// Returns whether this window matches the app as configured with the specified options.
	/// </summary>
	public abstract bool Matches(WtqAppOptions opts);

	/// <summary>
	/// When an app is visible, but it's on a different virtual desktop, this method can be used to bring it over to the current one.
	/// </summary>
	public abstract Task MoveToCurrentVirtualDesktopAsync();

	/// <summary>
	/// Keeps the window above other windows, even if it doesn't have focus.
	/// </summary>
	public abstract Task SetAlwaysOnTopAsync(bool isAlwaysOnTop);

	/// <summary>
	/// Moves the window.
	/// </summary>
	public abstract Task SetLocationAsync(Point location);

	/// <summary>
	/// Prevents the window from being moved by something other than WTQ (like the user, or the compositor).<br/>
	/// This is only supported on KWin, and was added to prevent the compositor from pushing windows back onto the screen,
	/// after WTQ moved them off (which is otherwise a weird thing to do).
	/// </summary>
	public abstract Task SetPinnedAsync(Rectangle rect);

	/// <summary>
	/// Resizes the window.
	/// </summary>
	public abstract Task SetSizeAsync(Size size);

	/// <summary>
	/// Toggles the icon of the window on the taskbar. Used to hide the icon from the taskbar when the window is toggled off (configurable).
	/// </summary>
	public abstract Task SetTaskbarIconVisibleAsync(bool isVisible);

	/// <summary>
	/// Makes a window see-through. Applies to the entire window, including the taskbar. May not always work, depends on factors such as UI toolkit.
	/// </summary>
	public abstract Task SetTransparencyAsync(int transparency);

	/// <summary>
	/// Sets the window title. May not always work, depends on factors such as UI toolkit.
	/// </summary>
	public abstract Task SetWindowTitleAsync(string title);

	/// <summary>
	/// Allows the window to be moved again, after calling pin.
	/// </summary>
	public abstract Task UnpinAsync();

	/// <summary>
	/// Update any state the WTQ window may keep.
	/// </summary>
	public abstract Task UpdateAsync();

	public override string ToString() => Name ?? "<no name>";
}
