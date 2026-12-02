namespace Wtq.Utils;

/// <summary>
/// Implementation of <see cref="IHostedService"/>, with some additional lifecycle states, and logging+exception handling.
/// </summary>
public abstract class WtqBackgroundService
{
	public virtual Task InitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

	public virtual Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

	public virtual Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
