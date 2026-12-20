namespace Wtq.Services.KWin.Dto;

/// <summary>
/// Container class for responses sent by the wtq.kwin.js script.
/// </summary>
public class KWinGetWindowListResponse
{
	[JsonPropertyName("windows")]
	public ICollection<KWinWindow> Windows { get; set; } = [];
}
