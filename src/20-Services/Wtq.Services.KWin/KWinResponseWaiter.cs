using Wtq.Services.KWin.Dto;

namespace Wtq.Services.KWin;

public sealed class KWinResponseWaiter : IDisposable
{
	private readonly Action _onDone;
	private readonly TaskCompletionSource<ResponseInfo> _tcs = new();
	private int _isDisposed;

	public KWinResponseWaiter(Guid id, Action onDone)
	{
		ArgumentNullException.ThrowIfNull(onDone);

		_onDone = onDone;

		Id = id;
	}

	public Guid Id { get; set; }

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
		_tcs.TrySetException(ex);
	}

	public void TrySetResult(ResponseInfo respInfo)
	{
		_tcs.TrySetResult(respInfo);
	}
}
