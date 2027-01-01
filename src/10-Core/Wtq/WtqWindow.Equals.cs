namespace Wtq;

public abstract partial class WtqWindow
{
	public static bool operator ==(WtqWindow? left, WtqWindow? right)
	{
		if (ReferenceEquals(left, right))
		{
			return true;
		}

		if (ReferenceEquals(null, left))
		{
			return false;
		}

		if (ReferenceEquals(null, right))
		{
			return false;
		}

		return left.Equals(right);
	}

	public static bool operator !=(WtqWindow? left, WtqWindow? right) => !(left == right);

	public override bool Equals(object? obj)
	{
		if (ReferenceEquals(null, obj))
		{
			return false;
		}

		if (ReferenceEquals(this, obj))
		{
			return true;
		}

		return obj.GetType() == GetType() && Equals((WtqWindow)obj);
	}

	public bool Equals(WtqWindow? other)
	{
		if (ReferenceEquals(null, other))
		{
			return false;
		}

		if (ReferenceEquals(this, other))
		{
			return true;
		}

		return Id.Equals(other.Id, StringComparison.Ordinal);
	}

	public bool Equals(WtqWindow? x, WtqWindow? y)
	{
		if (ReferenceEquals(x, y))
		{
			return true;
		}

		if (x is null)
		{
			return false;
		}

		if (y is null)
		{
			return false;
		}

		if (x.GetType() != y.GetType())
		{
			return false;
		}

		return x.Id.Equals(y.Id, StringComparison.Ordinal);
	}

	public int GetHashCode(WtqWindow obj)
	{
		Guard.Against.Null(obj);

		return obj.Id.GetHashCode(StringComparison.Ordinal);
	}

	public override int GetHashCode() => Id.GetHashCode(StringComparison.Ordinal);
}
