using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Hnsw;
using static Lucene.Util.Hnsw.HnswGraphBuilder;

namespace Lucene.Analysis.Synonym.Word2Vec;

/// <summary>
/// The Word2VecSynonymProvider generates the list of synonyms of a term.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Word2VecSynonymProvider
{
    private static readonly VectorSimilarityFunction SIMILARITY_FUNCTION = VectorSimilarityFunction.DOT_PRODUCT;
    private readonly Word2VecModel word2VecModel;
    private readonly OnHeapHnswGraph hnswGraph;
    private readonly DefaultFlatVectorScorer defaultFlatVectorScorer = new DefaultFlatVectorScorer();
    /// <summary>
    /// Word2VecSynonymProvider constructor
    /// </summary>
    /// <param name = "model">containing the set of TermAndVector entries</param>
    public Word2VecSynonymProvider(Word2VecModel model)
    {
        this.word2VecModel = model;
        IRandomVectorScorerSupplier scorerSupplier = defaultFlatVectorScorer.GetRandomVectorScorerSupplier(SIMILARITY_FUNCTION, word2VecModel);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, HnswGraphBuilder.randSeed, word2VecModel.Size());
        this.hnswGraph = builder.Build(word2VecModel.Size());
    }

    public virtual ICollection<TermAndBoost> GetSynonyms(BytesRef term, int maxSynonymsPerTerm, float minAcceptedSimilarity)
    {
        if (term == null)
        {
            throw new ArgumentException("Term must not be null");
        }

        ArrayDeque<TermAndBoost> result = new ArrayDeque<TermAndBoost>();
        float[] query = word2VecModel.VectorValue(term);
        if (query != null)
        {
            IRandomVectorScorer scorer = defaultFlatVectorScorer.GetRandomVectorScorer(SIMILARITY_FUNCTION, word2VecModel, query);
            IKnnCollector synonyms = HnswGraphSearcher.Search(scorer, maxSynonymsPerTerm + 1, hnswGraph, null, int.MaxValue);
            TopDocs topDocs = synonyms.TopDocs();
            for (int i = 0; i < topDocs.scoreDocs.Length; i++)
            {
                float similarity = topDocs.scoreDocs[i].score;
                int id = topDocs.scoreDocs[i].doc;
                BytesRef synonym = word2VecModel.TermValue(id);
                // We remove the original query term
                if (!synonym.Equals(term) && similarity >= minAcceptedSimilarity)
                {
                    result.AddLast(new TermAndBoost(synonym, similarity));
                }
            }
        }

        return result;
    }
}
