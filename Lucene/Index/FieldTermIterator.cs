using Lucene.Util;

namespace Lucene.Index;

public abstract class FieldTermIterator : BytesRefIterator
{
    /// <summary>
    /// Returns current field. This method should not be called after iteration is done. Note that you
    /// may use == to detect a change in field.
    /// </summary>
    internal abstract string Field();
    public abstract Lucene.Util.BytesRef Next();
}
