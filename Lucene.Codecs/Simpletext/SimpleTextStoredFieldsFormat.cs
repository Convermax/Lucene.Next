using Lucene.Index;

namespace Lucene.Codecs.Simpletext;

public class SimpleTextStoredFieldsFormat : StoredFieldsFormat
{
    public override StoredFieldsReader FieldsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, FieldInfos fn, Lucene.Store.IOContext context)
    {
        return new SimpleTextStoredFieldsReader(directory, si, fn, context);
    }

    public override StoredFieldsWriter FieldsWriter(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context)
    {
        return new SimpleTextStoredFieldsWriter(directory, si.name, context);
    }
}
