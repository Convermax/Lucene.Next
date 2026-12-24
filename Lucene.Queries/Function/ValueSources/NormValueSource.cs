using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <para>
/// Function that returns the decoded norm for every document.
/// </para>
/// <para>
/// Note that the configured Similarity for the field must be a subclass of <see cref="TFIDFSimilarity"/> and the contribution of the TF needs to be 1 when the freq is 1 and the
/// contribution of the IDF needs to be 1 when docFreq == docCount == 1.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class NormValueSource : ValueSource
{
    protected readonly string field;
    public NormValueSource(string field)
    {
        this.field = field;
    }

    public virtual string Name()
    {
        return "norm";
    }

    public override string Description()
    {
        return Name() + '(' + field + ')';
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        context.Put("searcher", searcher);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        IndexSearcher searcher = (IndexSearcher)context["searcher"];
        TFIDFSimilarity similarity = IDFValueSource.AsTFIDF(searcher.GetSimilarity(), field);
        if (similarity == null)
        {
            throw new NotSupportedException("requires a TFIDFSimilarity (such as ClassicSimilarity)");
        }

        // Only works if the contribution of the tf is 1 when the freq is 1 and contribution of the idf
        // is 1 when docCount == docFreq == 1
        Similarity.SimScorer simScorer = similarity.Scorer(1F, new FieldStats(field, 1, 1, 1, 1), new TermStats(new BytesRef("bogus"), 1, 1));
        NumericDocValues norms = readerContext.Reader().GetNormValues(field);
        return new AnonymousFloatDocValues(this, norms, simScorer);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        internal int lastDocID = -1;
        public override float FloatVal(int docID)
        {
            if (docID < lastDocID)
            {
                throw new InvalidOperationException("docs out of order: lastDocID=" + lastDocID + " docID=" + docID);
            }

            lastDocID = docID;
            long norm = 1L;
            if (norms != null && norms.AdvanceExact(docID))
            {
                norm = norms.LongValue();
            }

            return simScorer.Score(1F, norm);
        }

        private readonly NumericDocValues norms;
        private readonly // Only works if the contribution of the tf is 1 when the freq is 1 and contribution of the idf
        // is 1 when docCount == docFreq == 1
        Similarity.SimScorer simScorer;
        public AnonymousFloatDocValues(ValueSource vs, NumericDocValues norms, // Only works if the contribution of the tf is 1 when the freq is 1 and contribution of the idf
        // is 1 when docCount == docFreq == 1
        Similarity.SimScorer simScorer) : base(vs)
        {
            this.norms = norms;
            this.simScorer = simScorer;
        }
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
        {
            return false;
        }

        return this.field.Equals(((NormValueSource)o).field);
    }

    public override int GetHashCode()
    {
        return this.GetType().GetHashCode() + field.GetHashCode();
    }
}
