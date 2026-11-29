using System.IO;
using BlazorHMR.PhotinoX;
using Microsoft.Extensions.DependencyInjection;
using Photino.Blazor;
using Radzen;
using Wtq.Host.Base;
using Wtq.Services;

namespace Wtq.Host.Gui;

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
		var appBuilder = PhotinoBlazorApp.CreateBuilder(args);
		var platform = PlatformServiceFactory.Create();

		// Register the root component for the main window.
		appBuilder.RootComponents.Add<App>("app");

		// Long-lived services, these are kept across hot reloads.
		appBuilder
			.Services
			//
			.AddConfiguration(platform)
			.AddLogging()
			.AddSingleton(platform);

		// App services, these are re-created on every hot reload (registered directly in Release builds).
		appBuilder.UseHotReload(ConfigureServices);

		using var app = appBuilder.Build();

		// Customize the native Photino window.
		app.MainWindow
			//
			.Center()
			.SetIconFile(Path.Combine(platform.PathToAssetsDir, "icon-v2-256-padding.png"))
			.SetJavascriptClipboardAccessEnabled(true)
			.SetLogVerbosity(0)
			.SetSize(1270, 800)
			.SetTitle("WTQ - Main Window");

		app.Run();
	}

	/// <summary>
	/// Registers the app services.
	/// Kept separate (and static) so hot reload can call it again, for every new version of this assembly.
	/// </summary>
	private static void ConfigureServices(IServiceCollection services) =>
		services
			//
			.AddRadzenComponents()
			.AddSingleton<IWtqOptionsSaveService, WtqOptionsSaveService>()
			.AddTransient<Notifier>();
}
