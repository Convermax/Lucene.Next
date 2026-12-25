using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Implementation class for <see cref="IBytesTermAttribute"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class BytesTermAttribute : AttributeImpl, IBytesTermAttribute, ITermToBytesRefAttribute
{
    /*required*/
    private BytesRef bytes;
    /// <summary>
    /// Initialize this attribute with no bytes.
    /// </summary>
    public BytesTermAttribute()
    {
    }

    public virtual BytesRef GetBytesRef()
    {
        return bytes;
    }

    public virtual void SetBytesRef(BytesRef bytes)
    {
        this.bytes = bytes;
    }

    public override void Clear()
    {
        this.bytes = null;
    }

    public override void CopyTo(AttributeImpl target)
    {
        BytesTermAttribute other = (BytesTermAttribute)target;
        other.bytes = bytes == null ? null : BytesRef.DeepCopyOf(bytes);
    }

    public override AttributeImpl Clone()
    {
        BytesTermAttribute c = (BytesTermAttribute)base.Clone();
        CopyTo(c);
        return c;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(ITermToBytesRefAttribute), "bytes", bytes);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is BytesTermAttribute that))
        {
            return false;
        }

        return Objects.Equals(bytes, that.bytes);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(bytes);
    }
}
