namespace Wtq.Utils;

/// <summary>
/// Implementation of <see cref="IHostedService"/>, with some additional lifecycle states, and logging+exception handling.
/// </summary>
public abstract class WtqBackgroundService : IDisposable
{
	private readonly ILogger _log;

	private readonly CancellationTokenSource _ctsStopping = new();

	private int _isDisposed;

	protected WtqBackgroundService()
	{
		_log = Log.For(GetType()); // Ask for explicit type, so we get the implementing type, not _this_ one.
	}

	/// <summary>
	/// Cancels when the service is requested to stop.
	/// </summary>
	public CancellationToken StopToken => _ctsStopping.Token;

	// /// <summary>
	// /// Called by the framework when requesting to start the service.
	// /// </summary>
	// public async Task StartAsync(CancellationToken cancellationToken)
	// {
	// 	try
	// 	{
	// 		_log.LogInformation("Initializing background service");
	//
	// 		await OnInitAsync(cancellationToken);
	// 	}
	// 	catch (Exception ex)
	// 	{
	// 		_log.LogError(ex, "Error initializing background service: {Message}", ex.Message);
	// 		throw;
	// 	}
	//
	// 	try
	// 	{
	// 		_log.LogInformation("Starting background service");
	//
	// 		await OnStartAsync(cancellationToken);
	// 	}
	// 	catch (Exception ex)
	// 	{
	// 		_log.LogError(ex, "Error starting background service: {Message}", ex.Message);
	// 		throw;
	// 	}
	// }

	// /// <summary>
	// /// Called by the framework when requesting to stop the service.
	// /// </summary>
	// public async Task StopAsync(CancellationToken cancellationToken)
	// {
	// 	await _ctsStopping.CancelAsync();
	//
	// 	try
	// 	{
	// 		_log.LogInformation("Stopping background service");
	//
	// 		await OnStopAsync(cancellationToken);
	// 	}
	// 	catch (Exception ex)
	// 	{
	// 		_log.LogError(ex, "Error stopping background service: {Message}", ex.Message);
	// 		throw;
	// 	}
	// }
	//
	public void Dispose()
	{
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) == 0)
		{
			_log.LogInformation("Disposing background service");

			_ctsStopping.Dispose();

			OnDispose();

			GC.SuppressFinalize(this);
		}
	}

	public virtual Task InitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

	public virtual Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

	public virtual Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

	public virtual void OnDispose() { }
}
