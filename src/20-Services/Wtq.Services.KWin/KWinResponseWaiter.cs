using Wtq.Services.KWin.Dto;

namespace Wtq.Services.KWin;

public sealed class KWinResponseWaiter(Guid id, Action onDone) : IDisposable
{
	private readonly Action _onDone = Guard.Against.Null(onDone);
	private readonly TaskCompletionSource<ResponseInfo> _tcs = new();
	private int _isDisposed;

	public Guid Id { get; } = Guard.Against.NullOrEmpty(id);

	public Task<ResponseInfo> Task => _tcs.Task;

	public void Dispose()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_onDone();
	}

	public void TrySetException(Exception ex)
	{
		Guard.Against.Null(ex);

		_tcs.TrySetException(ex);
	}

	public void TrySetResult(ResponseInfo respInfo)
	{
		Guard.Against.Null(respInfo);

		_tcs.TrySetResult(respInfo);
	}
}
