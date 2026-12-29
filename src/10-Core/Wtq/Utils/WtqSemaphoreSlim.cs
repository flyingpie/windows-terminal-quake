namespace Wtq.Utils;

/// <summary>
/// Extension of the regular <see cref="SemaphoreSlim"/>, that returns <see cref="IDisposable"/> on <see cref="WaitAsync"/>.<br/>
/// This removes the need for the classic try/finally pattern, replacing it with a single line "using" instead.
/// </summary>
public sealed class WtqSemaphoreSlim : IDisposable
{
	private readonly SemaphoreSlim _lock;
	private int _isDisposed;

	public WtqSemaphoreSlim()
		: this(1, 1) { }

	public WtqSemaphoreSlim(int initialCount, int maxCount)
	{
		_lock = new SemaphoreSlim(initialCount, maxCount);
	}

	public async Task<IDisposable> WaitAsync(CancellationToken ct = default)
	{
		await _lock.WaitAsync(ct);

		return new DisposableHandle(() => _lock.Release());
	}

	public async Task<IDisposable> WaitOneSecondAsync()
	{
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

		return await WaitAsync(cts.Token);
	}

	public async Task<IDisposable> Wait15SecondsAsync()
	{
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

		return await WaitAsync(cts.Token);
	}

	public void Dispose()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_lock.Dispose();
	}
}
