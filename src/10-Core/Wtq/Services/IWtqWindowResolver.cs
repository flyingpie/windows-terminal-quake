namespace Wtq.Services;

/// <summary>
/// Attempts to fetch <see cref="WtqWindow"/> instances, for an app as configured through <see cref="WtqAppOptions"/>.
/// </summary>
public interface IWtqWindowResolver
{
	/// <summary>
	/// Returns a window handle for the specified app. Can return null, if no window could be found.
	/// </summary>
	/// <returns>The window handle, if one was found.</returns>
	Task<WtqWindow?> GetWindowHandleAsync(WtqAppOptions opts);
}
