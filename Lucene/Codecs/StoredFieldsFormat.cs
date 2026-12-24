using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs;

public abstract class StoredFieldsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldsFormat()
    {
    }

    /// <summary>
    /// Returns a {@link StoredFieldsReader} to load stored fields.
    /// </summary>
    public abstract StoredFieldsReader FieldsReader(Directory directory, SegmentInfo si, FieldInfos fn, IOContext context);
    /// <summary>
    /// Returns a {@link StoredFieldsWriter} to write stored fields.
    /// </summary>
    public abstract StoredFieldsWriter FieldsWriter(Directory directory, SegmentInfo si, IOContext context);
}
