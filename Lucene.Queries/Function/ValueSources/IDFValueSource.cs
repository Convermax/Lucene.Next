using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <para>
/// Function that returns <see cref="TFIDFSimilarity">#idf(long, long)</see> for every document.
/// </para>
/// <para>
/// Note that the configured Similarity for the field must be a subclass of <see cref="TFIDFSimilarity"/>
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class IDFValueSource : DocFreqValueSource
{
    public IDFValueSource(string field, string val, string indexedField, BytesRef indexedBytes) : base(field, val, indexedField, indexedBytes)
    {
    }

    public override string Name()
    {
        return "idf";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        IndexSearcher searcher = (IndexSearcher)context["searcher"];
        TFIDFSimilarity sim = AsTFIDF(searcher.GetSimilarity(), field);
        if (sim == null)
        {
            throw new NotSupportedException("requires a TFIDFSimilarity (such as ClassicSimilarity)");
        }

        int docfreq = searcher.GetIndexReader().DocFreq(new Term(indexedField, indexedBytes));
        float idf = sim.Idf(docfreq, searcher.GetIndexReader().MaxDoc());
        return new DocFreqValueSource.ConstDoubleDocValues(idf, this);
    }

    // tries extra hard to cast the sim to TFIDFSimilarity
    internal static TFIDFSimilarity AsTFIDF(Similarity sim, string field)
    {
        while (sim is PerFieldSimilarityWrapper pfsw)
        {
            sim = pfsw[field];
        }

        if (sim is TFIDFSimilarity tfidfSimilarity)
        {
            return tfidfSimilarity;
        }
        else
        {
            return null;
        }
    }
}
