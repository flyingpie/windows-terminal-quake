using Wtq.Exceptions;

namespace Wtq.Services.WinForms;

public sealed class WinFormsScreenInfoProvider : IWtqScreenInfoProvider
{
	public Task<Rectangle> GetPrimaryScreenRectAsync(CancellationToken ct = default)
	{
		var scr = Screen.PrimaryScreen
			?? Screen.AllScreens.FirstOrDefault()
			?? throw new WtqException("No screens found!");

		return Task.FromResult(scr.Bounds);
	}

	public Task<Rectangle[]> GetScreenRectsAsync(CancellationToken ct = default)
	{
		return Task.FromResult(Screen.AllScreens.Select(s => s.Bounds).ToArray());
	}

	public async Task<Rectangle> GetScreenWithCursorAsync(CancellationToken ct = default)
	{
		var screens = await GetScreenRectsAsync(ct);
		var cursorPos = Cursor.Position;

		return screens.Any(s => s.Contains(cursorPos))
			? screens.FirstOrDefault(s => s.Contains(cursorPos))
			: await GetPrimaryScreenRectAsync(ct);
	}
}
