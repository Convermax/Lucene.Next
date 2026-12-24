using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Controls the format of stored fields
/// </summary>
public abstract class StoredFieldsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldsFormat()
    {
    }

    /// <summary>
    /// Returns a <see cref="StoredFieldsReader"/> to load stored fields.
    /// </summary>
    public abstract StoredFieldsReader FieldsReader(Directory directory, SegmentInfo si, FieldInfos fn, IOContext context);
    /// <summary>
    /// Returns a <see cref="StoredFieldsWriter"/> to write stored fields.
    /// </summary>
    public abstract StoredFieldsWriter FieldsWriter(Directory directory, SegmentInfo si, IOContext context);
}
