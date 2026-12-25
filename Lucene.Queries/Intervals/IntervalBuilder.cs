using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Graph;

namespace Lucene.Queries.Intervals;

/// <summary>
/// <para>
/// Constructs an <see cref="IntervalsSource"/> based on analyzed text.
/// </para>
/// <para>
/// Code adopted from ASL-licensed <see href="https://github.com/elastic/elasticsearch">Elasticsearch</see>.
/// </para>
/// </summary>
/// <remarks>See "https://github.com/elastic/elasticsearch/blob/7.10/server/src/main/java/org/elasticsearch/index/query/IntervalBuilder.java"</remarks>
internal sealed class IntervalBuilder
{
    private static readonly IntervalsSource NO_INTERVALS = Intervals.NoIntervals("No terms in analyzed text");
    internal static IntervalsSource AnalyzeText(CachingTokenFilter stream, int maxGaps, bool ordered)
    {
        if (Asserts.Enabled && !(stream != null))
            throw new InvalidOperationException("stream!=null");
        ITermToBytesRefAttribute termAtt = stream.GetAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
        IPositionIncrementAttribute posIncAtt = stream.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        IPositionLengthAttribute posLenAtt = stream.AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        if (termAtt == null)
        {
            return NO_INTERVALS;
        }

        int numTokens = 0;
        bool hasSynonyms = false;
        bool isGraph = false;
        stream.Reset();
        while (stream.IncrementToken())
        {
            numTokens++;
            int positionIncrement = posIncAtt.GetPositionIncrement();
            if (positionIncrement == 0)
            {
                hasSynonyms = true;
            }

            int positionLength = posLenAtt.GetPositionLength();
            if (positionLength > 1)
            {
                isGraph = true;
            }
        }

        if (numTokens == 0)
        {
            return NO_INTERVALS;
        }
        else if (numTokens == 1)
        {
            // single term
            return AnalyzeTerm(stream);
        }
        else if (isGraph)
        {
            // graph
            return CombineSources(AnalyzeGraph(stream), maxGaps, ordered);
        }
        else
        {
            // phrase
            if (hasSynonyms)
            {
                // phrase with single-term synonyms
                return AnalyzeSynonyms(stream, maxGaps, ordered);
            }
            else
            {
                // simple phrase
                return CombineSources(AnalyzeTerms(stream), maxGaps, ordered);
            }
        }
    }

    private static IntervalsSource AnalyzeTerm(TokenStream ts)
    {
        ITermToBytesRefAttribute bytesAtt = ts.AddAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
        ts.Reset();
        ts.IncrementToken();
        return Intervals.Term(BytesRef.DeepCopyOf(bytesAtt.GetBytesRef()));
    }

    private static IntervalsSource CombineSources(IList<IntervalsSource> sources, int maxGaps, bool ordered)
    {
        if (sources.Count == 0)
        {
            return NO_INTERVALS;
        }

        if (sources.Count == 1)
        {
            return sources[0];
        }

        IntervalsSource[] sourcesArray = sources.ToArray();
        if (maxGaps == 0 && ordered)
        {
            return Intervals.Phrase(sourcesArray);
        }

        IntervalsSource inner = ordered ? Intervals.Ordered(sourcesArray) : Intervals.Unordered(sourcesArray);
        if (maxGaps == -1)
        {
            return inner;
        }

        return Intervals.Maxgaps(maxGaps, inner);
    }

    private static IList<IntervalsSource> AnalyzeTerms(TokenStream ts)
    {
        IList<IntervalsSource> terms = new List<IntervalsSource>();
        ITermToBytesRefAttribute bytesAtt = ts.AddAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
        IPositionIncrementAttribute posAtt = ts.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        ts.Reset();
        while (ts.IncrementToken())
        {
            BytesRef term = bytesAtt.GetBytesRef();
            int precedingSpaces = posAtt.GetPositionIncrement() - 1;
            terms.Add(Extend(Intervals.Term(BytesRef.DeepCopyOf(term)), precedingSpaces));
        }

        ts.End();
        return terms;
    }

    private static IntervalsSource Extend(IntervalsSource source, int precedingSpaces)
    {
        if (precedingSpaces == 0)
        {
            return source;
        }

        return Intervals.Extend(source, precedingSpaces, 0);
    }

    private static IntervalsSource AnalyzeSynonyms(TokenStream ts, int maxGaps, bool ordered)
    {
        IList<IntervalsSource> terms = new List<IntervalsSource>();
        IList<IntervalsSource> synonyms = new List<IntervalsSource>();
        ITermToBytesRefAttribute bytesAtt = ts.AddAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
        IPositionIncrementAttribute posAtt = ts.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        ts.Reset();
        int spaces = 0;
        while (ts.IncrementToken())
        {
            int posInc = posAtt.GetPositionIncrement();
            if (posInc > 0)
            {
                if (synonyms.Count == 1)
                {
                    terms.Add(Extend(synonyms[0], spaces));
                }
                else if (synonyms.Count > 1)
                {
                    terms.Add(Extend(Intervals.Or(synonyms.ToArray()), spaces));
                }

                synonyms.Clear();
                spaces = posInc - 1;
            }

            synonyms.Add(Intervals.Term(BytesRef.DeepCopyOf(bytesAtt.GetBytesRef())));
        }

        if (synonyms.Count == 1)
        {
            terms.Add(Extend(synonyms[0], spaces));
        }
        else
        {
            terms.Add(Extend(Intervals.Or(synonyms.ToArray()), spaces));
        }

        return CombineSources(terms, maxGaps, ordered);
    }

    private static IList<IntervalsSource> AnalyzeGraph(TokenStream source)
    {
        source.Reset();
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(source);
        IList<IntervalsSource> clauses = new List<IntervalsSource>();
        int[] articulationPoints = graph.ArticulationPoints();
        int lastState = 0;
        int maxClauseCount = IndexSearcher.GetMaxClauseCount();
        for (int i = 0; i <= articulationPoints.Length; i++)
        {
            int start = lastState;
            int end = -1;
            if (i < articulationPoints.Length)
            {
                end = articulationPoints[i];
            }

            lastState = end;
            if (graph.HasSidePath(start))
            {
                IList<IntervalsSource> paths = new List<IntervalsSource>();
                IEnumerator<TokenStream> it = graph.GetFiniteStrings(start, end);
                while (it.MoveNext())
                {
                    TokenStream ts = it.Current;
                    IntervalsSource phrase = CombineSources(AnalyzeTerms(ts), 0, true);
                    if (paths.Count >= maxClauseCount)
                    {
                        throw new IndexSearcher.TooManyClauses();
                    }

                    paths.Add(phrase);
                }

                if (paths.Count > 0)
                {
                    clauses.Add(Intervals.Or(paths.ToArray()));
                }
            }
            else
            {
                IPeekableEnumerator<TokenStream> it = graph.GetFiniteStrings(start, end);
                TokenStream ts = it.Next();
                clauses.AddAll(AnalyzeTerms(ts));
                if (Asserts.Enabled && !(it.HasNext() == false))
                    throw new InvalidOperationException("it.HasNext()==false");
            }
        }

        return clauses;
    }
}
