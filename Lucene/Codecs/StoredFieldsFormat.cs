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
    public abstract StoredFieldsReader FieldsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, FieldInfos fn, Lucene.Store.IOContext context);
    /// <summary>
    /// Returns a {@link StoredFieldsWriter} to write stored fields.
    /// </summary>
    public abstract StoredFieldsWriter FieldsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context);
}
