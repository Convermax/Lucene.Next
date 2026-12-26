using Lucene.Index;
using Lucene.Util;
using MV = Lucene.Search.Join.TermsWithScoreCollector<Lucene.Index.SortedSetDocValues>.MV;
using SV = Lucene.Search.Join.TermsWithScoreCollector<Lucene.Index.SortedDocValues>.SV;

namespace Lucene.Search.Join;

using JoinScoreMode = Lucene.Search.Join.ScoreMode;

internal interface IGenericTermsCollector : ICollector
{
    BytesRefHash CollectedTerms { get; }

    double[] ScoresArray { get; }

    int[] CountsArray => null;

    static IGenericTermsCollector CreateCollectorMV(Func<LeafReader, SortedSetDocValues> mvFunction, JoinScoreMode mode)
    {
        switch (mode)
        {
            case JoinScoreMode.None:
                return Wrap(new TermsCollector<SortedSetDocValues>.MV(mvFunction));
            case JoinScoreMode.Avg:
                return new MV.Avg(mvFunction);
            case JoinScoreMode.Max:
            case JoinScoreMode.Min:
            case JoinScoreMode.Total:
            default:
                return new MV(mvFunction, mode);
        }
    }

    static Func<LeafReader, SortedSetDocValues> Verbose(TextWriter @out, Func<LeafReader, SortedSetDocValues> mvFunction)
    {
        return ctx =>
        {
            SortedSetDocValues target = mvFunction(ctx);
            return new AnonymousSortedSetDocValues(target, @out);
        };
    }

    private sealed class AnonymousSortedSetDocValues(SortedSetDocValues target, TextWriter @out) : SortedSetDocValues
    {
        public override int DocID => target.DocID;

        public override int NextDoc()
        {
            int docID = target.NextDoc();
            @out.Println("\nnextDoc doc# " + docID);
            return docID;
        }

        public override int Advance(int dest)
        {
            int docID = target.Advance(dest);
            @out.Println("\nadvance(" + dest + ") -> doc# " + docID);
            return docID;
        }

        public override bool AdvanceExact(int dest)
        {
            bool exists = target.AdvanceExact(dest);
            @out.Println("\nadvanceExact(" + dest + ") -> exists# " + JavaText.Format(exists));
            return exists;
        }

        public override long Cost => target.Cost;

        public override long NextOrd()
        {
            return target.NextOrd();
        }

        public override int DocValueCount => target.DocValueCount;

        public override BytesRef LookupOrd(long ord)
        {
            BytesRef val = target.LookupOrd(ord);
            @out.Println(val.ToString() + ", ");
            return val;
        }

        public override long ValueCount => target.ValueCount;
    }

    static IGenericTermsCollector CreateCollectorSV(Func<LeafReader, SortedDocValues> svFunction, JoinScoreMode mode)
    {
        return mode switch
        {
            JoinScoreMode.None => Wrap(new TermsCollector<SortedDocValues>.SV(svFunction)),
            JoinScoreMode.Avg => new SV.Avg(svFunction),
            JoinScoreMode.Total or JoinScoreMode.Min or JoinScoreMode.Max => new SV(svFunction, mode),
            _ => throw new ArgumentException("unsupported score mode " + mode)
        };
    }

    static IGenericTermsCollector Wrap<Dv>(TermsCollector<Dv> collector)
    {
        return new AnonymousGenericTermsCollector<Dv>(collector);
    }

    private sealed class AnonymousGenericTermsCollector<Dv>(TermsCollector<Dv> collector) : IGenericTermsCollector
    {
        public ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return collector.GetLeafCollector(context);
        }

        public Lucene.Search.ScoreMode ScoreMode => collector.ScoreMode;

        public BytesRefHash CollectedTerms => collector.CollectorTerms;

