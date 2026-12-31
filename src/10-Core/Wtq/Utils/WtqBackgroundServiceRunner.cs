namespace Wtq.Utils;

public sealed class WtqBackgroundServiceRunner(IEnumerable<WtqBackgroundService> services)
	: IHostedService
{
	private readonly ILogger _log = Log.For<WtqBackgroundServiceRunner>();

	private readonly IEnumerable<WtqBackgroundService> _services = Guard.Against.Null(services);

	public async Task StartAsync(CancellationToken ct = default)
	{
		// Initialize
		await RunAsync("Init", (s, ct) => s.InitAsync(ct), ct);

		// Start
		await RunAsync("Start", (s, ct) => s.StartAsync(ct), ct);
	}

	public async Task StopAsync(CancellationToken ct = default)
	{
		await RunAsync("Stop", (s, ct) => s.StopAsync(ct), ct);
	}

	private async Task RunAsync(
		string phaseName,
		Func<WtqBackgroundService, CancellationToken, Task> action,
		CancellationToken ct = default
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

				await Task
					.Factory.StartNew(
						async () => await action(service, ct),
						ct,
						TaskCreationOptions.RunContinuationsAsynchronously,
						TaskScheduler.Default
					)
					.WithTimeout(TimeSpan.FromSeconds(5));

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
					"Error running phase '{Phase}' for service '{Service}': {Message}",
					phaseName,
					service,
					ex.Message
				);
			}
		}
	}
}
