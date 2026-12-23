using static Lucene.Search.DocIdSetIterator;
using Lucene.Search;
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

namespace Lucene.Util.Hnsw;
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

    internal override void SearchLevel(KnnCollector results, RandomVectorScorer scorer, int level, int[] eps, HnswGraph graph, Bits acceptOrds)
    {
        @delegate.SearchLevel(results, scorer, level, eps, graph, acceptOrds);
    }

    internal override int[] FindBestEntryPoint(RandomVectorScorer scorer, HnswGraph graph, KnnCollector collector)
    {
        return seedOrds;
    }
}