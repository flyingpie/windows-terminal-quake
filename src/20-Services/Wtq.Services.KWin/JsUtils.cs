namespace Wtq.Services.KWin;

public static class JsUtils
{
	/// <summary>
	/// TODO: Maybe use a custom converter to write booleans as "true" instead of "True" (without quotes).
	/// </summary>
	public static string ToJsBoolean(bool b) => b.ToString().ToLowerInvariant();
}
