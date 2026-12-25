using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.BlockTerms;

/// <summary>
/// Writes terms dict, block-encoding (column stride) each term's metadata for each set of terms
/// between two index terms.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockTermsWriter : FieldsConsumer
{
    internal static readonly string CodecName = "BlockTermsWriter";
    // Initial format
    public static readonly int VersionStart = 4;
    public static readonly int VersionCurrent = VersionStart;
    /// <summary>
    /// Extension of terms file
    /// </summary>
    internal static readonly string TermsExtension = "tib";
    protected IndexOutput @out;
    internal readonly PostingsWriterBase postingsWriter;
    internal readonly FieldInfos fieldInfos;
    internal FieldInfo currentField;
    private readonly TermsIndexWriterBase termsIndexWriter;
    private readonly int maxDoc;
    private record FieldMetaData(FieldInfo FieldInfo, long NumTerms, long TermsStartPointer, long SumTotalTermFreq, long SumDocFreq, int DocCount) : ValidatedRecord
    {
        protected override void Validate()
        {
            if (Asserts.Enabled && !(NumTerms > 0))
                throw new InvalidOperationException("numTerms>0");
        }
    }

    private readonly IList<FieldMetaData> fields = new List<FieldMetaData>();
    public BlockTermsWriter(TermsIndexWriterBase termsIndexWriter, SegmentWriteState state, PostingsWriterBase postingsWriter)
    {
        string termsFileName = IndexFileNames.SegmentFileName(state.SegmentInfo.Name, state.SegmentSuffix, TermsExtension);
        this.termsIndexWriter = termsIndexWriter;
        maxDoc = state.SegmentInfo.MaxDoc;
        @out = state.Directory.CreateOutput(termsFileName, state.Context);
        try
        {
            fieldInfos = state.FieldInfos;
            CodecUtil.WriteIndexHeader(@out, CodecName, VersionCurrent, state.SegmentInfo.Id, state.SegmentSuffix);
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
            Terms terms = fields.GetTerms(field);
            if (terms == null)
            {
                continue;
            }

            TermsEnum termsEnum = terms.GetIterator();
            TermsWriter termsWriter = AddField(fieldInfos.GetFieldInfo(field));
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
        if (Asserts.Enabled && !(currentField == null || string.CompareOrdinal(currentField.Name, field.Name) < 0))
            throw new InvalidOperationException("currentField==null||currentField.name.CompareTo(field.name)<0");
        currentField = field;
        TermsIndexWriterBase.FieldWriter fieldIndexWriter = termsIndexWriter.AddField(field, @out.FilePointer);
        return new TermsWriter(fieldIndexWriter, field, postingsWriter, this);
    }

    public override void Dispose()
    {
        if (@out != null)
        {
            try
            {
                long dirStart = @out.FilePointer;
                @out.WriteVInt(fields.Count);
                foreach (FieldMetaData field in fields)
                {
                    @out.WriteVInt(field.FieldInfo.Number);
                    @out.WriteVLong(field.NumTerms);
                    @out.WriteVLong(field.TermsStartPointer);
                    if (field.FieldInfo.IndexOptions != IndexOptions.Docs)
                    {
                        @out.WriteVLong(field.SumTotalTermFreq);
                    }

                    @out.WriteVLong(field.SumDocFreq);
                    @out.WriteVInt(field.DocCount);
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
        public readonly BytesRefBuilder Term = new BytesRefBuilder();
        public BlockTermState State;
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

            termsStartPointer = this.pclass.@out.FilePointer;
            this.postingsWriter = postingsWriter;
            postingsWriter.SetField(fieldInfo);
        }

        private readonly BytesRefBuilder lastPrevTerm = new BytesRefBuilder();
        internal virtual void Write(BytesRef text, TermsEnum termsEnum, NormsProducer norms)
        {
            BlockTermState state = postingsWriter.WriteTerm(text, termsEnum, docsSeen, norms);
            if (state == null)
            {
                // No docs for this term:
                return;
            }

            sumDocFreq += state.DocFreq;
            sumTotalTermFreq += state.TotalTermFreq;
            if (Asserts.Enabled && !(state.DocFreq > 0))
                throw new InvalidOperationException("state.docFreq>0");
            TermStats stats = new TermStats(state.DocFreq, state.TotalTermFreq);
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

                fieldIndexWriter.Add(text, stats, this.pclass.@out.FilePointer); // System.out.println("  index term!");
            }

            pendingTerms = ArrayUtil.Grow(pendingTerms, pendingCount + 1);
            for (int i = pendingCount; i < pendingTerms.Length; i++)
            {
                pendingTerms[i] = new TermEntry();
            }

            TermEntry te = pendingTerms[pendingCount];
            te.Term.CopyBytes(text);
            te.State = state;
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
            fieldIndexWriter.Finish(this.pclass.@out.FilePointer);
            if (numTerms > 0)
            {
                this.pclass.fields.Add(new FieldMetaData(fieldInfo, numTerms, termsStartPointer, fieldInfo.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs) ? sumTotalTermFreq : -1, sumDocFreq, docsSeen.Cardinality()));
            }
        }

        private int SharedPrefix(BytesRef term1, BytesRef term2)
        {
            if (Asserts.Enabled && !(term1.Offset == 0))
                throw new InvalidOperationException("term1.offset==0");
            if (Asserts.Enabled && !(term2.Offset == 0))
                throw new InvalidOperationException("term2.offset==0");
            int pos1 = 0;
            int pos1End = pos1 + Math.Min(term1.Length, term2.Length);
            int pos2 = 0;
            while (pos1 < pos1End)
            {
                if (term1.Bytes[pos1] != term2.Bytes[pos2])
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
            // fp=" + out.FilePointer);
            // First pass: compute common prefix for all terms
            // in the block, against term before first term in
            // this block:
            int commonPrefix = SharedPrefix(lastPrevTerm.Get(), pendingTerms[0].Term.Get());
            for (int termCount = 1; termCount < pendingCount; termCount++)
            {
                commonPrefix = Math.Min(commonPrefix, SharedPrefix(lastPrevTerm.Get(), pendingTerms[termCount].Term.Get()));
            }

            this.pclass.@out.WriteVInt(pendingCount);
            this.pclass.@out.WriteVInt(commonPrefix);
            // 2nd pass: write suffixes, as separate byte[] blob
            for (int termCount = 0; termCount < pendingCount; termCount++)
            {
                int suffix = pendingTerms[termCount].Term.Length - commonPrefix;
                // TODO: cutover to better intblock codec, instead
                // of interleaving here:
                bytesWriter.WriteVInt(suffix);
                bytesWriter.WriteBytes(pendingTerms[termCount].Term.Bytes, commonPrefix, suffix);
            }

            this.pclass.@out.WriteVInt(checked((int)bytesWriter.Count));
            bytesWriter.CopyTo(this.pclass.@out);
            bytesWriter.Reset();
            // 3rd pass: write the freqs as byte[] blob
            // TODO: cutover to better intblock codec.  simple64?
            // write prefix, suffix first:
            for (int termCount = 0; termCount < pendingCount; termCount++)
            {
                BlockTermState state = pendingTerms[termCount].State;
                if (Asserts.Enabled && !(state != null))
                    throw new InvalidOperationException("state!=null");
                bytesWriter.WriteVInt(state.DocFreq);
                if (fieldInfo.IndexOptions != IndexOptions.Docs)
                {
                    bytesWriter.WriteVLong(state.TotalTermFreq - state.DocFreq);
                }
            }

            this.pclass.@out.WriteVInt(checked((int)bytesWriter.Count));
            bytesWriter.CopyTo(this.pclass.@out);
            bytesWriter.Reset();
            // 4th pass: write the metadata
            bool absolute = true;
            for (int termCount = 0; termCount < pendingCount; termCount++)
            {
                BlockTermState state = pendingTerms[termCount].State;
                postingsWriter.EncodeTerm(bytesWriter, fieldInfo, state, absolute);
                absolute = false;
            }

            this.pclass.@out.WriteVInt(checked((int)bytesWriter.Count));
            bytesWriter.CopyTo(this.pclass.@out);
            bytesWriter.Reset();
            lastPrevTerm.CopyBytes(pendingTerms[pendingCount - 1].Term);
            pendingCount = 0;
        }

        private readonly BlockTermsWriter pclass;
    }
}
