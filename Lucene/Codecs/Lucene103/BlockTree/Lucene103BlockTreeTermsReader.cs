using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// <para>
/// A block-based terms index and dictionary that assigns terms to variable length blocks according
/// to how they share prefixes. The terms index is a prefix trie whose leaves are term blocks. The
/// advantage of this approach is that seekExact is often able to determine a term cannot exist
/// without doing any IO, and intersection with Automata is very fast. Note that this terms
/// dictionary has its own fixed terms index (ie, it does not support a pluggable terms index
/// implementation).
/// </para>
/// <para>
/// <b>NOTE</b>: this terms dictionary supports min/maxItemsPerBlock during indexing to control
/// how much memory the terms index uses.
/// </para>
/// <para>
/// The data structure used by this implementation is very similar to a burst trie
/// (http://citeseer.ist.psu.edu/viewdoc/summary?doi=10.1.1.18.3499), but with added logic to break
/// up too-large blocks of all terms sharing a given prefix into smaller ones.
/// </para>
/// <para>
/// Use <c>Lucene.Index.CheckIndex</c> with the <c>-verbose</c> option to see
/// summary statistics on the blocks in the dictionary.
/// </para>
/// <para>
/// See <see cref="Lucene103BlockTreeTermsWriter"/>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene103BlockTreeTermsReader : FieldsProducer
{
    /// <summary>
    /// Extension of terms file
    /// </summary>
    internal static readonly string TERMS_EXTENSION = "tim";
    internal static readonly string TERMS_CODEC_NAME = "BlockTreeTermsDict";
    /// <summary>
    /// Initial terms format.
    /// </summary>
    public static readonly int VERSION_START = 0;
    /// <summary>
    /// Current terms format.
    /// </summary>
    public static readonly int VERSION_CURRENT = VERSION_START;
    /// <summary>
    /// Extension of terms index file
    /// </summary>
    internal static readonly string TERMS_INDEX_EXTENSION = "tip";
    internal static readonly string TERMS_INDEX_CODEC_NAME = "BlockTreeTermsIndex";
    /// <summary>
    /// Extension of terms meta file
    /// </summary>
    internal static readonly string TERMS_META_EXTENSION = "tmd";
    internal static readonly string TERMS_META_CODEC_NAME = "BlockTreeTermsMeta";
    // Open input to the main terms dict file (_X.tib)
    internal readonly IndexInput termsIn;
    // Open input to the terms index file (_X.tip)
    internal readonly IndexInput indexIn;
    // private static final boolean DEBUG = BlockTreeTermsWriter.DEBUG;
    // Reads the terms dict entries, to gather state to
    // produce DocsEnum on demand
    internal readonly PostingsReaderBase postingsReader;
    private readonly FieldInfos fieldInfos;
    private readonly IntObjectHashMap<FieldReader> fieldMap;
    private readonly IList<string> fieldList;
    internal readonly string segment;
    internal readonly int version;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene103BlockTreeTermsReader(PostingsReaderBase postingsReader, SegmentReadState state)
    {
        this.postingsReader = postingsReader;
        this.segment = state.segmentInfo.name;
        try
        {
            string termsName = IndexFileNames.SegmentFileName(segment, state.segmentSuffix, TERMS_EXTENSION);
            termsIn = state.directory.OpenInput(termsName, state.context.WithHints(FileTypeHint.DATA));
            version = CodecUtil.CheckIndexHeader(termsIn, TERMS_CODEC_NAME, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexName = IndexFileNames.SegmentFileName(segment, state.segmentSuffix, TERMS_INDEX_EXTENSION);
            indexIn = state.directory.OpenInput(indexName, state.context.WithHints(FileTypeHint.INDEX));
            CodecUtil.CheckIndexHeader(indexIn, TERMS_INDEX_CODEC_NAME, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
            // Read per-field details
            string metaName = IndexFileNames.SegmentFileName(segment, state.segmentSuffix, TERMS_META_EXTENSION);
            IntObjectHashMap<FieldReader> fieldMap = null;
            Exception priorE = null;
            long indexLength = -1, termsLength = -1;
            using (ChecksumIndexInput metaIn = state.directory.OpenChecksumInput(metaName))
            {
                try
                {
                    CodecUtil.CheckIndexHeader(metaIn, TERMS_META_CODEC_NAME, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
                    postingsReader.Init(metaIn, state);
                    int numFields = metaIn.ReadVInt();
                    if (numFields < 0)
                    {
                        throw new CorruptIndexException("invalid numFields: " + numFields, metaIn);
                    }

                    fieldMap = new IntObjectHashMap<FieldReader>(numFields);
                    for (int i = 0; i < numFields; ++i)
                    {
                        int field = metaIn.ReadVInt();
                        long numTerms = metaIn.ReadVLong();
                        if (numTerms <= 0)
                        {
                            throw new CorruptIndexException("Illegal numTerms for field number: " + field, metaIn);
                        }

                        FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                        if (fieldInfo == null)
                        {
                            throw new CorruptIndexException("invalid field number: " + field, metaIn);
                        }

                        long sumTotalTermFreq = metaIn.ReadVLong();
                        // when frequencies are omitted, sumDocFreq=sumTotalTermFreq and only one value is
                        // written.
                        long sumDocFreq = fieldInfo.GetIndexOptions() == IndexOptions.DOCS ? sumTotalTermFreq : metaIn.ReadVLong();
                        int docCount = metaIn.ReadVInt();
                        BytesRef minTerm = ReadBytesRef(metaIn);
                        BytesRef maxTerm = ReadBytesRef(metaIn);
                        if (numTerms == 1)
                        {
                            if (Asserts.Enabled && !maxTerm.Equals(minTerm))
                                throw new InvalidOperationException("maxTerm.Equals(minTerm)");
                            // save heap for edge case of a single term only so min == max
                            maxTerm = minTerm;
                        }

                        if (docCount < 0 || docCount > state.segmentInfo.MaxDoc())
                        {
                            // #docs with field must be <= #docs
                            throw new CorruptIndexException("invalid docCount: " + docCount + " maxDoc: " + state.segmentInfo.MaxDoc(), metaIn);
                        }

                        if (sumDocFreq < docCount)
                        {
                            // #postings must be >= #docs with field
                            throw new CorruptIndexException("invalid sumDocFreq: " + sumDocFreq + " docCount: " + docCount, metaIn);
                        }

                        if (sumTotalTermFreq < sumDocFreq)
                        {
                            // #positions must be >= #postings
                            throw new CorruptIndexException("invalid sumTotalTermFreq: " + sumTotalTermFreq + " sumDocFreq: " + sumDocFreq, metaIn);
                        }

                        FieldReader previous = fieldMap.Put(fieldInfo.number, new FieldReader(this, fieldInfo, numTerms, sumTotalTermFreq, sumDocFreq, docCount, metaIn, indexIn, minTerm, maxTerm));
                        if (previous != null)
                        {
                            throw new CorruptIndexException("duplicate field: " + fieldInfo.name, metaIn);
                        }
                    }

                    indexLength = metaIn.ReadLong();
                    termsLength = metaIn.ReadLong();
                }
                catch (Exception exception)
                {
                    priorE = exception;
                }
                finally
                {
                    if (metaIn != null)
                    {
                        CodecUtil.CheckFooter(metaIn, priorE);
                    }
                    else if (priorE != null)
                    {
                        IOUtils.RethrowAlways(priorE);
                    }
                }
            }

            // At this point the checksum of the meta file has been verified so the lengths are likely
            // correct
            CodecUtil.RetrieveChecksum(indexIn, indexLength);
            CodecUtil.RetrieveChecksum(termsIn, termsLength);
            fieldInfos = state.fieldInfos;
            this.fieldMap = fieldMap;
            this.fieldList = SortFieldNames(fieldMap, state.fieldInfos);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    private static BytesRef ReadBytesRef(IndexInput @in)
    {
        int numBytes = @in.ReadVInt();
        if (numBytes < 0)
        {
            throw new CorruptIndexException("invalid bytes length: " + numBytes, @in);
        }

        BytesRef bytes = new BytesRef(numBytes);
        bytes.length = numBytes;
        @in.ReadBytes(bytes.bytes, 0, numBytes);
        return bytes;
    }

    private static IList<string> SortFieldNames(IntObjectHashMap<FieldReader> fieldMap, FieldInfos fieldInfos)
    {
        List<string> fieldNames = new List<string>(fieldMap.Size());
        foreach (IntCursor fieldNumber in fieldMap.Keys())
        {
            fieldNames.Add(fieldInfos.FieldInfo(fieldNumber.value).name);
        }

        ((IList<string>)fieldNames).Sort(StringComparer.Ordinal);
        return Collections.UnmodifiableList(fieldNames);
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(indexIn, termsIn, postingsReader);
        }
        finally
        {
            // Clear so refs to terms index is GCable even if
            // app hangs onto us:
            fieldMap?.Clear();
        }
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return fieldList.GetEnumerator();
    }

    public override Terms Terms(string field)
    {
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
        return fieldInfo == null ? null : fieldMap[fieldInfo.number];
    }

    public override int Size()
    {
        return fieldMap.Count();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        // terms index
        CodecUtil.ChecksumEntireFile(indexIn, merge);
        // term dictionary
        CodecUtil.ChecksumEntireFile(termsIn, merge);
        // postings
        postingsReader.CheckIntegrity(merge);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fieldMap.Size() + ",delegate=" + postingsReader + ")";
    }
}
