using static Lucene.Util.Hnsw.HnswGraphBuilder;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Hnsw;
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

namespace Lucene.Analysis.Synonym.Word2vec;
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
        RandomVectorScorerSupplier scorerSupplier = defaultFlatVectorScorer.GetRandomVectorScorerSupplier(SIMILARITY_FUNCTION, word2VecModel);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, HnswGraphBuilder.randSeed, word2VecModel.Size());
        this.hnswGraph = builder.Build(word2VecModel.Size());
    }

    public virtual ICollection<TermAndBoost> GetSynonyms(BytesRef term, int maxSynonymsPerTerm, float minAcceptedSimilarity)
    {
        if (term == null)
        {
            throw new ArgumentException("Term must not be null");
        }

        LinkedList<TermAndBoost> result = new LinkedList<TermAndBoost>();
        float[] query = word2VecModel.VectorValue(term);
        if (query != null)
        {
            RandomVectorScorer scorer = defaultFlatVectorScorer.GetRandomVectorScorer(SIMILARITY_FUNCTION, word2VecModel, query);
            KnnCollector synonyms = HnswGraphSearcher.Search(scorer, maxSynonymsPerTerm + 1, hnswGraph, null, int.MaxValue);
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