        public double[] ScoresArray => null;
    }

    internal record TermsAndScores(BytesRefHash Terms, float[] Scores)
    {
    }

    internal record Manager(string FromField, bool MultipleValuesPerDocument, ScoreMode ScoreMode) : ICollectorManager<IGenericTermsCollector, TermsAndScores>
    {
        public virtual IGenericTermsCollector NewCollector()
        {
            return NewGenericTermsCollector(FromField, MultipleValuesPerDocument, ScoreMode);
        }

        private static IGenericTermsCollector NewGenericTermsCollector(string fromField, bool multipleValuesPerDocument, ScoreMode scoreMode)
        {
            IGenericTermsCollector termsWithScoreCollector;
            if (multipleValuesPerDocument)
            {
                Func<LeafReader, SortedSetDocValues> mvFunction = DocValuesTermsCollector<SortedSetDocValues>.SortedSetDocValues(fromField);
                termsWithScoreCollector = IGenericTermsCollector.CreateCollectorMV(mvFunction, scoreMode);
            }
            else
            {
                Func<LeafReader, SortedDocValues> svFunction = DocValuesTermsCollector<SortedDocValues>.SortedDocValues(fromField);
                termsWithScoreCollector = IGenericTermsCollector.CreateCollectorSV(svFunction, scoreMode);
            }

            return termsWithScoreCollector;
        }

        public virtual TermsAndScores Reduce(ICollection<IGenericTermsCollector> collectors)
        {
            if (collectors.IsEmpty())
            {
                return new TermsAndScores(new BytesRefHash(), new float[0]);
            }

            if (ScoreMode == ScoreMode.None)
            {
                return ReduceWithoutScores(collectors);
            }
            else
            {
                return ReduceWithScores(collectors);
            }
        }

        private TermsAndScores ReduceWithoutScores(ICollection<IGenericTermsCollector> collectors)
        {
            BytesRef term = new BytesRef();
            BytesRefHash terms = null;
            foreach (IGenericTermsCollector collector in collectors)
            {
                if (terms == null)
                {
                    terms = collector.CollectedTerms;
                }
                else
                {
                    BytesRefHash collectorTerms = collector.CollectedTerms;
                    for (int i = 0; i < collectorTerms.Count; i++)
                    {
                        collectorTerms.Get(i, term);
                        terms.Add(term);
                    }
                }
            }

            return new TermsAndScores(terms, null);
        }

        private TermsAndScores ReduceWithScores(ICollection<IGenericTermsCollector> collectors)
        {
            BytesRef term = new BytesRef();
            BytesRefHash terms = null;
            IList<int[]> termIdMap = new List<int[]>();
            int firstCollectorNumTerms = 0;
            foreach (IGenericTermsCollector collector in collectors)
            {
                if (terms == null)
                {
                    terms = collector.CollectedTerms;
                    firstCollectorNumTerms = terms.Count;
                    termIdMap.Add(null); // placeholder for the identity map
                }
                else
                {
                    BytesRefHash collectorTerms = collector.CollectedTerms;
                    int[] idMap = new int[collectorTerms.Count];
                    termIdMap.Add(idMap);
                    for (int i = 0; i < collectorTerms.Count; i++)
                    {
                        collectorTerms.Get(i, term);
                        int termId = terms.Add(term);
                        if (termId >= 0)
                        {
                            idMap[i] = termId;
                        }
                        else
                        {
                            idMap[i] = -1 - termId;
                        }
                    }
                }
            }

            double[] scores = new double[terms.Count];
            int[] counts;
            if (ScoreMode == ScoreMode.Avg)
            {
                counts = new int[terms.Count];
            }
            else
            {
                counts = null;
            }

            using IEnumerator<IGenericTermsCollector> it = collectors.GetEnumerator();
            it.MoveNext();
            IGenericTermsCollector currentCollector = it.Current;
            CopyScores(currentCollector, scores, counts, firstCollectorNumTerms);
            if (ScoreMode == ScoreMode.Min)
            {
                Arrays.Fill(scores, firstCollectorNumTerms, scores.Length, double.PositiveInfinity);
            }
            else if (ScoreMode == ScoreMode.Max)
            {
                Arrays.Fill(scores, firstCollectorNumTerms, scores.Length, double.NegativeInfinity);
            }

            int collectorIndex = 1;
            while (it.MoveNext())
            {
                currentCollector = it.Current;
                MergeScores(currentCollector, scores, counts, termIdMap[collectorIndex++]);
            }

            if (ScoreMode == ScoreMode.Avg)
            {
                for (int j = 0; j < scores.Length; j++)
                {
                    scores[j] /= counts[j];
                }
            }

            float[] floatScores = new float[scores.Length];
            for (int scoreIndex = 0; scoreIndex < scores.Length; scoreIndex++)
            {
                floatScores[scoreIndex] = (float)scores[scoreIndex];
            }

            return new TermsAndScores(terms, floatScores);
        }

        internal virtual void CopyScores(IGenericTermsCollector collector, double[] allScores, int[] allCounts, int count)
        {
            double[] collectorScores = collector.ScoresArray;
            Array.Copy(collectorScores, 0, allScores, 0, count);
            if (ScoreMode == ScoreMode.Avg)
            {
                Array.Copy(collector.CountsArray, 0, allCounts, 0, count);
            }
        }

        internal virtual void MergeScores(IGenericTermsCollector collector, double[] allScores, int[] allCounts, int[] idMap)
        {
            double[] collectorScores = collector.ScoresArray;
            switch (ScoreMode)
            {
                case ScoreMode.Avg:
                    MergeScoresAvg(collectorScores, allScores, collector.CountsArray, allCounts, idMap);
                    break;
                case ScoreMode.Total:
                    MergeScoresSum(collectorScores, allScores, idMap);
                    break;
                case ScoreMode.Min:
                    MergeScoresMin(collectorScores, allScores, idMap);
                    break;
                case ScoreMode.Max:
                    MergeScoresMax(collectorScores, allScores, idMap);
                    break;
                case ScoreMode.None:
                    throw new NotSupportedException("unsupported score mode " + ScoreMode.ToString());
            }
        }

        internal virtual void MergeScoresMax(double[] collectorScores, double[] allScores, int[] idMap)
        {
            for (int j = 0; j < idMap.Length; j++)
            {
                allScores[idMap[j]] = Math.Max(collectorScores[j], allScores[idMap[j]]);
            }
        }

        internal virtual void MergeScoresMin(double[] collectorScores, double[] allScores, int[] idMap)
        {
            for (int j = 0; j < idMap.Length; j++)
            {
                allScores[idMap[j]] = Math.Min(collectorScores[j], allScores[idMap[j]]);
            }
        }

        internal virtual void MergeScoresSum(double[] collectorScores, double[] allScores, int[] idMap)
        {
            for (int j = 0; j < idMap.Length; j++)
            {
                allScores[idMap[j]] += collectorScores[j];
            }
        }

        internal virtual void MergeScoresAvg(double[] collectorScores, double[] allScores, int[] collectorCounts, int[] allCounts, int[] idMap)
        {
            for (int j = 0; j < idMap.Length; j++)
            {
                allScores[idMap[j]] += collectorScores[j];
                allCounts[idMap[j]] += collectorCounts[j];
            }
        }
    }
}
