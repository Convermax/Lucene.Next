using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Codecs.Blockterms;
public class BlockTermsWriter : FieldsConsumer
{
    internal static readonly string CODEC_NAME = "BlockTermsWriter";
    // Initial format
    public static readonly int VERSION_START = 4;
    public static readonly int VERSION_CURRENT = VERSION_START;
    /// <summary>
    /// Extension of terms file
    /// </summary>
    internal static readonly string TERMS_EXTENSION = "tib";
    protected Lucene.Store.IndexOutput @out;
    internal readonly PostingsWriterBase postingsWriter;
    internal readonly FieldInfos fieldInfos;
    internal FieldInfo currentField;
    private readonly TermsIndexWriterBase termsIndexWriter;
    private readonly int maxDoc;
    private record FieldMetaData(FieldInfo fieldInfo, long numTerms, long termsStartPointer, long sumTotalTermFreq, long sumDocFreq, int docCount): ValidatedRecord
    {
        protected override void Validate()
        {
            if (Asserts.Enabled && !(numTerms > 0))
                throw new InvalidOperationException("numTerms>0");
        }
    }

    private readonly IList<FieldMetaData> fields = new List<FieldMetaData>();
    public BlockTermsWriter(TermsIndexWriterBase termsIndexWriter, SegmentWriteState state, PostingsWriterBase postingsWriter)
    {
        string termsFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_EXTENSION);
        this.termsIndexWriter = termsIndexWriter;
        maxDoc = state.segmentInfo.MaxDoc();
        @out = state.directory.CreateOutput(termsFileName, state.context);
        try
        {
            fieldInfos = state.fieldInfos;
            CodecUtil.WriteIndexHeader(@out, CODEC_NAME, VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            currentField = null;
            this.postingsWriter = postingsWriter;
            // segment = state.segmentName;
            // System.out.println("BTW.init seg=" + state.segmentName);
            // have consumer write its format/header
            postingsWriter.Init(@out, state);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @out);
            throw;
        }
    }

    public override void Write(Fields fields, NormsProducer norms)
    {
        foreach (string field in fields)
        {
            Terms terms = fields.Terms(field);
            if (terms == null)
            {
                continue;
            }

            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            TermsWriter termsWriter = AddField(fieldInfos.FieldInfo(field));
            while (true)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    break;
                }

                termsWriter.Write(term, termsEnum, norms);
            }

            termsWriter.Finish();
        }
    }

    private TermsWriter AddField(FieldInfo field)
    {
        // System.out.println("\nBTW.addField seg=" + segment + " field=" + field.name);
        if (Asserts.Enabled && !(currentField == null || string.CompareOrdinal(currentField.name, field.name) < 0))
            throw new InvalidOperationException("currentField==null||currentField.name.CompareTo(field.name)<0");
        currentField = field;
        TermsIndexWriterBase.FieldWriter fieldIndexWriter = termsIndexWriter.AddField(field, @out.GetFilePointer());
        return new TermsWriter(fieldIndexWriter, field, postingsWriter, this);
    }

    public override void Dispose()
    {
        if (@out != null)
        {
            try
            {
                long dirStart = @out.GetFilePointer();
                @out.WriteVInt(fields.Count);
                foreach (FieldMetaData field in fields)
                {
                    @out.WriteVInt(field.fieldInfo.number);
                    @out.WriteVLong(field.numTerms);
                    @out.WriteVLong(field.termsStartPointer);
                    if (field.fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                    {
                        @out.WriteVLong(field.sumTotalTermFreq);
                    }

                    @out.WriteVLong(field.sumDocFreq);
                    @out.WriteVInt(field.docCount);
                }

                WriteTrailer(dirStart);
                CodecUtil.WriteFooter(@out);
            }
            finally
            {
                IOUtils.Dispose(@out, postingsWriter, termsIndexWriter);
                @out = null;
            }
        }
    }

    private void WriteTrailer(long dirStart)
    {
        @out.WriteLong(dirStart);
    }

    private class TermEntry
    {
        public readonly BytesRefBuilder term = new BytesRefBuilder();
        public BlockTermState state;
    }

    internal class TermsWriter
    {
        private readonly FieldInfo fieldInfo;
        private readonly PostingsWriterBase postingsWriter;
        private readonly long termsStartPointer;
        private long numTerms;
        private readonly TermsIndexWriterBase.FieldWriter fieldIndexWriter;
        private readonly FixedBitSet docsSeen;
        internal long sumTotalTermFreq;
        internal long sumDocFreq;
        internal int docCount;
        private TermEntry[] pendingTerms;
        private int pendingCount;
        internal TermsWriter(TermsIndexWriterBase.FieldWriter fieldIndexWriter, FieldInfo fieldInfo, PostingsWriterBase postingsWriter, BlockTermsWriter pclass)
        {
            this.pclass = pclass;
            this.fieldInfo = fieldInfo;
            this.fieldIndexWriter = fieldIndexWriter;
            this.docsSeen = new FixedBitSet(this.pclass.maxDoc);
            pendingTerms = new TermEntry[32];
            for (int i = 0; i < pendingTerms.Length; i++)
            {
                pendingTerms[i] = new TermEntry();
            }

            termsStartPointer = this.pclass.@out.GetFilePointer();
            this.postingsWriter = postingsWriter;
            postingsWriter.SetField(fieldInfo);
        }

        private readonly BytesRefBuilder lastPrevTerm = new BytesRefBuilder();
        internal virtual void Write(BytesRef text, Lucene.Index.TermsEnum termsEnum, NormsProducer norms)
        {
            BlockTermState state = postingsWriter.WriteTerm(text, termsEnum, docsSeen, norms);
            if (state == null)
            {
                // No docs for this term:
                return;
            }

            sumDocFreq += state.docFreq;
            sumTotalTermFreq += state.totalTermFreq;
            if (Asserts.Enabled && !(state.docFreq > 0))
                throw new InvalidOperationException("state.docFreq>0");
            TermStats stats = new TermStats(state.docFreq, state.totalTermFreq);
            bool isIndexTerm = fieldIndexWriter.CheckIndexTerm(text, stats);
            if (isIndexTerm)
            {
                if (pendingCount > 0)
                {
                    // Instead of writing each term, live, we gather terms
                    // in RAM in a pending buffer, and then write the
                    // entire block in between index terms:
                    FlushBlock();
                }

                fieldIndexWriter.Add(text, stats, this.pclass.@out.GetFilePointer()); // System.out.println("  index term!");
            }

            pendingTerms = ArrayUtil.Grow(pendingTerms, pendingCount + 1);
            for (int i = pendingCount; i < pendingTerms.Length; i++)
            {
                pendingTerms[i] = new TermEntry();
            }

            TermEntry te = pendingTerms[pendingCount];
            te.term.CopyBytes(text);
            te.state = state;
            pendingCount++;
            numTerms++;
        }

        // Finishes all terms in this field
        internal virtual void Finish()
        {
            if (pendingCount > 0)
            {
                FlushBlock();
            }

            this.pclass.// EOF marker:
            @out.WriteVInt(0);
            fieldIndexWriter.Finish(this.pclass.@out.GetFilePointer());
            if (numTerms > 0)
            {
                this.pclass.fields.Add(new FieldMetaData(fieldInfo, numTerms, termsStartPointer, fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS) ? sumTotalTermFreq : -1, sumDocFreq, docsSeen.Cardinality()));
            }
        }

        private int SharedPrefix(BytesRef term1, BytesRef term2)
        {
            if (Asserts.Enabled && !(term1.offset == 0))
                throw new InvalidOperationException("term1.offset==0");
            if (Asserts.Enabled && !(term2.offset == 0))
                throw new InvalidOperationException("term2.offset==0");
            int pos1 = 0;
            int pos1End = pos1 + Math.Min(term1.length, term2.length);
            int pos2 = 0;
            while (pos1 < pos1End)
            {
                if (term1.bytes[pos1] != term2.bytes[pos2])
                {
                    return pos1;
                }

                pos1++;
                pos2++;
            }

            return pos1;
        }

        private readonly ByteBuffersDataOutput bytesWriter = ByteBuffersDataOutput.NewResettableInstance();
        private void FlushBlock()
        {
            // System.out.println("BTW.flushBlock seg=" + segment + " pendingCount=" + pendingCount + "
            // fp=" + out.getFilePointer());
            // First pass: compute common prefix for all terms
            // in the block, against term before first term in
            // this block:
            int commonPrefix = SharedPrefix(lastPrevTerm.Get(), pendingTerms[0].term.Get());
            for (int termCount = 1; termCount < pendingCount; termCount++)
            {
                commonPrefix = Math.Min(commonPrefix, SharedPrefix(lastPrevTerm.Get(), pendingTerms[termCount].term.Get()));
            }

            this.pclass.@out.WriteVInt(pendingCount);
            this.pclass.@out.WriteVInt(commonPrefix);
            // 2nd pass: write suffixes, as separate byte[] blob
            for (int termCount = 0; termCount < pendingCount; termCount++)
            {
                int suffix = pendingTerms[termCount].term.Length() - commonPrefix;
                // TODO: cutover to better intblock codec, instead
                // of interleaving here:
                bytesWriter.WriteVInt(suffix);
                bytesWriter.WriteBytes(pendingTerms[termCount].term.Bytes(), commonPrefix, suffix);
            }

            this.pclass.@out.WriteVInt(checked((int)bytesWriter.Size()));
            bytesWriter.CopyTo(this.pclass.@out);
            bytesWriter.Reset();
            // 3rd pass: write the freqs as byte[] blob
            // TODO: cutover to better intblock codec.  simple64?
            // write prefix, suffix first:
            for (int termCount = 0; termCount < pendingCount; termCount++)
            {
                BlockTermState state = pendingTerms[termCount].state;
                if (Asserts.Enabled && !(state != null))
                    throw new InvalidOperationException("state!=null");
                bytesWriter.WriteVInt(state.docFreq);
                if (fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                {
                    bytesWriter.WriteVLong(state.totalTermFreq - state.docFreq);
                }
            }

            this.pclass.@out.WriteVInt(checked((int)bytesWriter.Size()));
            bytesWriter.CopyTo(this.pclass.@out);
            bytesWriter.Reset();
            // 4th pass: write the metadata
            bool absolute = true;
            for (int termCount = 0; termCount < pendingCount; termCount++)
            {
                BlockTermState state = pendingTerms[termCount].state;
                postingsWriter.EncodeTerm(bytesWriter, fieldInfo, state, absolute);
                absolute = false;
            }

            this.pclass.@out.WriteVInt(checked((int)bytesWriter.Size()));
            bytesWriter.CopyTo(this.pclass.@out);
            bytesWriter.Reset();
            lastPrevTerm.CopyBytes(pendingTerms[pendingCount - 1].term);
            pendingCount = 0;
        }

        private readonly BlockTermsWriter pclass;
    }
}