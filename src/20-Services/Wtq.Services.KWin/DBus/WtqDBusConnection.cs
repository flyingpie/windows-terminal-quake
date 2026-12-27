using Tmds.DBus;
using Tmds.DBus.Protocol;

namespace Wtq.Services.KWin.DBus;

/// <summary>
/// Wraps both a client- and a server connection to DBus.<br/>
/// The client connection is used for sending requests to DBus, the server one is used to register the WTQ DBus object.
/// </summary>
internal sealed class WtqDBusConnection : IDisposable
{
	private static readonly WtqException NotConnectedException = new WtqException(
		$"DBus connection not initialized, called '{nameof(ConnectAsync)}' first."
	);

	private readonly ILogger _log = Log.For<WtqDBusConnection>();

	/// <summary>
	/// Client connection, used to send requests to DBus.
	/// </summary>
	private readonly DBusConnection _clientConnection = new(Address.Session!);

	/// <summary>
	/// Server connection, used to register the WTQ DBus object.
	/// </summary>
	private readonly Connection _serverConnection = new(Address.Session!);

	/// <summary>
	/// Used to make sure we're connected before doing anything else.<br/>
	/// Note that strictly speaking, we track whether we've run the connection routine,
	/// not whether we're still connected right now.
	/// </summary>
	private bool _isConnected;

	private int _isDisposed;

	public Generated.KWin KWin
	{
		get => field ?? throw NotConnectedException;
		private set;
	}

	public Generated.KGlobalAccel KGlobalAccel
	{
		get => field ?? throw NotConnectedException;
		private set;
	}

	public Generated.Component KWinGlobalAccelComponent
	{
		get => field ?? throw NotConnectedException;
		private set;
	}

	public Generated.KWinService KWinService
	{
		get => field ?? throw NotConnectedException;
		private set;
	}

	public Generated.Scripting Scripting
	{
		get => field ?? throw NotConnectedException;
		private set;
	}

	public async Task ConnectAsync(CancellationToken ct = default)
	{
		if (_isConnected)
		{
			throw new InvalidOperationException($"Already connected");
		}

		_log.LogInformation("Setting up DBus connection");

		var start = Stopwatch.GetTimestamp();
		await _clientConnection.ConnectAsync();
		_log.LogInformation(
			"DBus client connection ready, took {Elapsed}",
			Stopwatch.GetElapsedTime(start)
		);

		start = Stopwatch.GetTimestamp();
		await _serverConnection.ConnectAsync();
		_log.LogInformation(
			"DBus server connection ready, took {Elapsed}",
			Stopwatch.GetElapsedTime(start)
		);

		KWinService = new Generated.KWinService(_clientConnection, "org.kde.KWin");
		KWin = KWinService.CreateKWin("/KWin");
		KWinGlobalAccelComponent = KWinService.CreateComponent("/component/kwin");
		KGlobalAccel = KWinService.CreateKGlobalAccel("/kglobalaccel");
		Scripting = KWinService.CreateScripting("/Scripting");

		_isConnected = true;
	}

	/// <summary>
	/// Cleans up connections to DBus.
	/// </summary>
	public void Dispose()
	{
		if (!_isConnected)
		{
			return;
		}

		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_log.LogInformation("Disposing DBus client connections");
		_clientConnection.Dispose();

		_log.LogInformation("Disposing DBus server connections");
		_serverConnection.Dispose();

		_log.LogInformation("DBus dispose finished");
	}

	/// <summary>
	/// Register an object that exposes methods that can be called by other processes.
	/// </summary>
	public async Task RegisterServiceAsync(
		string serviceName,
		IDBusObject serviceObject,
		CancellationToken ct = default
	)
	{
		Guard.Against.NullOrWhiteSpace(serviceName);
		Guard.Against.Null(serviceObject);

		if (!_isConnected)
		{
			throw NotConnectedException;
		}

		_log.LogInformation(
			"Registering DBus service with name '{ServiceName}', and object '{ServiceObject}'",
			serviceName,
			serviceObject
		);

		await _serverConnection.RegisterServiceAsync(serviceName);
		await _serverConnection.RegisterObjectAsync(serviceObject);
	}
}
