using System.Text.Json;
using Tmds.DBus;
using Wtq.Services.KWin.Dto;
using Wtq.Services.KWin.Exceptions;
using IAsyncDisposable = System.IAsyncDisposable;

namespace Wtq.Services.KWin.DBus;

/// <summary>
/// Registered with DBus as a service object, which the wtq.kwin.js script talks to.
/// </summary>
internal sealed class WtqDBusObject : IAsyncDisposable, IWtqDBusObject
{
	private readonly ILogger _log = Log.For<WtqDBusObject>();

	private readonly CancellationTokenSource _cts = new();
	private readonly AsyncAutoResetEvent _res = new(false);
	private readonly ConcurrentQueue<CommandInfo> _commandQueue = new();
	private readonly ConcurrentDictionary<Guid, KWinResponseWaiter> _waiters = new();

	private int _isDisposed;

	public ObjectPath ObjectPath => new("/wtq/kwin");

	public Action<KeySequence>? OnHotkeyPressed { get; set; }

	// public string ServiceName { get; } = Guard.Against.NullOrWhiteSpace(serviceName);

	public async ValueTask DisposeAsync()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		// Send stopping command to wtq.kwin.js.
		_log.LogTrace("Sending 'STOPPING' command to KWin script");
		await SendCommandAsync(CommandInfo.Stopping, CancellationToken.None);

		// Stop command loop.
		await _cts.CancelAsync();
		_cts.Dispose();
	}

	public Task LogAsync(string level, string msg)
	{
		_log.LogTrace("[wtq.kwin.js] {Level} {Message}", level, msg);

		return Task.CompletedTask;
	}

	public Task<ResponseInfo> SendCommandAsync(
		string commandType,
		object? parameters,
		CancellationToken ct = default
	)
	{
		return SendCommandAsync(new CommandInfo(commandType) { Params = parameters }, ct);
	}

	public async Task<ResponseInfo> SendCommandAsync(
		CommandInfo cmdInfo,
		CancellationToken ct = default
	)
	{
		_log.LogTrace("{MethodName} command: {Command}", nameof(SendCommandAsync), cmdInfo);

		// Add response waiter.
		var id = cmdInfo.ResponderId;
		using var waiter = new KWinResponseWaiter(id, () => _waiters.TryRemove(id, out _));
		if (!_waiters.TryAdd(id, waiter))
		{
			_log.LogError("Command with id '{Id}' already queued", id);
			throw new InvalidOperationException($"Command with id '{id}' already queued.");
		}

		// Queue command
		_commandQueue.Enqueue(cmdInfo);
		_res.Set();

		// Wait for response
		try
		{
			return await waiter
				.Task.WithCancellation(ct)
				.WithTimeout(
					Debugger.IsAttached ? TimeSpan.FromMinutes(60) : TimeSpan.FromSeconds(1)
				);
		}
		catch (TaskCanceledException)
		{
			throw new KWinException(
				$"Task canceled while attempting to send KWin command '{cmdInfo}'"
			);
		}
		catch (TimeoutException ex)
		{
			throw new KWinException(
				$"Timeout while attempting to send KWin command '{cmdInfo}': {ex.Message}",
				ex
			);
		}
	}

	/// <inheritdoc/>
	public async Task<string> GetNextCommandAsync()
	{
		// See if we have a command on the queue to send back.
		if (!_commandQueue.TryDequeue(out var cmdInfo))
		{
			_log.LogTrace("Send command '{Command}' to KWin", cmdInfo);
			return JsonSerializer.Serialize(cmdInfo);
		}

		// If not, wait for one to be queued and send a NOOP.
		await _res.WaitAsync(_cts.Token)
			.WithTimeout(TimeSpan.FromSeconds(10))
			.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

		_log.LogTrace("Send command '{Command}' to KWin", cmdInfo);
		return JsonSerializer.Serialize(CommandInfo.NoOp);
	}

	/// <inheritdoc/>
	public Task SendResponseAsync(string respInfoStr)
	{
		var respInfo = JsonSerializer.Deserialize<ResponseInfo>(respInfoStr);

		_log.LogTrace("Got response {Response}", respInfo);

		if (!_waiters.TryGetValue(respInfo.ResponderId, out var waiter))
		{
			_log.LogWarning(
				"Could not find response waiter with id {ResponderId}",
				respInfo.ResponderId
			);
			return Task.CompletedTask;
		}

		if (respInfo.Exception != null)
		{
			waiter.TrySetException(respInfo.Exception);
		}
		else
		{
			waiter.TrySetResult(respInfo);
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task OnPressShortcutAsync(
		string name,
		string modStr,
		string keyCharStr,
		string keyCodeStr
	)
	{
		_log.LogInformation(
			"{MethodName}({Name}, {Modifier}, {KeyChar}, {KeyCode})",
			nameof(OnPressShortcutAsync),
			name,
			modStr,
			keyCharStr,
			keyCodeStr
		);

		Enum.TryParse<KeyModifiers>(modStr, ignoreCase: true, out var mod);
		Enum.TryParse<KeyCode>(keyCodeStr, ignoreCase: true, out var key);

		OnHotkeyPressed?.Invoke(new KeySequence(mod, keyCharStr, key));

		return Task.CompletedTask;
	}
}
