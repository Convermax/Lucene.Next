using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Codecs.BlockTerms;

/// <summary>
/// Selects every Nth term as and index term, and hold term bytes (mostly) fully expanded in memory.
/// This terms index supports seeking by ord. See <see cref="VariableGapTermsIndexWriter"/> for a more
/// memory efficient terms index that does not support seeking by ord.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FixedGapTermsIndexWriter : TermsIndexWriterBase
{
    protected IndexOutput @out;
    /// <summary>
    /// Extension of terms index file
    /// </summary>
    internal static readonly string TERMS_INDEX_EXTENSION = "tii";
    internal static readonly string CODEC_NAME = "FixedGapTermsIndex";
    internal static readonly int VERSION_START = 4;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    internal static readonly int BLOCKSIZE = 4096;
    private readonly int termIndexInterval;
    public static readonly int DEFAULT_TERM_INDEX_INTERVAL = 32;
    private readonly IList<SimpleFieldWriter> fields = new List<SimpleFieldWriter>();
    public FixedGapTermsIndexWriter(SegmentWriteState state) : this(state, DEFAULT_TERM_INDEX_INTERVAL)
    {
    }

    public FixedGapTermsIndexWriter(SegmentWriteState state, int termIndexInterval)
    {
        if (termIndexInterval <= 0)
        {
            throw new ArgumentException("invalid termIndexInterval: " + termIndexInterval);
        }

        this.termIndexInterval = termIndexInterval;
        string indexFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_INDEX_EXTENSION);
        @out = state.directory.CreateOutput(indexFileName, state.context);
        try
        {
            CodecUtil.WriteIndexHeader(@out, CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            @out.WriteVInt(termIndexInterval);
            @out.WriteVInt(PackedInts.VERSION_CURRENT);
            @out.WriteVInt(BLOCKSIZE);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @out);
            throw;
        }
    }

    public override FieldWriter AddField(FieldInfo field, long termsFilePointer)
    {
        // System.out.println("FGW: addFfield=" + field.name);
        SimpleFieldWriter writer = new SimpleFieldWriter(field, termsFilePointer, this);
        fields.Add(writer);
        return writer;
    }

    /// <summary>
    /// NOTE: if your codec does not sort in unicode code point order, you must override this method,
    /// to simply return indexedTerm.length.
    /// </summary>
    protected virtual int IndexedTermPrefixLength(BytesRef priorTerm, BytesRef indexedTerm)
    {
        // As long as codec sorts terms in unicode codepoint
        // order, we can safely strip off the non-distinguishing
        // suffix to save RAM in the loaded terms index.
        return StringHelper.SortKeyLength(priorTerm, indexedTerm);
    }

    private class SimpleFieldWriter : FieldWriter
    {
        internal readonly FieldInfo fieldInfo;
        internal int numIndexTerms;
        internal readonly long indexStart;
        internal readonly long termsStart;
        internal long packedIndexStart;
        internal long packedOffsetsStart;
        private long numTerms;
        private ByteBuffersDataOutput offsetsBuffer = ByteBuffersDataOutput.NewResettableInstance();
        private MonotonicBlockPackedWriter termOffsets;
        private long currentOffset;
        private ByteBuffersDataOutput addressBuffer = ByteBuffersDataOutput.NewResettableInstance();
        private MonotonicBlockPackedWriter termAddresses;
        private readonly BytesRefBuilder lastTerm = new BytesRefBuilder();
        internal SimpleFieldWriter(FieldInfo fieldInfo, long termsFilePointer, FixedGapTermsIndexWriter pclass)
        {
            this.pclass = pclass;
            termOffsets = new MonotonicBlockPackedWriter(offsetsBuffer, BLOCKSIZE);
            termAddresses = new MonotonicBlockPackedWriter(addressBuffer, BLOCKSIZE);
            this.fieldInfo = fieldInfo;
            indexStart = this.pclass.@out.GetFilePointer();
            termsStart = termsFilePointer;
            // we write terms+1 offsets, term n's length is n+1 - n
            try
            {
                termOffsets.Add(0L);
            }
            catch (IOException bogus)
            {
                throw new Exception(nameof(IOException), bogus);
            }
        }

        public override bool CheckIndexTerm(BytesRef text, TermStats stats)
        {
            // First term is first indexed term:
            // System.out.println("FGW: checkIndexTerm text=" + text.utf8ToString());
            if (0 == (numTerms++ % this.pclass.termIndexInterval))
            {
                return true;
            }
            else
            {
                if (0 == numTerms % this.pclass.termIndexInterval)
                {
                    // save last term just before next index term so we
                    // can compute wasted suffix
                    lastTerm.CopyBytes(text);
                }

                return false;
            }
        }

        public override void Add(BytesRef text, TermStats stats, long termsFilePointer)
        {
            int indexedTermLength;
            if (numIndexTerms == 0)
            {
                // no previous term: no bytes to write
                indexedTermLength = 0;
            }
            else
            {
                indexedTermLength = this.pclass.IndexedTermPrefixLength(lastTerm.Get(), text);
            }

            this.pclass.// System.out.println("FGW: add text=" + text.utf8ToString() + " " + text + " fp=" +
            // termsFilePointer);
            // write only the min prefix that shows the diff
            // against prior term
            @out.WriteBytes(text.bytes, text.offset, indexedTermLength);
            // save delta terms pointer
            termAddresses.Add(termsFilePointer - termsStart);
            // save term length (in bytes)
            if (Asserts.Enabled && !(indexedTermLength <= short.MaxValue))
                throw new InvalidOperationException("indexedTermLength<=short.MaxValue");
            currentOffset += indexedTermLength;
            termOffsets.Add(currentOffset);
            lastTerm.CopyBytes(text);
            numIndexTerms++;
        }

        public override void Finish(long termsFilePointer)
        {
            // write primary terms dict offsets
            packedIndexStart = this.pclass.@out.GetFilePointer();
            // relative to our indexStart
            termAddresses.Finish();
            addressBuffer.CopyTo(this.pclass.@out);
            packedOffsetsStart = this.pclass.@out.GetFilePointer();
            // write offsets into the byte[] terms
            termOffsets.Finish();
            offsetsBuffer.CopyTo(this.pclass.@out);
            // our referrer holds onto us, while other fields are
            // being written, so don't tie up this RAM:
            termOffsets = termAddresses = null;
            addressBuffer = null;
            offsetsBuffer = null;
        }

        private readonly FixedGapTermsIndexWriter pclass;
    }

    public override void Dispose()
    {
        if (@out != null)
        {
            try
            {
                using (IndexOutput _ = @out)
                {
                    long dirStart = @out.GetFilePointer();
                    int fieldCount = fields.Count;
                    int nonNullFieldCount = 0;
                    for (int i = 0; i < fieldCount; i++)
                    {
                        SimpleFieldWriter field = fields[i];
                        if (field.numIndexTerms > 0)
                        {
                            nonNullFieldCount++;
                        }
                    }

                    @out.WriteVInt(nonNullFieldCount);
                    for (int i = 0; i < fieldCount; i++)
                    {
                        SimpleFieldWriter field = fields[i];
                        if (field.numIndexTerms > 0)
                        {
                            @out.WriteVInt(field.fieldInfo.number);
                            @out.WriteVInt(field.numIndexTerms);
                            @out.WriteVLong(field.termsStart);
                            @out.WriteVLong(field.indexStart);
                            @out.WriteVLong(field.packedIndexStart);
                            @out.WriteVLong(field.packedOffsetsStart);
                        }
                    }

                    WriteTrailer(dirStart);
                    CodecUtil.WriteFooter(@out);
                }
            }
            finally
            {
                @out = null;
            }
        }
    }

    private void WriteTrailer(long dirStart)
    {
        @out.WriteLong(dirStart);
    }
}
