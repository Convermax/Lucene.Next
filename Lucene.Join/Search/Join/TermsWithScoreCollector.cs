using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

using JoinScoreMode = Lucene.Search.Join.ScoreMode;

internal abstract class TermsWithScoreCollector<Dv> : DocValuesTermsCollector<Dv>, IGenericTermsCollector
{
    private static readonly int InitialArraySize = 0;

    internal readonly BytesRefHash collectedTerms = new BytesRefHash();
    internal readonly JoinScoreMode scoreMode;

    internal Scorable scorer;
    // Accumulated in double precision because float addition isn't associative, so summing the
    // same per-document scores in a different order may round to a different float.
    internal double[] scoreSums = new double[InitialArraySize];

    internal TermsWithScoreCollector(Func<LeafReader, Dv> docValuesCall, JoinScoreMode scoreMode) : base(docValuesCall)
    {
        this.scoreMode = scoreMode;
        if (scoreMode == JoinScoreMode.Min)
        {
            Arrays.Fill(scoreSums, double.PositiveInfinity);
        }
        else if (scoreMode == JoinScoreMode.Max)
        {
            Arrays.Fill(scoreSums, double.NegativeInfinity);
        }
    }

    public virtual BytesRefHash CollectedTerms => collectedTerms;

    public virtual double[] ScoresArray => scoreSums;

    public virtual int[] CountsArray => null;

    public override void SetScorer(Scorable scorer)
    {
        this.scorer = scorer;
    }

    /// <summary>
    /// Chooses the right <see cref="TermsWithScoreCollector{Dv}"/> implementation.
    /// </summary>
    /// <param name="field">The field to collect terms for</param>
    /// <param name="multipleValuesPerDocument">Whether the field to collect terms for has multiple values per
    ///     document.</param>
    /// <returns>a <see cref="TermsWithScoreCollector{Dv}"/> instance</returns>
    internal static IGenericTermsCollector Create(string field, bool multipleValuesPerDocument, JoinScoreMode scoreMode)
    {
        if (multipleValuesPerDocument)
        {
            switch (scoreMode)
            {
                case JoinScoreMode.Avg:
                    return new MV.Avg(DocValuesTermsCollector<SortedSetDocValues>.SortedSetDocValues(field));
                case JoinScoreMode.Max:
                case JoinScoreMode.Min:
                case JoinScoreMode.None:
                case JoinScoreMode.Total:
                default:
                    return new MV(DocValuesTermsCollector<SortedSetDocValues>.SortedSetDocValues(field), scoreMode);
            }
        }
        else
        {
            switch (scoreMode)
            {
                case JoinScoreMode.Avg:
                    return new SV.Avg(DocValuesTermsCollector<SortedDocValues>.SortedDocValues(field));
                case JoinScoreMode.Max:
                case JoinScoreMode.Min:
                case JoinScoreMode.None:
                case JoinScoreMode.Total:
                default:
                    return new SV(DocValuesTermsCollector<SortedDocValues>.SortedDocValues(field), scoreMode);
            }
        }
    }

    // impl that works with single value per document
    internal class SV : TermsWithScoreCollector<SortedDocValues>
    {
        internal SV(Func<LeafReader, SortedDocValues> docValuesCall, JoinScoreMode scoreMode) : base(docValuesCall, scoreMode)
        {
        }

        public override void Collect(int doc)
        {
            BytesRef value;
            if (docValues.AdvanceExact(doc))
            {
                value = docValues.LookupOrd(docValues.OrdValue);
            }
            else
            {
                value = new BytesRef(BytesRef.EmptyBytes);
            }

            int ord = collectedTerms.Add(value);
            if (ord < 0)
            {
                ord = -ord - 1;
            }
            else if (ord >= scoreSums.Length)
            {
                int begin = scoreSums.Length;
                scoreSums = ArrayUtil.Grow(scoreSums);
                if (scoreMode == JoinScoreMode.Min)
                {
                    Arrays.Fill(scoreSums, begin, scoreSums.Length, double.PositiveInfinity);
                }
                else if (scoreMode == JoinScoreMode.Max)
                {
                    Arrays.Fill(scoreSums, begin, scoreSums.Length, double.NegativeInfinity);
                }
            }

            float current = scorer.Score();
            double existing = scoreSums[ord];
            if (DoubleUtils.Compare(existing, 0.0D) == 0)
            {
                scoreSums[ord] = current;
            }
            else
            {
                switch (scoreMode)
                {
                    case JoinScoreMode.Total:
                        scoreSums[ord] = scoreSums[ord] + current;
                        break;
                    case JoinScoreMode.Min:
                        if (current < existing)
                        {
                            scoreSums[ord] = current;
                        }

                        break;
                    case JoinScoreMode.Max:
                        if (current > existing)
                        {
                            scoreSums[ord] = current;
                        }

                        break;
                    case JoinScoreMode.None:
                    case JoinScoreMode.Avg:
                    default:
                        throw new InvalidOperationException("unexpected: " + scoreMode.ToString());
                }
            }
        }

