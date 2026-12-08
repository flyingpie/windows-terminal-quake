namespace Wtq.Utils;

/// <summary>
/// Handle object that accepts a delegate that will be called on dispose.<br/>
/// Useful for making types that can make use of the "using" expression, such as <see cref="WtqSemaphoreSlim"/>.
/// </summary>
public sealed class DisposableHandle(Action onDispose) : IDisposable
{
	private readonly Action _onDispose = Guard.Against.Null(onDispose);

	private int _isDisposed;

	public void Dispose()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_onDispose();
	}
}
