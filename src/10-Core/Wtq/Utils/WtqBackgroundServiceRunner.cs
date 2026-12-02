namespace Wtq.Utils;

public sealed class WtqBackgroundServiceRunner(IEnumerable<WtqBackgroundService> services)
	: IDisposable,
		IHostedService
{
	private readonly ILogger _log = Log.For<WtqBackgroundServiceRunner>();

	private readonly IEnumerable<WtqBackgroundService> _services = Guard.Against.Null(services);

	public async Task StartAsync(CancellationToken cancellationToken)
	{
		await Task.WhenAll(_services.Select(s => s.InitAsync(cancellationToken)));

		await Task.WhenAll(_services.Select(s => s.StartAsync(cancellationToken)));
	}

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		// await Task.WhenAll(_services.Select(s => s.StopAsync(cancellationToken)));

		foreach (var service in _services)
		{
			_log.LogInformation("Stopping service '{Service}'", service);
			try
			{
				var sw = Stopwatch.StartNew();
				await service.StopAsync(cancellationToken);
				_log.LogInformation(
					"Stopped service '{Service}', took {Elapsed}",
					service,
					sw.Elapsed
				);
			}
			catch (Exception ex)
			{
				_log.LogError(
					ex,
					"Error while attempting to stop service '{Service}': {Message}",
					service,
					ex.Message
				);
			}
		}
	}

	public void Dispose()
	{
		// foreach (var s in _services)
		// {
		// 	s.Dispose();
		// }
	}
}
