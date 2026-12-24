namespace Lucene.Util.Mutable;

/// <summary>
/// Base class for all mutable values.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class MutableValue : IComparable<MutableValue>
{
    public bool exists = true;
    public abstract void Copy(MutableValue source);
    public abstract MutableValue Duplicate();
    public abstract bool EqualsSameType(object other);
    public abstract int CompareSameType(object other);
    public abstract object ToObject();
    public virtual bool Exists()
    {
        return exists;
    }

    public virtual int CompareTo(MutableValue other)
    {
        Type c1 = this.GetType();
        Type c2 = other.GetType();
        if (c1 != c2)
        {
            int c = c1.GetHashCode() - c2.GetHashCode();
            if (c == 0)
            {
                c = string.CompareOrdinal(c1.GetCanonicalName(), c2.GetCanonicalName());
            }

            return c;
        }

        return CompareSameType(other);
    }

    public override bool Equals(object other)
    {
        return (GetType() == other.GetType()) && this.EqualsSameType(other);
    }

    public abstract override int GetHashCode();
    public override string ToString()
    {
        return Exists() ? ToObject().ToString() : "(null)";
    }
}
