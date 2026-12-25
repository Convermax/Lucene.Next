using Lucene.Search;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Util.Hnsw;

/// <summary>
/// A <see cref="HnswGraphSearcher"/> that uses a set of seed ordinals to initiate the search.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class SeededHnswGraphSearcher : AbstractHnswGraphSearcher
{
    private readonly AbstractHnswGraphSearcher @delegate;
    private readonly int[] seedOrds;
    internal static SeededHnswGraphSearcher FromEntryPoints(AbstractHnswGraphSearcher @delegate, int numEps, DocIdSetIterator eps, int graphSize)
    {
        if (numEps <= 0)
        {
            throw new ArgumentException("The number of entry points must be > 0");
        }

        int[] entryPoints = new int[numEps];
        int idx = 0;
        while (idx < entryPoints.Length)
        {
            int entryPointOrdInt = eps.NextDoc();
            if (entryPointOrdInt == NO_MORE_DOCS)
            {
                throw new ArgumentException("The number of entry points provided is less than the number of entry points requested");
            }

            if (Asserts.Enabled && !(entryPointOrdInt < graphSize))
                throw new InvalidOperationException("entryPointOrdInt<graphSize");
            entryPoints[idx++] = entryPointOrdInt;
        }

        return new SeededHnswGraphSearcher(@delegate, entryPoints);
    }

    internal SeededHnswGraphSearcher(AbstractHnswGraphSearcher @delegate, int[] seedOrds)
    {
        this.@delegate = @delegate;
        this.seedOrds = seedOrds;
    }

    internal override void SearchLevel(IKnnCollector results, IRandomVectorScorer scorer, int level, int[] eps, HnswGraph graph, IBits acceptOrds)
    {
        @delegate.SearchLevel(results, scorer, level, eps, graph, acceptOrds);
    }

    internal override int[] FindBestEntryPoint(IRandomVectorScorer scorer, HnswGraph graph, IKnnCollector collector)
    {
        return seedOrds;
    }
}
