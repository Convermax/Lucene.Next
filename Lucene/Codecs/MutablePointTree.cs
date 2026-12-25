using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// One leaf <see cref="Lucene.Index.PointValues.IPointTree"/> whose order of points can be changed. This class is useful for codecs
/// to optimize flush.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class MutablePointTree : PointValues.IPointTree
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected MutablePointTree()
    {
    }

    /// <summary>
    /// Set <c>packedValue</c> with a reference to the packed bytes of the i-th value.
    /// </summary>
    public abstract void GetValue(int i, BytesRef packedValue);
    /// <summary>
    /// Get the k-th byte of the i-th value.
    /// </summary>
    public abstract byte GetByteAt(int i, int k);
    /// <summary>
    /// Return the doc ID of the i-th value.
    /// </summary>
    public abstract int GetDocID(int i);
    /// <summary>
    /// Swap the i-th and j-th values.
    /// </summary>
    public abstract void Swap(int i, int j);
    /// <summary>
    /// Save the i-th value into the j-th position in temporary storage.
    /// </summary>
    public abstract void Save(int i, int j);
    /// <summary>
    /// Restore values between i-th and j-th(excluding) in temporary storage into original storage.
    /// </summary>
    public abstract void Restore(int i, int j);
    public PointValues.IPointTree Clone()
    {
        throw new NotSupportedException();
    }

    public bool MoveToChild()
    {
        return false;
    }

    public bool MoveToSibling()
    {
        return false;
    }

    public bool MoveToParent()
    {
        return false;
    }

    public virtual byte[] MinPackedValue
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public virtual byte[] MaxPackedValue
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public virtual void VisitDocIDs(PointValues.IntersectVisitor visitor)
    {
        throw new NotSupportedException();
    }

    public abstract long Count { get; }
    public abstract void VisitDocValues(PointValues.IntersectVisitor visitor);
    object ICloneable.Clone()
    {
        return Clone();
    }
}
