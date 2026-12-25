using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// plain text stored fields format.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextStoredFieldsFormat : StoredFieldsFormat
{
    public override StoredFieldsReader GetFieldsReader(Directory directory, SegmentInfo si, FieldInfos fn, IOContext context)
    {
        return new SimpleTextStoredFieldsReader(directory, si, fn, context);
    }

    public override StoredFieldsWriter GetFieldsWriter(Directory directory, SegmentInfo si, IOContext context)
    {
        return new SimpleTextStoredFieldsWriter(directory, si.Name, context);
    }
}
