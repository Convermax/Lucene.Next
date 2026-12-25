using Lucene.Codecs.Lucene104;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.Memory;

/// <summary>
/// FST term dict + Lucene50PBF
/// </summary>
public sealed class FSTPostingsFormat : PostingsFormat
{
    public FSTPostingsFormat() : base("FST50")
    {
    }

    public override string ToString()
    {
        return Name;
    }

    public override FieldsConsumer GetFieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase postingsWriter = new Lucene104PostingsWriter(state);
        try
        {
            return new FSTTermsWriter(state, postingsWriter);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsWriter);
            throw;
        }
    }

    public override FieldsProducer GetFieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postingsReader = new Lucene104PostingsReader(state);
        try
        {
            return new FSTTermsReader(state, postingsReader);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, postingsReader);
            throw;
        }
    }
}
