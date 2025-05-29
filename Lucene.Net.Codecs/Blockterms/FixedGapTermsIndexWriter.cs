using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Codecs.Blockterms;
public class FixedGapTermsIndexWriter : TermsIndexWriterBase
{
    protected Org.Apache.Lucene.Store.IndexOutput @out;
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
    private readonly IList<SimpleFieldWriter> fields = new List();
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
        bool success = false;
        try
        {
            CodecUtil.WriteIndexHeader(@out, CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            @out.WriteVInt(termIndexInterval);
            @out.WriteVInt(PackedInts.VERSION_CURRENT);
            @out.WriteVInt(BLOCKSIZE);
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(@out);
            }
        }
    }

    public override FieldWriter AddField(FieldInfo field, long termsFilePointer)
    {
        // System.out.println("FGW: addFfield=" + field.name);
        SimpleFieldWriter writer = new SimpleFieldWriter(field, termsFilePointer);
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
        private MonotonicBlockPackedWriter termOffsets = new MonotonicBlockPackedWriter(offsetsBuffer, BLOCKSIZE);
        private long currentOffset;
        private ByteBuffersDataOutput addressBuffer = ByteBuffersDataOutput.NewResettableInstance();
        private MonotonicBlockPackedWriter termAddresses = new MonotonicBlockPackedWriter(addressBuffer, BLOCKSIZE);
        private readonly BytesRefBuilder lastTerm = new BytesRefBuilder();
        internal SimpleFieldWriter(FieldInfo fieldInfo, long termsFilePointer)
        {
            this.fieldInfo = fieldInfo;
            indexStart = this.pclass.@out.GetFilePointer();
            termsStart = termsFilePointer;
            // we write terms+1 offsets, term n's length is n+1 - n
            try
            {
                termOffsets.Add(0L);
            }
            catch (System.IO.IOException bogus)
            {
                throw new Exception(bogus);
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
                indexedTermLength = IndexedTermPrefixLength(lastTerm.Get(), text);
            }

            this.pclass.// System.out.println("FGW: add text=" + text.utf8ToString() + " " + text + " fp=" +
            // termsFilePointer);
            // write only the min prefix that shows the diff
            // against prior term
            @out.WriteBytes(text.bytes, text.offset, indexedTermLength);
            // save delta terms pointer
            termAddresses.Add(termsFilePointer - termsStart);
            // save term length (in bytes)
            if (!(indexedTermLength <= short.MaxValue))
                Debug.Fail("indexedTermLength<=short.MaxValue");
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
            bool success = false;
            try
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
                success = true;
            }
            finally
            {
                if (success)
                {
                    IOUtils.Dispose(@out);
                }
                else
                {
                    IOUtils.CloseWhileHandlingException(@out);
                }

                @out = null;
            }
        }
    }

    private void WriteTrailer(long dirStart)
    {
        @out.WriteLong(dirStart);
    }
}