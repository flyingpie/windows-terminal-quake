using Microsoft.Extensions.Caching.Hybrid;

namespace Wtq.Services.KWin;

public sealed class KWinScreenInfoProvider(HybridCache cache, IKWinClient kwinClient)
	: IWtqScreenInfoProvider
{
	private readonly HybridCacheEntryOptions _cacheOpts = new()
	{
		Expiration = TimeSpan.FromSeconds(2),
	};

	private readonly IKWinClient _kwinClient = Guard.Against.Null(kwinClient);
	private readonly HybridCache _cache = Guard.Against.Null(cache);

	public async Task<Rectangle> GetPrimaryScreenRectAsync(CancellationToken ct = default)
	{
		// TODO: Primary screen is not parsed yet from the KWin support information.
		return (await GetScreenRectsAsync(ct)).FirstOrDefault();
	}

	public async Task<Rectangle[]> GetScreenRectsAsync(CancellationToken ct = default)
	{
		return await _cache.GetOrCreateAsync(
			key: nameof(GetScreenRectsAsync),
			factory: async ct =>
			{
				var sInfo = await _kwinClient.GetSupportInformationAsync(ct);

				return sInfo.Screens.Select(s => s.Geometry).ToArray();
			},
			options: _cacheOpts,
			cancellationToken: ct
		);
	}

	public async Task<Rectangle> GetScreenWithCursorAsync(CancellationToken ct = default)
	{
		var cursorPos = await _kwinClient.GetCursorPosAsync(CancellationToken.None);

		var screens = await GetScreenRectsAsync(ct);

		return screens.Any(s => s.Contains(cursorPos))
			? screens.FirstOrDefault(s => s.Contains(cursorPos))
			: await GetPrimaryScreenRectAsync(ct);
	}
}
