namespace Wtq.Utils;

public sealed class WtqBackgroundServiceRunner(IEnumerable<WtqBackgroundService> services)
	: IHostedService
{
	private readonly ILogger _log = Log.For<WtqBackgroundServiceRunner>();

	private readonly IEnumerable<WtqBackgroundService> _services = Guard.Against.Null(services);

	public async Task StartAsync(CancellationToken cancellationToken)
	{
		// Initialize
		await RunAsync("Init", (s, ct) => s.InitAsync(ct), cancellationToken);

		// Start
		await RunAsync("Start", (s, ct) => s.StartAsync(ct), cancellationToken);
	}

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		await RunAsync("Stop", (s, ct) => s.StopAsync(ct), cancellationToken);
	}

	private async Task RunAsync(
		string phaseName,
		Func<WtqBackgroundService, CancellationToken, Task> action,
		CancellationToken cancellationToken
	)
	{
		foreach (var service in _services)
		{
			_log.LogInformation(
				"Running phase '{Phase}' for service '{Service}'",
				phaseName,
				service
			);

			try
			{
				var sw = Stopwatch.StartNew();

				await action(service, cancellationToken);

				_log.LogInformation(
					"Finished phase '{Phase}' for service '{Service}', took {Elapsed}",
					phaseName,
					service,
					sw.Elapsed
				);
			}
			catch (Exception ex)
			{
				_log.LogError(
					ex,
					"Error running phase '{Phase}' for service 17kError while initializing service '{Service}': {Message}",
					phaseName,
					service,
					ex.Message
				);
			}
		}
	}
}
