namespace Wtq.Services;

/// <summary>
/// The app repo keeps track of <see cref="WtqApp"/> instances, as configured in the settings file.
/// </summary>
public interface IWtqAppRepo
{
	/// <summary>
	/// Returns all apps (as configured in the settings file).
	/// </summary>
	Task<IImmutableList<WtqApp>> GetAllAsync(CancellationToken ct = default);

	/// <summary>
	/// Returns the app with the name, as specified in the app config (null if not present).
	/// </summary>
	Task<WtqApp?> GetByNameAsync(string name, CancellationToken ct = default);

	/// <summary>
	/// Returns the app for the specified window (null if not present).
	/// </summary>
	Task<WtqApp?> GetByWindowAsync(WtqWindow window, CancellationToken ct = default);

	/// <summary>
	/// Returns the app that is currently toggled onto the screen (if any).
	/// </summary>
	Task<IImmutableList<WtqApp>> GetOpenAsync(CancellationToken ct = default);

	/// <summary>
	/// Returns the "primary" app, currently just the first one in the settings list (if any).
	/// </summary>
	Task<WtqApp?> GetPrimaryAsync(CancellationToken ct = default);
}
