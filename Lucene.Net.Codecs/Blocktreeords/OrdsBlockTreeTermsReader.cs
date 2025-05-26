using Org.Apache.Lucene.Codecs;
using static Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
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

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
public sealed class OrdsBlockTreeTermsReader : FieldsProducer
{
    // Open input to the main terms dict file (_X.tio)
    internal readonly IndexInput @in;
    // private static final boolean DEBUG = BlockTreeTermsWriter.DEBUG;
    // Reads the terms dict entries, to gather state to
    // produce DocsEnum on demand
    internal readonly PostingsReaderBase postingsReader;
    private readonly TreeMap<string, OrdsFieldReader> fields = new TreeMap();
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public OrdsBlockTreeTermsReader(PostingsReaderBase postingsReader, SegmentReadState state)
    {
        this.postingsReader = postingsReader;
        string termsFile = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, OrdsBlockTreeTermsWriter.TERMS_EXTENSION);
        @in = state.directory.OpenInput(termsFile, state.context);
        bool success = false;
        IndexInput indexIn = null;
        try
        {
            int version = CodecUtil.CheckIndexHeader(@in, OrdsBlockTreeTermsWriter.TERMS_CODEC_NAME, OrdsBlockTreeTermsWriter.VERSION_START, OrdsBlockTreeTermsWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexFile = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, OrdsBlockTreeTermsWriter.TERMS_INDEX_EXTENSION);
            indexIn = state.directory.OpenInput(indexFile, state.context);
            int indexVersion = CodecUtil.CheckIndexHeader(indexIn, OrdsBlockTreeTermsWriter.TERMS_INDEX_CODEC_NAME, OrdsBlockTreeTermsWriter.VERSION_START, OrdsBlockTreeTermsWriter.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            if (indexVersion != version)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("mixmatched version files: " + @in + "=" + version + "," + indexIn + "=" + indexVersion, indexIn);
            }

            // verify
            CodecUtil.ChecksumEntireFile(indexIn);
            // Have PostingsReader init itself
            postingsReader.Init(@in, state);
            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FOOTER_MAGIC + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(@in);
            // Read per-field details
            SeekDir(@in);
            SeekDir(indexIn);
            int numFields = @in.ReadVInt();
            if (numFields < 0)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid numFields: " + numFields, @in);
            }

            for (int i = 0; i < numFields; i++)
            {
                int field = @in.ReadVInt();
                long numTerms = @in.ReadVLong();
                if (!(numTerms >= 0))
                    Debug.Fail("numTerms>=0");
                // System.out.println("read field=" + field + " numTerms=" + numTerms + " i=" + i);
                int numBytes = @in.ReadVInt();
                BytesRef code = new BytesRef(new byte[numBytes]);
                @in.ReadBytes(code.bytes, 0, numBytes);
                code.length = numBytes;
                Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output rootCode = OrdsBlockTreeTermsWriter.FST_OUTPUTS.NewOutput(code, 0, numTerms);
                FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                if (!(fieldInfo != null))
                    Debug.Fail("field=" + field);
                if (!(numTerms <= int.MaxValue))
                    Debug.Fail("numTerms<=int.MaxValue");
                long sumTotalTermFreq = @in.ReadVLong();
                // when frequencies are omitted, sumDocFreq=totalTermFreq and we only write one value
                long sumDocFreq = fieldInfo.GetIndexOptions() == IndexOptions.DOCS ? sumTotalTermFreq : @in.ReadVLong();
                int docCount = @in.ReadVInt();
                BytesRef minTerm = ReadBytesRef(@in);
                BytesRef maxTerm = ReadBytesRef(@in);
                if (docCount < 0 || docCount > state.segmentInfo.MaxDoc())
                {
                    // #docs with field must be <= #docs
                    throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid docCount: " + docCount + " maxDoc: " + state.segmentInfo.MaxDoc(), @in);
                }

                if (sumDocFreq < docCount)
                {
                    // #postings must be >= #docs with field
                    throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid sumDocFreq: " + sumDocFreq + " docCount: " + docCount, @in);
                }

                if (sumTotalTermFreq < sumDocFreq)
                {
                    // #positions must be >= #postings
                    throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid sumTotalTermFreq: " + sumTotalTermFreq + " sumDocFreq: " + sumDocFreq, @in);
                }

                long indexStartFP = indexIn.ReadVLong();
                OrdsFieldReader previous = fields.Put(fieldInfo.name, new OrdsFieldReader(this, fieldInfo, numTerms, rootCode, sumTotalTermFreq, sumDocFreq, docCount, indexStartFP, indexIn, minTerm, maxTerm));
                if (previous != null)
                {
                    throw new Org.Apache.Lucene.Index.CorruptIndexException("duplicate field: " + fieldInfo.name, @in);
                }
            }

            indexIn.Dispose();
            success = true;
        }
        finally
        {
            if (!success)
            {
                // this.close() will close in:
                IOUtils.CloseWhileHandlingException(indexIn, this);
            }
        }
    }

    private static BytesRef ReadBytesRef(IndexInput @in)
    {
        BytesRef bytes = new BytesRef();
        bytes.length = @in.ReadVInt();
        bytes.bytes = new byte[bytes.length];
        @in.ReadBytes(bytes.bytes, 0, bytes.length);
        return bytes;
    }

    /// <summary>
    /// Seek {@code input} to the directory offset.
    /// </summary>
    private void SeekDir(IndexInput input)
    {
        input.Seek(input.Length() - CodecUtil.FooterLength() - 8);
        long dirOffset = input.ReadLong();
        input.Seek(dirOffset);
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(@in, postingsReader);
        }
        finally
        {
            // Clear so refs to terms index is GCable even if
            // app hangs onto us:
            fields.Clear();
        }
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
    }

    public override Terms Terms(string field)
    {
        if (!(field != null))
            Debug.Fail("field!=null");
        return fields[field];
    }

    public override int Size()
    {
        return fields.Count();
    }

    public override void CheckIntegrity()
    {
        // term dictionary
        CodecUtil.ChecksumEntireFile(@in);
        // postings
        postingsReader.CheckIntegrity();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fields.Count + ",delegate=" + postingsReader.ToString() + ")";
    }
}
