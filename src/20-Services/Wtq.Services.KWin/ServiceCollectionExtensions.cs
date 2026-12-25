using Microsoft.Extensions.DependencyInjection;

namespace Wtq.Services.KWin;

public static class ServiceCollectionExtensions
{
	public static IServiceCollection AddKWin(this IServiceCollection services)
	{
		Guard.Against.Null(services);

		return services
			.AddSingleton<IKWinClient>(p => new KWinClient(
				p.GetRequiredService<IPlatformService>().PathToTempDir
			))
			.AddSingleton<IWtqWindowService, KWinWindowService>()
			.AddSingleton<IWtqScreenInfoProvider, KWinScreenInfoProvider>()
			.AddWtqBackgroundService<KWinHotkeyService>();
	}
}
