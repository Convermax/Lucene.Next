using Lucene.Codecs;

namespace Lucene.Index;

/// <summary>
/// Abstract base class implementing a <see cref="DocValuesProducer"/> that has no doc values.
/// </summary>
public abstract class EmptyDocValuesProducer : DocValuesProducer
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected EmptyDocValuesProducer()
    {
    }

    public override NumericDocValues GetNumeric(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override BinaryDocValues GetBinary(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override SortedDocValues GetSorted(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override SortedNumericDocValues GetSortedNumeric(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override DocValuesSkipper GetSkipper(FieldInfo field)
    {
        throw new NotSupportedException();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Closes this doc values producer.
    /// </summary>
    public override void Dispose()
    {
        throw new NotSupportedException();
    }
}
