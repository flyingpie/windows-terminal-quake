namespace Wtq.Utils;

public sealed class ExampleValueAttribute(object value) : Attribute
{
	public object Value { get; } = value;
}
