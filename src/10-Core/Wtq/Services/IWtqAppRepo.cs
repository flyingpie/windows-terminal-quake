namespace Wtq.Services;

/// <summary>
/// The app repo keeps track of <see cref="WtqApp"/> instances, as configured in the settings file.
/// </summary>
public interface IWtqAppRepo
{
	/// <summary>
	/// Returns all apps (as configured in the settings file).
	/// </summary>
	IEnumerable<WtqApp> GetAll();

	/// <summary>
	/// Returns the app with the name, as specified in the app config (null if not present).
	/// </summary>
	WtqApp? GetByName(string name);

	/// <summary>
	/// Returns the app for the specified window (null if not present).
	/// </summary>
	Task<WtqApp?> GetByWindowAsync(WtqWindow window);

	/// <summary>
	/// Returns the app that is currently toggled onto the screen (if any).
	/// </summary>
	IAsyncEnumerable<WtqApp> GetOpenAsync();

	/// <summary>
	/// Returns the "primary" app, currently just the first one in the settings list (if any).
	/// </summary>
	WtqApp? GetPrimary();
}
