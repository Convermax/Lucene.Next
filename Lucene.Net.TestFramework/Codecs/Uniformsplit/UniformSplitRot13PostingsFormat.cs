using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene912;
using Org.Apache.Lucene.Codecs.Uniformsplit;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Codecs.Uniformsplit;
public class UniformSplitRot13PostingsFormat : PostingsFormat
{
    public static volatile bool encoderCalled;
    public static volatile bool decoderCalled;
    public static volatile bool blocksEncoded;
    public static volatile bool fieldsMetadataEncoded;
    public static volatile bool dictionaryEncoded;
    protected readonly bool dictionaryOnHeap;
    public UniformSplitRot13PostingsFormat() : this("UniformSplitRot13", false)
    {
    }

    protected UniformSplitRot13PostingsFormat(string name, bool dictionaryOnHeap) : base(name)
    {
        this.dictionaryOnHeap = dictionaryOnHeap;
    }

    public static void ResetEncodingFlags()
    {
        encoderCalled = false;
        decoderCalled = false;
        blocksEncoded = false;
        fieldsMetadataEncoded = false;
        dictionaryEncoded = false;
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState segmentWriteState)
    {
        PostingsWriterBase postingsWriter = new Lucene912PostingsWriter(segmentWriteState);
        bool success = false;
        try
        {
            FieldsConsumer fieldsConsumer = CreateFieldsConsumer(segmentWriteState, postingsWriter);
            success = true;
            return fieldsConsumer;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsWriter);
            }
        }
    }

    protected virtual FieldsConsumer CreateFieldsConsumer(SegmentWriteState segmentWriteState, PostingsWriterBase postingsWriter)
    {
        return new AnonymousUniformSplitTermsWriter(postingsWriter, segmentWriteState, UniformSplitTermsWriter.DEFAULT_TARGET_NUM_BLOCK_LINES, UniformSplitTermsWriter.DEFAULT_DELTA_NUM_LINES, GetBlockEncoder(), this);
    }

    private sealed class AnonymousUniformSplitTermsWriter : UniformSplitTermsWriter
    {
        protected override void WriteDictionary(IndexDictionary.Builder dictionaryBuilder)
        {
            this.pclass.RecordBlockEncodingCall();
            base.WriteDictionary(dictionaryBuilder);
            this.pclass.RecordDictionaryEncodingCall();
        }

        protected override void WriteEncodedFieldsMetadata(ByteBuffersDataOutput fieldsOutput)
        {
            base.WriteEncodedFieldsMetadata(fieldsOutput);
            this.pclass.RecordFieldsMetadataEncodingCall();
        }

        private readonly Org.Apache.Lucene.Codecs.PostingsWriterBase postingsWriter;
        private readonly Org.Apache.Lucene.Index.SegmentWriteState segmentWriteState;
        private readonly int targetNumBlockLines;
        private readonly int deltaNumLines;
        private readonly Org.Apache.Lucene.Codecs.Uniformsplit.BlockEncoder blockEncoder;
        private readonly UniformSplitRot13PostingsFormat pclass;
        public AnonymousUniformSplitTermsWriter(Org.Apache.Lucene.Codecs.PostingsWriterBase postingsWriter, Org.Apache.Lucene.Index.SegmentWriteState segmentWriteState, int targetNumBlockLines, int deltaNumLines, Org.Apache.Lucene.Codecs.Uniformsplit.BlockEncoder blockEncoder, UniformSplitRot13PostingsFormat pclass) : base(postingsWriter, segmentWriteState, targetNumBlockLines, deltaNumLines, blockEncoder)
        {
            this.postingsWriter = postingsWriter;
            this.segmentWriteState = segmentWriteState;
            this.pclass = pclass;
        }
    }

    protected virtual void RecordBlockEncodingCall()
    {
        if (encoderCalled)
        {
            blocksEncoded = true;
            encoderCalled = false;
        }
    }

    protected virtual void RecordFieldsMetadataEncodingCall()
    {
        if (encoderCalled)
        {
            fieldsMetadataEncoded = true;
            encoderCalled = false;
        }
    }

    protected virtual void RecordDictionaryEncodingCall()
    {
        if (encoderCalled)
        {
            dictionaryEncoded = true;
            encoderCalled = false;
        }
    }

    protected virtual BlockEncoder GetBlockEncoder()
    {
        return ((blockBytes, length) =>
        {
            byte[] encodedBytes = Rot13CypherTestUtil.Encode(blockBytes, Math.ToIntExact(length));
            return new AnonymousWritableBytes(encodedBytes);
        });
    }

    private sealed class AnonymousWritableBytes : BlockEncoder.WritableBytes
    {
        public long Size()
        {
            return encodedBytes.length;
        }

        public void WriteTo(Org.Apache.Lucene.Store.DataOutput dataOutput)
        {
            encoderCalled = true;
            dataOutput.WriteBytes(encodedBytes, 0, encodedBytes.length);
        }

        private readonly byte[] encodedBytes;
        public AnonymousWritableBytes(byte[] encodedBytes)
        {
            this.encodedBytes = encodedBytes;
        }
    }

    public override FieldsProducer FieldsProducer(SegmentReadState segmentReadState)
    {
        PostingsReaderBase postingsReader = new Lucene912PostingsReader(segmentReadState);
        bool success = false;
        try
        {
            FieldsProducer fieldsProducer = CreateFieldsProducer(segmentReadState, postingsReader);
            success = true;
            return fieldsProducer;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(postingsReader);
            }
        }
    }

    protected virtual FieldsProducer CreateFieldsProducer(SegmentReadState segmentReadState, PostingsReaderBase postingsReader)
    {
        return new UniformSplitTermsReader(postingsReader, segmentReadState, GetBlockDecoder(), dictionaryOnHeap);
    }

    protected virtual BlockDecoder GetBlockDecoder()
    {
        return ((blockBytes, length) =>
        {
            decoderCalled = true;
            return new BytesRef(Rot13CypherTestUtil.Decode(blockBytes, length));
        });
    }
}