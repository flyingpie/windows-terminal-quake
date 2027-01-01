using System.Text.Json;
using Tmds.DBus;
using Wtq.Services.KWin.Dto;
using Wtq.Services.KWin.Exceptions;

namespace Wtq.Services.KWin.DBus;

/// <summary>
/// Registered with DBus as a service object, which the wtq.kwin.js script talks to.
/// </summary>
internal sealed class WtqDBusObject : System.IAsyncDisposable, IWtqDBusObject
{
	private readonly ILogger _log = Log.For<WtqDBusObject>();

	/// <summary>
	/// Used for early cancellation of the command queue.
	/// </summary>
	private readonly CancellationTokenSource _cts = new();

	/// <summary>
	/// Used to signal between commands coming in from WTQ and commands being processed by KWin.
	/// </summary>
	private readonly AsyncAutoResetEvent _cmdReset = new(false);

	/// <summary>
	/// Commands are stored here before being send to KWin.<br/>
	/// The KWin script asks this DBus object for commands, which are served from this queue.
	/// </summary>
	private readonly ConcurrentQueue<CommandInfo> _commandQueue = new();

	/// <summary>
	/// Set of commands that are being processed by KWin, referenced by a per-command uuid.
	/// </summary>
	private readonly ConcurrentDictionary<Guid, KWinResponseWaiter> _waiters = new();

	/// <summary>
	/// Used for thread-safe disposal.
	/// </summary>
	private int _isDisposed;

	/// <summary>
	/// The path at which the object becomes available.
	/// </summary>
	public ObjectPath ObjectPath => new("/wtq/kwin");

	/// <summary>
	/// Fired when a registered hotkey is pressed.
	/// </summary>
	public Action<KeySequence>? OnHotkeyPressed { get; set; }

	public async ValueTask DisposeAsync()
	{
		// Dispose only once.
		if (Interlocked.CompareExchange(ref _isDisposed, 1, 0) != 0)
		{
			return;
		}

		// Send stopping command to wtq.kwin.js.
		_log.LogTrace("Sending 'STOPPING' command to KWin script");
		await SendCommandAsync<object>(CommandInfo.Stopping, CancellationToken.None);

		// Stop command loop.
		await _cts.CancelAsync();
		_cts.Dispose();
	}

	public Task LogAsync(string level, string msg)
	{
		_log.LogTrace("[wtq.kwin.js] {Level} {Message}", level, msg);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public async Task<string> GetNextCommandAsync()
	{
		_log.LogDebug("Get next command");

		// If we're asked to stop, send STOPPING to KWin.
		if (_cts.IsCancellationRequested)
		{
			_log.LogTrace("Send command '{Command}' to KWin", CommandInfo.NoOp);
			return JsonSerializer.Serialize(CommandInfo.NoOp);
		}

		// If a queued command is available, send that to KWin.
		if (_commandQueue.TryDequeue(out var cmdInfo))
		{
			_log.LogTrace("Send command '{Command}' to KWin", cmdInfo);
			return JsonSerializer.Serialize(cmdInfo);
		}

		// If no command is available, wait for the next one, or timeout.
		await _cmdReset
			.WaitAsync(_cts.Token)
			.WithTimeout(TimeSpan.FromSeconds(10)) // Wait for a bit until we'll do a NOOP and try again.
			.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); // Don't throw on timeout.

		// Before the next command queue iteration, send a NOOP.
		// Combined with the timeout, we'll keep a stream of commands going, to prevent the DBus connection from timing out.
		_log.LogTrace("Send command '{Command}' to KWin", cmdInfo);
		return JsonSerializer.Serialize(CommandInfo.NoOp);
	}

	public async Task<TResult> SendCommandAsync<TResult>(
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
		_cmdReset.Set();

		// Wait for response
		try
		{
			var result = await waiter
				.Task.WithCancellation(ct)
				.WithTimeout(
					Debugger.IsAttached ? TimeSpan.FromMinutes(60) : TimeSpan.FromSeconds(1)
				);

			// Throw if the command resulted in an error
			if (!string.IsNullOrWhiteSpace(result.ExceptionMessage))
			{
				throw new KWinException(result.ExceptionMessage);
			}

			// Return result as the requested type
			try
			{
				return result.Params.Deserialize<TResult>(); // TODO: Handle deserialization errors.
			}
			catch (Exception ex)
			{
				return default;
			}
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
	public Task SendResponseAsync(string respInfoStr)
	{
		var respInfo = JsonSerializer.Deserialize<ResponseInfo>(respInfoStr) ?? new();

		_log.LogTrace(
			"{MethodName}({ResponderId}, {CommandType}, {Params}, {Exception})",
			nameof(SendResponseAsync),
			respInfo.ResponderId,
			respInfo.CommandType,
			respInfo.Params,
			respInfo.ExceptionMessage
		);

		if (
			respInfo.CommandType?.Equals(CommandInfo.NoOp.Type, StringComparison.OrdinalIgnoreCase)
			?? false
		)
		{
			return Task.CompletedTask;
		}

		if (!_waiters.TryGetValue(respInfo.ResponderId, out var waiter))
		{
			_log.LogWarning("Could not find response waiter {ResponseWaiter}", respInfo);
			return Task.CompletedTask;
		}

		// Send result back to the caller.
		waiter.TrySetResult(respInfo);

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
		_log.LogTrace(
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
