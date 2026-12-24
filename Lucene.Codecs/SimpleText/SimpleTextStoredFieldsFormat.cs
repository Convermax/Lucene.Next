using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

public class SimpleTextStoredFieldsFormat : StoredFieldsFormat
{
    public override StoredFieldsReader FieldsReader(Directory directory, SegmentInfo si, FieldInfos fn, IOContext context)
    {
        return new SimpleTextStoredFieldsReader(directory, si, fn, context);
    }

    public override StoredFieldsWriter FieldsWriter(Directory directory, SegmentInfo si, IOContext context)
    {
        return new SimpleTextStoredFieldsWriter(directory, si.name, context);
    }
}