        internal class Avg : SV
        {
            internal int[] scoreCounts = new int[InitialArraySize];

            internal Avg(Func<LeafReader, SortedDocValues> docValuesCall) : base(docValuesCall, JoinScoreMode.Avg)
            {
            }

            public override void Collect(int doc)
            {
                BytesRef value;
                if (docValues.AdvanceExact(doc))
                {
                    value = docValues.LookupOrd(docValues.OrdValue);
                }
                else
                {
                    value = new BytesRef(BytesRef.EmptyBytes);
                }

                int ord = collectedTerms.Add(value);
                if (ord < 0)
                {
                    ord = -ord - 1;
                }
                else
                {
                    if (ord >= scoreSums.Length)
                    {
                        scoreSums = ArrayUtil.Grow(scoreSums);
                        scoreCounts = ArrayUtil.Grow(scoreCounts);
                    }
                }

                float current = scorer.Score();
                double existing = scoreSums[ord];
                if (DoubleUtils.Compare(existing, 0.0D) == 0)
                {
                    scoreSums[ord] = current;
                    scoreCounts[ord] = 1;
                }
                else
                {
                    scoreSums[ord] = scoreSums[ord] + current;
                    scoreCounts[ord]++;
                }
            }

            public override int[] CountsArray => scoreCounts;
        }
    }

    // impl that works with multiple values per document
    internal class MV : TermsWithScoreCollector<SortedSetDocValues>
    {
        internal MV(Func<LeafReader, SortedSetDocValues> docValuesCall, JoinScoreMode scoreMode) : base(docValuesCall, scoreMode)
        {
        }

        public override void Collect(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                for (int i = 0; i < docValues.DocValueCount; i++)
                {
                    int termID = collectedTerms.Add(docValues.LookupOrd(docValues.NextOrd()));
                    if (termID < 0)
                    {
                        termID = -termID - 1;
                    }
                    else
                    {
                        if (termID >= scoreSums.Length)
                        {
                            int begin = scoreSums.Length;
                            scoreSums = ArrayUtil.Grow(scoreSums);
                            if (scoreMode == JoinScoreMode.Min)
                            {
                                Arrays.Fill(scoreSums, begin, scoreSums.Length, double.PositiveInfinity);
                            }
                            else if (scoreMode == JoinScoreMode.Max)
                            {
                                Arrays.Fill(scoreSums, begin, scoreSums.Length, double.NegativeInfinity);
                            }
                        }
                    }

                    switch (scoreMode)
                    {
                        case JoinScoreMode.Total:
                            scoreSums[termID] += scorer.Score();
                            break;
                        case JoinScoreMode.Min:
                            scoreSums[termID] = Math.Min(scoreSums[termID], scorer.Score());
                            break;
                        case JoinScoreMode.Max:
                            scoreSums[termID] = Math.Max(scoreSums[termID], scorer.Score());
                            break;
                        case JoinScoreMode.Avg:
                        case JoinScoreMode.None:
                        default:
                            throw new InvalidOperationException("unexpected: " + scoreMode.ToString());
                    }
                }
            }
        }

        internal class Avg : MV
        {
            internal int[] scoreCounts = new int[InitialArraySize];

            internal Avg(Func<LeafReader, SortedSetDocValues> docValuesCall) : base(docValuesCall, JoinScoreMode.Avg)
            {
            }

            public override void Collect(int doc)
            {
                if (docValues.AdvanceExact(doc))
                {
                    for (int i = 0; i < docValues.DocValueCount; i++)
                    {
                        int termID = collectedTerms.Add(docValues.LookupOrd(docValues.NextOrd()));
                        if (termID < 0)
                        {
                            termID = -termID - 1;
                        }
                        else
                        {
                            if (termID >= scoreSums.Length)
                            {
                                scoreSums = ArrayUtil.Grow(scoreSums);
                                scoreCounts = ArrayUtil.Grow(scoreCounts);
                            }
                        }

                        scoreSums[termID] += scorer.Score();
                        scoreCounts[termID]++;
                    }
                }
            }

            public override int[] CountsArray => scoreCounts;
        }
    }

    public override Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.Complete;
}
