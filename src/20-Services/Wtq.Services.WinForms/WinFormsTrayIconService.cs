namespace Wtq.Services.WinForms;

internal sealed class WinFormsTrayIconService(
	IHostApplicationLifetime lifetime,
	IPlatformService platform,
	IWtqBus bus,
	TrayIconUtil trayIconUtil
) : WtqBackgroundService, IDisposable
{
	private readonly IHostApplicationLifetime _lifetime = Guard.Against.Null(lifetime);
	private readonly IPlatformService _platform = Guard.Against.Null(platform);
	private readonly IWtqBus _bus = Guard.Against.Null(bus);
	private readonly TrayIconUtil _trayIconUtil = Guard.Against.Null(trayIconUtil);

	private TrayIcon? _icon;
	private int _isDisposed;

	public override Task StartAsync(CancellationToken ct = default)
	{
		_icon = new TrayIcon(_lifetime, _bus, _platform, _trayIconUtil);

		return Task.CompletedTask;
	}

	public void Dispose()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		_icon?.Dispose();
	}
}
