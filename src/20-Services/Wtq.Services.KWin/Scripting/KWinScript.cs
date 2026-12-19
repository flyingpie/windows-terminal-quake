namespace Wtq.Services.KWin.Scripting;

/// <summary>
/// A handle to a loaded script, used to unload on dispose.
/// </summary>
public sealed class KWinScript(Func<Task> onDispose) : System.IAsyncDisposable
{
	private readonly Func<Task> _onDispose = Guard.Against.Null(onDispose);

	private int _isDisposed;

	public async ValueTask DisposeAsync()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		await _onDispose().NoCtx();
	}
}
