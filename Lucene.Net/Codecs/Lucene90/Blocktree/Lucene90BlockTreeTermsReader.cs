using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Fst;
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

namespace Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
public sealed class Lucene90BlockTreeTermsReader : FieldsProducer
{
    internal static readonly Outputs<BytesRef> FST_OUTPUTS = ByteSequenceOutputs.GetSingleton();
    internal static readonly BytesRef NO_OUTPUT = FST_OUTPUTS.GetNoOutput();
    internal static readonly int OUTPUT_FLAGS_NUM_BITS = 2;
    internal static readonly int OUTPUT_FLAGS_MASK = 0x3;
    internal static readonly int OUTPUT_FLAG_IS_FLOOR = 0x1;
    internal static readonly int OUTPUT_FLAG_HAS_TERMS = 0x2;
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
    /// Version that encode output as MSB VLong for better outputs sharing in FST, see GITHUB#12620.
    /// </summary>
    public static readonly int VERSION_MSB_VLONG_OUTPUT = 1;
    /// <summary>
    /// The version that specialize arc store for continuous label in FST.
    /// </summary>
    public static readonly int VERSION_FST_CONTINUOUS_ARCS = 2;
    /// <summary>
    /// Current terms format.
    /// </summary>
    public static readonly int VERSION_CURRENT = VERSION_FST_CONTINUOUS_ARCS;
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
    public Lucene90BlockTreeTermsReader(PostingsReaderBase postingsReader, SegmentReadState state)
    {
        bool success = false;
        this.postingsReader = postingsReader;
        this.segment = state.segmentInfo.name;
        try
        {
            string termsName = IndexFileNames.SegmentFileName(segment, state.segmentSuffix, TERMS_EXTENSION);
            termsIn = state.directory.OpenInput(termsName, state.context);
            version = CodecUtil.CheckIndexHeader(termsIn, TERMS_CODEC_NAME, VERSION_START, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            string indexName = IndexFileNames.SegmentFileName(segment, state.segmentSuffix, TERMS_INDEX_EXTENSION);
            indexIn = state.directory.OpenInput(indexName, state.context.WithReadAdvice(ReadAdvice.RANDOM_PRELOAD));
            CodecUtil.CheckIndexHeader(indexIn, TERMS_INDEX_CODEC_NAME, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
            // Read per-field details
            string metaName = IndexFileNames.SegmentFileName(segment, state.segmentSuffix, TERMS_META_EXTENSION);
            IntObjectHashMap<FieldReader> fieldMap = null;
            Exception priorE = null;
            long indexLength = -1, termsLength = -1;
            using (Org.Apache.Lucene.Store.ChecksumIndexInput metaIn = state.directory.OpenChecksumInput(metaName))
            {
                try
                {
                    CodecUtil.CheckIndexHeader(metaIn, TERMS_META_CODEC_NAME, version, version, state.segmentInfo.GetId(), state.segmentSuffix);
                    postingsReader.Init(metaIn, state);
                    int numFields = metaIn.ReadVInt();
                    if (numFields < 0)
                    {
                        throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid numFields: " + numFields, metaIn);
                    }

                    fieldMap = new IntObjectHashMap(numFields);
                    for (int i = 0; i < numFields; ++i)
                    {
                        int field = metaIn.ReadVInt();
                        long numTerms = metaIn.ReadVLong();
                        if (numTerms <= 0)
                        {
                            throw new Org.Apache.Lucene.Index.CorruptIndexException("Illegal numTerms for field number: " + field, metaIn);
                        }

                        BytesRef rootCode = ReadBytesRef(metaIn);
                        FieldInfo fieldInfo = state.fieldInfos.FieldInfo(field);
                        if (fieldInfo == null)
                        {
                            throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid field number: " + field, metaIn);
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
                            if (!(maxTerm.Equals(minTerm)))
                                Debug.Fail("maxTerm.Equals(minTerm)");
                            // save heap for edge case of a single term only so min == max
                            maxTerm = minTerm;
                        }

                        if (docCount < 0 || docCount > state.segmentInfo.MaxDoc())
                        {
                            // #docs with field must be <= #docs
                            throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid docCount: " + docCount + " maxDoc: " + state.segmentInfo.MaxDoc(), metaIn);
                        }

                        if (sumDocFreq < docCount)
                        {
                            // #postings must be >= #docs with field
                            throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid sumDocFreq: " + sumDocFreq + " docCount: " + docCount, metaIn);
                        }

                        if (sumTotalTermFreq < sumDocFreq)
                        {
                            // #positions must be >= #postings
                            throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid sumTotalTermFreq: " + sumTotalTermFreq + " sumDocFreq: " + sumDocFreq, metaIn);
                        }

                        long indexStartFP = metaIn.ReadVLong();
                        FieldReader previous = fieldMap.Put(fieldInfo.number, new FieldReader(this, fieldInfo, numTerms, rootCode, sumTotalTermFreq, sumDocFreq, docCount, indexStartFP, metaIn, indexIn, minTerm, maxTerm));
                        if (previous != null)
                        {
                            throw new Org.Apache.Lucene.Index.CorruptIndexException("duplicate field: " + fieldInfo.name, metaIn);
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
            success = true;
        }
        finally
        {
            if (!success)
            {
                // this.close() will close in:
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    private static BytesRef ReadBytesRef(IndexInput @in)
    {
        int numBytes = @in.ReadVInt();
        if (numBytes < 0)
        {
            throw new Org.Apache.Lucene.Index.CorruptIndexException("invalid bytes length: " + numBytes, @in);
        }

        BytesRef bytes = new BytesRef(numBytes);
        bytes.length = numBytes;
        @in.ReadBytes(bytes.bytes, 0, numBytes);
        return bytes;
    }

    private static IList<string> SortFieldNames(IntObjectHashMap<FieldReader> fieldMap, FieldInfos fieldInfos)
    {
        IList<string> fieldNames = new List(fieldMap.Count);
        foreach (IntCursor fieldNumber in fieldMap.Keys())
        {
            fieldNames.Add(fieldInfos.FieldInfo(fieldNumber.value).name);
        }

        fieldNames.Sort(null);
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
            fieldMap.Clear();
        }
    }

    public override IEnumerator<string> GetEnumerator()
    {
        return fieldList.GetEnumerator();
    }

    public override Terms Terms(string field)
    {
        if (!(field != null))
            Debug.Fail("field!=null");
        FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
        return fieldInfo == null ? null : fieldMap[fieldInfo.number];
    }

    public override int Size()
    {
        return fieldMap.Count();
    }

    public override void CheckIntegrity()
    {
        // terms index
        CodecUtil.ChecksumEntireFile(indexIn);
        // term dictionary
        CodecUtil.ChecksumEntireFile(termsIn);
        // postings
        postingsReader.CheckIntegrity();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fieldMap.Count + ",delegate=" + postingsReader + ")";
    }
}
