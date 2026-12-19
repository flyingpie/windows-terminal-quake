using Tmds.DBus;
using Tmds.DBus.Protocol;

namespace Wtq.Services.KWin.DBus;

/// <summary>
/// Wraps both a client- and a server connection to DBus.<br/>
/// The client connection is used for sending requests to DBus, the server one is used to register the WTQ DBus object.
/// </summary>
internal sealed class WtqDBusConnection : IDisposable
{
	private readonly ILogger _log = Log.For<WtqDBusConnection>();

	/// <summary>
	/// Client connection, used to send requests to DBus.
	/// </summary>
	private readonly DBusConnection _clientConnection = new(Address.Session!);

	/// <summary>
	/// Server connection, used to register the WTQ DBus object.
	/// </summary>
	private readonly Connection _serverConnection = new(Address.Session!);

	private Generated.KWinService? _kwinService;
	private Generated.KWin? _kwin;
	private Generated.Scripting? _scripting;
	private int _isDisposed;

	public async Task ConnectAsync(CancellationToken ct = default)
	{
		_log.LogInformation("Setting up DBus connection");

		var start = Stopwatch.GetTimestamp();
		await _clientConnection.ConnectAsync().NoCtx();
		_log.LogInformation(
			"DBus client connection ready, took {Elapsed}",
			Stopwatch.GetElapsedTime(start)
		);

		start = Stopwatch.GetTimestamp();
		await _serverConnection.ConnectAsync().NoCtx();
		_log.LogInformation(
			"DBus server connection ready, took {Elapsed}",
			Stopwatch.GetElapsedTime(start)
		);
	}

	public async Task<Generated.KWinService> GetKWinServiceAsync()
	{
		return _kwinService ??= new Generated.KWinService(_clientConnection, "org.kde.KWin");
	}

	public async Task<Generated.KWin> GetKWinAsync()
	{
		return _kwin ??= (await GetKWinServiceAsync().NoCtx()).CreateKWin("/KWin");
	}

	public async Task<Generated.Scripting> GetScriptingAsync()
	{
		return _scripting ??= (await GetKWinServiceAsync().NoCtx()).CreateScripting("/Scripting");
	}

	/// <summary>
	/// Cleans up connections to DBus.
	/// </summary>
	public void Dispose()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_log.LogInformation("Cleaning up DBus connections");

		_clientConnection.Dispose();
		_serverConnection.Dispose();
	}

	/// <summary>
	/// Register an object that exposes methods that can be called by other processes.
	/// </summary>
	public async Task RegisterServiceAsync(string serviceName, IDBusObject serviceObject)
	{
		Guard.Against.NullOrWhiteSpace(serviceName);
		Guard.Against.Null(serviceObject);

		_log.LogInformation(
			"Registering DBus service with name '{ServiceName}', and object '{ServiceObject}'",
			serviceName,
			serviceObject
		);

		await _serverConnection.RegisterServiceAsync(serviceName).NoCtx();
		await _serverConnection.RegisterObjectAsync(serviceObject).NoCtx();
	}
}
