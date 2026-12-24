using Lucene.Codecs;
using Lucene.Codecs.Uniformsplit;
using Lucene.Codecs.Uniformsplit.Sharedterms;
using Lucene.Index;
using Lucene.Store;

namespace Lucene.Tests.Codecs.Uniformsplit.Sharedterms;

public class STUniformSplitRot13PostingsFormat : UniformSplitRot13PostingsFormat
{
    public STUniformSplitRot13PostingsFormat() : base("STUniformSplitRot13", false)
    {
    }

    protected override FieldsConsumer CreateFieldsConsumer(SegmentWriteState segmentWriteState, PostingsWriterBase postingsWriter)
    {
        return new AnonymousSTUniformSplitTermsWriter(postingsWriter, segmentWriteState, UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, GetBlockEncoder(), this);
    }

    private sealed class AnonymousSTUniformSplitTermsWriter : STUniformSplitTermsWriter
    {
        protected override void WriteDictionary(IndexDictionary.Builder dictionaryBuilder)
        {
            this.pclass.RecordBlockEncodingCall();
            base.WriteDictionary(dictionaryBuilder);
            this.pclass.RecordDictionaryEncodingCall();
        }

        protected override void WriteEncodedFieldsMetadata(ByteBuffersDataOutput fieldsOutput)
        {
            this.pclass.RecordBlockEncodingCall();
            base.WriteEncodedFieldsMetadata(fieldsOutput);
            this.pclass.RecordFieldsMetadataEncodingCall();
        }

        private readonly Lucene.Codecs.PostingsWriterBase postingsWriter;
        private readonly Lucene.Index.SegmentWriteState segmentWriteState;
        private readonly int targetNumBlockLines;
        private readonly int deltaNumLines;
        private readonly Lucene.Codecs.Uniformsplit.BlockEncoder blockEncoder;
        private readonly STUniformSplitRot13PostingsFormat pclass;
        public AnonymousSTUniformSplitTermsWriter(Lucene.Codecs.PostingsWriterBase postingsWriter, Lucene.Index.SegmentWriteState segmentWriteState, int targetNumBlockLines, int deltaNumLines, Lucene.Codecs.Uniformsplit.BlockEncoder blockEncoder, STUniformSplitRot13PostingsFormat pclass) : base(postingsWriter, segmentWriteState, targetNumBlockLines, deltaNumLines, blockEncoder)
        {
            this.postingsWriter = postingsWriter;
            this.segmentWriteState = segmentWriteState;
            this.pclass = pclass;
        }
    }

    protected override FieldsProducer CreateFieldsProducer(SegmentReadState segmentReadState, PostingsReaderBase postingsReader)
    {
        return new STUniformSplitTermsReader(postingsReader, segmentReadState, GetBlockDecoder(), dictionaryOnHeap);
    }
}
