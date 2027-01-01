using System.Text.Json;

namespace Wtq.Services.KWin.Dto;

public class ResponseInfo
{
	[JsonPropertyName("cmdType")]
	public string? CommandType { get; set; }

	[JsonPropertyName("responderId")]
	public Guid ResponderId { get; set; }

	[JsonPropertyName("params")]
	public JsonElement Params { get; set; }

	[JsonPropertyName("exception_message")]
	public string? ExceptionMessage { get; set; }

	public override string ToString() => $"[{CommandType}] exc:{ExceptionMessage}";
}
