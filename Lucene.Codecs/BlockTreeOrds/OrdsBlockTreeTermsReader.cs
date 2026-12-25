using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.BlockTreeOrds;

/// <summary>
/// See <see cref="OrdsBlockTreeTermsWriter"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class OrdsBlockTreeTermsReader : FieldsProducer
{
    // Open input to the main terms dict file (_X.tio)
    internal readonly IndexInput @in;
    // private static final boolean DEBUG = BlockTreeTermsWriter.DEBUG;
    // Reads the terms dict entries, to gather state to
    // produce DocsEnum on demand
    internal readonly PostingsReaderBase postingsReader;
    private readonly TreeMap<string, OrdsFieldReader> fields = new TreeMap<string, OrdsFieldReader>();
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public OrdsBlockTreeTermsReader(PostingsReaderBase postingsReader, SegmentReadState state)
    {
        this.postingsReader = postingsReader;
        string termsFile = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, OrdsBlockTreeTermsWriter.TermsExtension);
        @in = state.Directory.OpenInput(termsFile, state.Context);
        IndexInput indexIn = null;
        try
        {
            int version = CodecUtil.CheckIndexHeader(@in, OrdsBlockTreeTermsWriter.TermsCodecName, OrdsBlockTreeTermsWriter.VersionStart, OrdsBlockTreeTermsWriter.VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
            string indexFile = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, OrdsBlockTreeTermsWriter.TermsIndexExtension);
            indexIn = state.Directory.OpenInput(indexFile, state.Context);
            int indexVersion = CodecUtil.CheckIndexHeader(indexIn, OrdsBlockTreeTermsWriter.TermsIndexCodecName, OrdsBlockTreeTermsWriter.VersionStart, OrdsBlockTreeTermsWriter.VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
            if (indexVersion != version)
            {
                throw new CorruptIndexException("mixmatched version files: " + @in + "=" + version + "," + indexIn + "=" + indexVersion, indexIn);
            }

            // verify
            CodecUtil.ChecksumEntireFile(indexIn);
            // Have PostingsReader init itself
            postingsReader.Init(@in, state);
            // NOTE: data file is too costly to verify checksum against all the bytes on open,
            // but for now we at least verify proper structure of the checksum footer: which looks
            // for FooterMagic + algorithmID. This is cheap and can detect some forms of corruption
            // such as file truncation.
            CodecUtil.RetrieveChecksum(@in);
            // Read per-field details
            SeekDir(@in);
            SeekDir(indexIn);
            int numFields = @in.ReadVInt();
            if (numFields < 0)
            {
                throw new CorruptIndexException("invalid numFields: " + numFields, @in);
            }

            for (int i = 0; i < numFields; i++)
            {
                int field = @in.ReadVInt();
                long numTerms = @in.ReadVLong();
                if (Asserts.Enabled && !(numTerms >= 0))
                    throw new InvalidOperationException("numTerms>=0");
                // System.out.println("read field=" + field + " numTerms=" + numTerms + " i=" + i);
                int numBytes = @in.ReadVInt();
                BytesRef code = new BytesRef(new byte[numBytes]);
                @in.ReadBytes(code.Bytes, 0, numBytes);
                code.Length = numBytes;
                FSTOrdsOutputs.Output rootCode = OrdsBlockTreeTermsWriter.FstOutputs.NewOutput(code, 0, numTerms);
                FieldInfo fieldInfo = state.FieldInfos.GetFieldInfo(field);
                if (Asserts.Enabled && !(fieldInfo != null))
                    throw new InvalidOperationException("field=" + field);
                if (Asserts.Enabled && !(numTerms <= int.MaxValue))
                    throw new InvalidOperationException("numTerms<=int.MaxValue");
                long sumTotalTermFreq = @in.ReadVLong();
                // when frequencies are omitted, sumDocFreq=totalTermFreq and we only write one value
                long sumDocFreq = fieldInfo.IndexOptions == IndexOptions.Docs ? sumTotalTermFreq : @in.ReadVLong();
                int docCount = @in.ReadVInt();
                BytesRef minTerm = ReadBytesRef(@in);
                BytesRef maxTerm = ReadBytesRef(@in);
                if (docCount < 0 || docCount > state.SegmentInfo.MaxDoc)
                {
                    // #docs with field must be <= #docs
                    throw new CorruptIndexException("invalid docCount: " + docCount + " maxDoc: " + state.SegmentInfo.MaxDoc, @in);
                }

                if (sumDocFreq < docCount)
                {
                    // #postings must be >= #docs with field
                    throw new CorruptIndexException("invalid sumDocFreq: " + sumDocFreq + " docCount: " + docCount, @in);
                }

                if (sumTotalTermFreq < sumDocFreq)
                {
                    // #positions must be >= #postings
                    throw new CorruptIndexException("invalid sumTotalTermFreq: " + sumTotalTermFreq + " sumDocFreq: " + sumDocFreq, @in);
                }

                long indexStartFP = indexIn.ReadVLong();
                OrdsFieldReader previous = fields.Put(fieldInfo.Name, new OrdsFieldReader(this, fieldInfo, numTerms, rootCode, sumTotalTermFreq, sumDocFreq, docCount, indexStartFP, indexIn, minTerm, maxTerm));
                if (previous != null)
                {
                    throw new CorruptIndexException("duplicate field: " + fieldInfo.Name, @in);
                }
            }

            indexIn.Dispose();
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, indexIn, this);
            throw;
        }
    }

    private static BytesRef ReadBytesRef(IndexInput @in)
    {
        BytesRef bytes = new BytesRef();
        bytes.Length = @in.ReadVInt();
        bytes.Bytes = new byte[bytes.Length];
        @in.ReadBytes(bytes.Bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>
    /// Seek <c>input</c> to the directory offset.
    /// </summary>
    private void SeekDir(IndexInput input)
    {
        input.Seek(input.Length - CodecUtil.FooterLength - 8);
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

    public override Terms GetTerms(string field)
    {
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        return fields.GetValueOrDefault(field);
    }

    public override int Count => fields.Count();

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        // term dictionary
        CodecUtil.ChecksumEntireFile(@in, merge);
        // postings
        postingsReader.CheckIntegrity(merge);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fields.Count + ",delegate=" + postingsReader.ToString() + ")";
    }
}
