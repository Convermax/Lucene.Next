using Lucene.Codecs;
using Lucene.Codecs.BlockTerms;
using Lucene.Codecs.Lucene104;
using Lucene.Index;

namespace Lucene.Tests.Codecs.BlockTerms;

public sealed class LuceneVarGapDocFreqInterval : PostingsFormat
{
    internal readonly int termIndexInterval;
    internal readonly int docFreqThreshold;
    public LuceneVarGapDocFreqInterval() : this(1000000, FixedGapTermsIndexWriter.DefaultTermIndexInterval)
    {
    }

    public LuceneVarGapDocFreqInterval(int docFreqThreshold, int termIndexInterval) : base("LuceneVarGapDocFreqInterval")
    {
        this.termIndexInterval = termIndexInterval;
        this.docFreqThreshold = docFreqThreshold;
    }

    public override FieldsConsumer GetFieldsConsumer(SegmentWriteState state)
    {
        PostingsWriterBase docs = new Lucene104PostingsWriter(state);
        // TODO: should we make the terms index more easily
        // pluggable?  Ie so that this codec would record which
        // index impl was used, and switch on loading?
        // Or... you must make a new Codec for this?
        TermsIndexWriterBase indexWriter;
        bool success = false;
        try
        {
            indexWriter = new VariableGapTermsIndexWriter(state, new VariableGapTermsIndexWriter.EveryNOrDocFreqTermSelector(docFreqThreshold, termIndexInterval));
            success = true;
        }
        finally
        {
            if (!success)
            {
                docs.Dispose();
            }
        }

        success = false;
        try
        {
            // Must use BlockTermsWriter (not BlockTree) because
            // BlockTree doesn't support ords (yet)...
            FieldsConsumer ret = new BlockTermsWriter(indexWriter, state, docs);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                try
                {
                    docs.Dispose();
                }
                finally
                {
                    indexWriter.Dispose();
                }
            }
        }
    }

    public override FieldsProducer GetFieldsProducer(SegmentReadState state)
    {
        PostingsReaderBase postings = new Lucene104PostingsReader(state);
        TermsIndexReaderBase indexReader;
        bool success = false;
        try
        {
            indexReader = new VariableGapTermsIndexReader(state);
            success = true;
        }
        finally
        {
            if (!success)
            {
                postings.Dispose();
            }
        }

        success = false;
        try
        {
            FieldsProducer ret = new BlockTermsReader(indexReader, postings, state);
            success = true;
            return ret;
        }
        finally
        {
            if (!success)
            {
                try
                {
                    postings.Dispose();
                }
                finally
                {
                    indexReader.Dispose();
                }
            }
        }
    }

    /// <summary>
    /// Extension of freq postings file
    /// </summary>
    internal static readonly string FreqExtension = "frq";
    /// <summary>
    /// Extension of prox postings file
    /// </summary>
    internal static readonly string ProxExtension = "prx";
}
