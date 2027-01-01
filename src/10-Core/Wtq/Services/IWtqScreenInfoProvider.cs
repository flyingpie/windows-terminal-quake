namespace Wtq.Services;

public interface IWtqScreenInfoProvider
{
	Task<Rectangle> GetPrimaryScreenRectAsync(CancellationToken ct = default);

	Task<Rectangle[]> GetScreenRectsAsync(CancellationToken ct = default);

	Task<Rectangle> GetScreenWithCursorAsync(CancellationToken ct = default);
}
