using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Search;
using Lucene.Search.Similarities;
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

namespace Lucene.Queries.Function.Valuesource;
public class IDFValueSource : DocFreqValueSource
{
    public IDFValueSource(string field, string val, string indexedField, BytesRef indexedBytes) : base(field, val, indexedField, indexedBytes)
    {
    }

    public override string Name()
    {
        return "idf";
    }

    public override FunctionValues GetValues(Dictionary<object, object> context, LeafReaderContext readerContext)
    {
        IndexSearcher searcher = (IndexSearcher)(context["searcher"]);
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
        while (sim is PerFieldSimilarityWrapper)
        {
            sim = ((PerFieldSimilarityWrapper)(sim))[field];
        }

        if (sim is TFIDFSimilarity)
        {
            return (TFIDFSimilarity)(sim);
        }
        else
        {
            return null;
        }
    }
}