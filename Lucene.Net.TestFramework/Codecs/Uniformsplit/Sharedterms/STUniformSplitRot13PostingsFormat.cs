using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Uniformsplit;
using Org.Apache.Lucene.Codecs.Uniformsplit.Sharedterms;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Codecs.Uniformsplit;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Codecs.Uniformsplit.Sharedterms;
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

        private readonly Org.Apache.Lucene.Codecs.PostingsWriterBase postingsWriter;
        private readonly Org.Apache.Lucene.Index.SegmentWriteState segmentWriteState;
        private readonly int targetNumBlockLines;
        private readonly int deltaNumLines;
        private readonly Org.Apache.Lucene.Codecs.Uniformsplit.BlockEncoder blockEncoder;
        private readonly STUniformSplitRot13PostingsFormat pclass;
        public AnonymousSTUniformSplitTermsWriter(Org.Apache.Lucene.Codecs.PostingsWriterBase postingsWriter, Org.Apache.Lucene.Index.SegmentWriteState segmentWriteState, int targetNumBlockLines, int deltaNumLines, Org.Apache.Lucene.Codecs.Uniformsplit.BlockEncoder blockEncoder, STUniformSplitRot13PostingsFormat pclass) : base(postingsWriter, segmentWriteState, targetNumBlockLines, deltaNumLines, blockEncoder)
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