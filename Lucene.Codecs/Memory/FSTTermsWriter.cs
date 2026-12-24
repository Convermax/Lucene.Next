using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Codecs.Memory;

/// <summary>
/// <para>
/// FST-based term dict, using metadata as FST output.
/// </para>
/// <para>
/// The FST directly holds the mapping between &lt;term, metadata&gt;.
/// </para>
/// <para>
/// Term metadata consists of three parts: 1. term statistics: docFreq, totalTermFreq; 2.
/// monotonic long[], e.g. the pointer to the postings list for that term; 3. generic byte[], e.g.
/// other information need by postings reader.
/// </para>
/// <para>
/// File:
/// </para>
/// <list type="bullet">
/// <item><description><c>.tst</c>: Term Dictionary</description></item>
/// </list>
/// <para>
/// <para><b>Term Dictionary</b></para>
/// </para>
/// <para>
/// The .tst contains a list of FSTs, one for each field. The FST maps a term to its corresponding
/// statistics (e.g. docfreq) and metadata (e.g. information for postings list reader like file
/// pointer to postings list).
/// </para>
/// <para>
/// Typically the metadata is separated into two parts:
/// </para>
/// <list type="bullet">
/// <item><description>Monotonical long array: Some metadata will always be ascending in order with the
///       corresponding term. This part is used by FST to share outputs between arcs.</description></item>
/// <item><description>Generic byte array: Used to store non-monotonic metadata.</description></item>
/// </list>
/// <para>
/// File format:
/// </para>
/// <list type="bullet">
/// <item><description>TermsDict(.tst) --&gt; Header, <i>PostingsHeader</i>, FieldSummary, DirOffset</description></item>
/// <item><description>FieldSummary --&gt; NumFields, &lt;FieldNumber, NumTerms, SumTotalTermFreq?, SumDocFreq,
///       DocCount, LongsSize, TermFST &gt;^NumFields</description></item>
/// <item><description>TermFST --&gt; FST&lt;TermData&gt;</description></item>
/// <item><description>TermData --&gt; Flag, BytesSize?, LongDelta^LongsSize?,
///       Byte^BytesSize?, &lt; DocFreq[Same?], (TotalTermFreq-DocFreq) &gt; ?</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>DirOffset --&gt; Uint64</description></item>
/// <item><description>DocFreq, LongsSize, BytesSize, NumFields, FieldNumber, DocCount --&gt; VInt</description></item>
/// <item><description>TotalTermFreq, NumTerms, SumTotalTermFreq, SumDocFreq, LongDelta --&gt; VLong</description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>The format of PostingsHeader and generic meta bytes are customized by the specific postings
///       implementation: they contain arbitrary per-file data (such as parameters or versioning
///       information), and per-term data (non-monotonic ones like pulsed postings data).</description></item>
/// <item><description>The format of TermData is determined by FST, typically monotonic metadata will be dense
///       around shallow arcs, while in deeper arcs only generic bytes and term statistics exist.</description></item>
/// <item><description>The byte Flag is used to indicate which part of metadata exists on current arc. Specially
///       the monotonic part is omitted when it is an array of 0s.</description></item>
/// <item><description>Since LongsSize is per-field fixed, it is only written once in field summary.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FSTTermsWriter : FieldsConsumer
{
    internal static readonly string TERMS_EXTENSION = "tfp";
    internal static readonly string TERMS_CODEC_NAME = "FSTTerms";
    public static readonly int TERMS_VERSION_START = 2;
    public static readonly int TERMS_VERSION_CURRENT = TERMS_VERSION_START;
    internal readonly PostingsWriterBase postingsWriter;
    internal readonly FieldInfos fieldInfos;
    internal IndexOutput @out;
    internal readonly int maxDoc;
    internal readonly IList<FieldMetaData> fields = new List<FieldMetaData>();
    public FSTTermsWriter(SegmentWriteState state, PostingsWriterBase postingsWriter)
    {
        string termsFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, TERMS_EXTENSION);
        this.postingsWriter = postingsWriter;
        this.fieldInfos = state.fieldInfos;
        this.@out = state.directory.CreateOutput(termsFileName, state.context);
        this.maxDoc = state.segmentInfo.MaxDoc();
        try
        {
            CodecUtil.WriteIndexHeader(@out, TERMS_CODEC_NAME, TERMS_VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            this.postingsWriter.Init(@out, state);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @out);
            throw;
        }
    }

    private void WriteTrailer(IndexOutput @out, long dirStart)
    {
        @out.WriteLong(dirStart);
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

            FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
            bool hasFreq = fieldInfo.GetIndexOptions().Subsumes(IndexOptions.DOCS_AND_FREQS);
            TermsEnum termsEnum = terms.GetEnumerator();
            TermsWriter termsWriter = new TermsWriter(fieldInfo, this);
            long sumTotalTermFreq = 0;
            long sumDocFreq = 0;
            FixedBitSet docsSeen = new FixedBitSet(maxDoc);
            while (true)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    break;
                }

                BlockTermState termState = postingsWriter.WriteTerm(term, termsEnum, docsSeen, norms);
                if (termState != null)
                {
                    termsWriter.FinishTerm(term, termState);
                    sumTotalTermFreq += termState.totalTermFreq;
                    sumDocFreq += termState.docFreq;
                }
            }

            termsWriter.Finish(hasFreq ? sumTotalTermFreq : -1, sumDocFreq, docsSeen.Cardinality());
        }
    }

    public override void Dispose()
    {
        if (@out != null)
        {
            try
            {
                using (IndexOutput _ = @out)
                using (postingsWriter)
                {
                    // write field summary
                    long dirStart = @out.GetFilePointer();
                    @out.WriteVInt(fields.Count);
                    foreach (FieldMetaData field in fields)
                    {
                        @out.WriteVInt(field.fieldInfo.number);
                        @out.WriteVLong(field.numTerms);
                        if (field.fieldInfo.GetIndexOptions() != IndexOptions.DOCS)
                        {
                            @out.WriteVLong(field.sumTotalTermFreq);
                        }

                        @out.WriteVLong(field.sumDocFreq);
                        @out.WriteVInt(field.docCount);
                        field.dict.Save(@out, @out);
                    }

                    WriteTrailer(@out, dirStart);
                    CodecUtil.WriteFooter(@out);
                }
            }
            finally
            {
                @out = null;
            }
        }
    }

    internal class FieldMetaData
    {
        public readonly FieldInfo fieldInfo;
        public readonly long numTerms;
        public readonly long sumTotalTermFreq;
        public readonly long sumDocFreq;
        public readonly int docCount;
        public readonly FST<FSTTermOutputs.TermData> dict;
        public FieldMetaData(FieldInfo fieldInfo, long numTerms, long sumTotalTermFreq, long sumDocFreq, int docCount, FST<FSTTermOutputs.TermData> fst)
        {
            this.fieldInfo = fieldInfo;
            this.numTerms = numTerms;
            this.sumTotalTermFreq = sumTotalTermFreq;
            this.sumDocFreq = sumDocFreq;
            this.docCount = docCount;
            this.dict = fst;
        }
    }

    internal sealed class TermsWriter
    {
        private readonly FSTCompiler<FSTTermOutputs.TermData> fstCompiler;
        private readonly FSTTermOutputs outputs;
        private readonly FieldInfo fieldInfo;
        private long numTerms;
        private readonly IntsRefBuilder scratchTerm = new IntsRefBuilder();
        private readonly ByteBuffersDataOutput metaWriter = ByteBuffersDataOutput.NewResettableInstance();
        internal TermsWriter(FieldInfo fieldInfo, FSTTermsWriter pclass)
        {
            this.pclass = pclass;
            this.numTerms = 0;
            this.fieldInfo = fieldInfo;
            this.pclass.postingsWriter.SetField(fieldInfo);
            this.outputs = new FSTTermOutputs(fieldInfo);
            this.fstCompiler = new FSTCompiler.Builder<FSTTermOutputs.TermData>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        }

        public void FinishTerm(BytesRef text, BlockTermState state)
        {
            // write term meta data into fst
            FSTTermOutputs.TermData meta = new FSTTermOutputs.TermData();
            meta.bytes = null;
            meta.docFreq = state.docFreq;
            meta.totalTermFreq = state.totalTermFreq;
            this.pclass.postingsWriter.EncodeTerm(metaWriter, fieldInfo, state, true);
            if (metaWriter.Size() > 0)
            {
                meta.bytes = metaWriter.ToArrayCopy();
                metaWriter.Reset();
            }

            fstCompiler.Add(Util.Fst.Util.ToIntsRef(text, scratchTerm), meta);
            numTerms++;
        }

        public void Finish(long sumTotalTermFreq, long sumDocFreq, int docCount)
        {
            // save FST dict
            if (numTerms > 0)
            {
                FST<FSTTermOutputs.TermData> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
                this.pclass.fields.Add(new FieldMetaData(fieldInfo, numTerms, sumTotalTermFreq, sumDocFreq, docCount, fst));
            }
        }

        private readonly FSTTermsWriter pclass;
    }
}
