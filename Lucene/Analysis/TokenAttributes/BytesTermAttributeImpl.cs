using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Implementation class for <see cref="BytesTermAttribute"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class BytesTermAttributeImpl : AttributeImpl, BytesTermAttribute, TermToBytesRefAttribute
{
    /*required*/
    private BytesRef bytes;
    /// <summary>
    /// Initialize this attribute with no bytes.
    /// </summary>
    public BytesTermAttributeImpl()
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
        BytesTermAttributeImpl other = (BytesTermAttributeImpl)target;
        other.bytes = bytes == null ? null : BytesRef.DeepCopyOf(bytes);
    }

    public override AttributeImpl Clone()
    {
        BytesTermAttributeImpl c = (BytesTermAttributeImpl)base.Clone();
        CopyTo(c);
        return c;
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(TermToBytesRefAttribute), "bytes", bytes);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is BytesTermAttributeImpl that))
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
