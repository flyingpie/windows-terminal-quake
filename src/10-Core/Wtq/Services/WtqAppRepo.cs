namespace Wtq.Services;

/// <inheritdoc cref="IWtqAppRepo"/>.
public sealed class WtqAppRepo(
	IOptionsMonitor<WtqOptions> opts,
	IWtqAppToggleService toggleService,
	IWtqScreenInfoProvider screenInfoProvider,
	IWtqWindowResolver procResolver
) : WtqBackgroundService, IWtqAppRepo
{
	private readonly ILogger _log = Log.For<WtqAppRepo>();

	/// <summary>
	/// Used to pull app settings to turn into app handlers.
	/// </summary>
	private readonly IOptionsMonitor<WtqOptions> _opts = Guard.Against.Null(opts);

	/// <summary>
	/// Fed into newly created <see cref="WtqApp"/> objects.
	/// </summary>
	private readonly IWtqAppToggleService _toggleService = Guard.Against.Null(toggleService);

	/// <summary>
	/// Fed into newly created <see cref="WtqApp"/> objects.
	/// </summary>
	private readonly IWtqScreenInfoProvider _screenInfoProvider = Guard.Against.Null(
		screenInfoProvider
	);

	/// <summary>
	/// Fed into newly created <see cref="WtqApp"/> objects.
	/// </summary>
	private readonly IWtqWindowResolver _windowResolver = Guard.Against.Null(procResolver);

	/// <summary>
	/// List of tracked app handles.
	/// </summary>
	private readonly ConcurrentDictionary<string, WtqApp> _apps = new(
		StringComparer.OrdinalIgnoreCase
	);

	/// <inheritdoc/>
	public IEnumerable<WtqApp> GetAll()
	{
		// Remove app handles for dropped options.
		foreach (var app in _apps)
		{
			var opt = _opts.CurrentValue.GetAppOptionsByName(app.Value.Name);
			if (opt != null)
			{
				continue;
			}

			if (_apps.TryRemove(app.Key, out _))
			{
				_ = Task.Run(async () =>
				{
					_log.LogInformation("Dropped options {Options}, removing app handle", opt);

					await app.Value.DisposeAsync();
				});
			}
		}

		// Upsert app handles for all available option entries.
		WtqApp GetOrAdd(string appName)
		{
			_log.LogDebug("Creating app handle for '{AppName}'", appName);

			return new WtqApp(
				_toggleService,
				_screenInfoProvider,
				_windowResolver,
				() => _opts.CurrentValue.GetAppOptionsByNameRequired(appName),
				appName
			);
		}

		return _opts.CurrentValue.Apps.Select(opt => _apps.GetOrAdd(opt.Name, GetOrAdd));
	}

	/// <inheritdoc/>
	public WtqApp? GetByName(string name)
	{
		Guard.Against.NullOrWhiteSpace(name);

		return GetAll().FirstOrDefault(a => a.Name.EqualsOrdinalIgnoreCase(name));
	}

	/// <inheritdoc/>
	public async Task<WtqApp?> GetByWindowAsync(WtqWindow window)
	{
		Guard.Against.Null(window);

		foreach (var app in GetAll())
		{
			if (await app.IsWindowAsync(window))
			{
				return app;
			}
		}

		return null;
	}

	/// <inheritdoc/>
	public async IAsyncEnumerable<WtqApp> GetOpenAsync()
	{
		foreach (var app in GetAll())
		{
			if (await app.IsOpenAsync())
			{
				yield return app;
			}
		}
	}

	/// <inheritdoc/>
	public WtqApp? GetPrimary()
	{
		return GetAll().FirstOrDefault();
	}

	/// <summary>
	/// Called when WTQ starts. Initializes apps.
	/// </summary>
	public override async Task StartAsync(CancellationToken ct = default)
	{
		foreach (var app in GetAll())
		{
			// Attach apps that are configured to attach when WTQ starts.
			if (app.Options.GetAttachMoment() == AttachMoment.OnWtqStart)
			{
				_log.LogInformation(
					"App '{App}' is configured to start on WTQ start, attaching now",
					app
				);
				await app.AttachAsync();
			}
		}
	}

	/// <summary>
	/// When WTQ stops, reset all tracked apps.
	/// </summary>
	public override async Task StopAsync(CancellationToken ct = default)
	{
		foreach (var app in GetAll())
		{
			try
			{
				// Disposing an app resets its position and settings like taskbar icon visibility.
				// Should this fail for an app, log and move to the next, in the hopes that it's
				// incidental and we can still reset the others.
				await app.DisposeAsync();
			}
			catch (Exception ex)
			{
				_log.LogError(ex, "Error disposing app '{App}': {Message}", app, ex.Message);
			}
		}
	}
}
