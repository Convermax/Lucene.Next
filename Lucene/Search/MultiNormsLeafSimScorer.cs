using Lucene.Search.Similarities;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;
using static Lucene.Search.CombinedFieldQuery;
using static Lucene.Search.Similarities.Similarity;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Scorer that sums document's norms from multiple fields.
/// </para>
/// <para>
/// For all fields, norms must be encoded using <c>SmallFloat.IntToByte4</c>. This scorer also
/// requires that either all fields or no fields have norms enabled. Having only some fields with
/// norms enabled can result in errors or undefined behavior.
/// </para>
/// </summary>
internal sealed class MultiNormsLeafSimScorer
{
    /// <summary>
    /// Cache of decoded norms.
    /// </summary>
    private static readonly float[] LengthTable = new float[256];
    static MultiNormsLeafSimScorer()
    {
        for (int i = 0; i < 256; i++)
        {
            LengthTable[i] = SmallFloat.Byte4ToInt((byte)i);
        }
    }

    private readonly Similarity.SimScorer scorer;
    private readonly IBulkSimScorer bulkScorer;
    private readonly NumericDocValues norms;
    private long[] normValues = LongsRef.EmptyLongs;
    /// <summary>
    /// Sole constructor: Score documents of <c>reader</c> with <c>scorer</c>.
    /// </summary>
    internal MultiNormsLeafSimScorer(Similarity.SimScorer scorer, LeafReader reader, ICollection<FieldAndWeight> normFields, bool needsScores)
    {
        this.scorer = Objects.RequireNonNull(scorer);
        this.bulkScorer = scorer.AsBulkSimScorer();
        if (needsScores)
        {
            IList<NumericDocValues> normsList = new List<NumericDocValues>();
            IList<float> weightList = new List<float>();
            HashSet<string> duplicateCheckingSet = new HashSet<string>();
            foreach (FieldAndWeight field in normFields)
            {
                if (Asserts.Enabled && !duplicateCheckingSet.Add(field.Field))
                    throw new InvalidOperationException("There is a duplicated field [" + field.Field + "] used to construct MultiNormsLeafSimScorer");
                NumericDocValues norms = reader.GetNormValues(field.Field);
                if (norms != null)
                {
                    normsList.Add(norms);
                    weightList.Add(field.Weight);
                }
            }

            if (normsList.IsEmpty())
            {
                norms = null;
            }
            else
            {
                NumericDocValues[] normsArr = normsList.ToArray();
                float[] weightArr = new float[normsList.Count];
                for (int i = 0; i < weightList.Count; i++)
                {
                    weightArr[i] = weightList[i];
                }

                norms = new MultiFieldNormValues(normsArr, weightArr);
            }
        }
        else
        {
            norms = null;
        }
    }

    internal Similarity.SimScorer SimScorer => scorer;

    private long GetNormValue(int doc)
    {
        if (norms != null)
        {
            bool found = norms.AdvanceExact(doc);
            if (Asserts.Enabled && !found)
                throw new InvalidOperationException("found");
            return norms.LongValue;
        }
        else
        {
            // default norm
            return 1L;
        }
    }

    /// <summary>
    /// Score the provided document assuming the given term document frequency. This method must be
    /// called on non-decreasing sequences of doc ids.
    /// </summary>
    /// <remarks>See <c>SimScorer.Score(float, long)</c></remarks>
    public float Score(int doc, float freq)
    {
        return scorer.Score(freq, GetNormValue(doc));
    }

    /// <summary>
    /// score the provided documents contained in buffer. This method assumes the float feature store
    /// is <c>freq</c>
    /// </summary>
    /// <remarks>See <c>SimScorer.Score(float, long)</c></remarks>
    public void ScoreRange(DocAndFloatFeatureBuffer buffer)
    {
        normValues = ArrayUtil.GrowNoCopy(normValues, buffer.Size);
        if (norms != null)
        {
            norms.LongValues(buffer.Size, buffer.Docs, normValues, 1L);
        }
        else
        {
            Arrays.Fill(normValues, 0, buffer.Size, 1L);
        }

        bulkScorer.Score(buffer.Size, buffer.Features, normValues, buffer.Features);
    }

    /// <summary>
    /// Explain the score for the provided document assuming the given term document frequency. This
    /// method must be called on non-decreasing sequences of doc ids.
    /// </summary>
    /// <remarks>See <c>SimScorer.Explain(Explanation, long)</c></remarks>
    public Explanation Explain(int doc, Explanation freqExpl)
    {
        return scorer.Explain(freqExpl, GetNormValue(doc));
    }

    private class MultiFieldNormValues : NumericDocValues
    {
        private readonly NumericDocValues[] normsArr;
        private float[] accBuf = FloatArrayList.EmptyArray;
        private readonly float[] weightArr;
        private long current;
        private int docID = -1;
        internal MultiFieldNormValues(NumericDocValues[] normsArr, float[] weightArr)
        {
            this.normsArr = normsArr;
            this.weightArr = weightArr;
        }

        public override long LongValue => current;

        public override bool AdvanceExact(int target)
        {
            float normValue = 0;
            bool found = false;
            for (int i = 0; i < normsArr.Length; i++)
            {
                if (normsArr[i].AdvanceExact(target))
                {
                    normValue += weightArr[i] * LengthTable[(uint)(byte)normsArr[i].LongValue];
                    found = true;
                }
            }

            current = SmallFloat.IntToByte4((int)MathUtils.Round(normValue));
            return found;
        }

        public override int DocID => docID;

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override void LongValues(int size, int[] docs, long[] values, long defaultValue)
        {
            if (accBuf.Length < size)
            {
                accBuf = new float[ArrayUtil.Oversize(size, sizeof(float))];
            }
            else
            {
                Arrays.Fill(accBuf, 0F);
            }

            for (int i = 0; i < normsArr.Length; i++)
            {
                // this code relies on the assumption that document length can never be equal to 0,
                // so we can use 0L to indicate whether we have a norm value or not
                normsArr[i].LongValues(size, docs, values, 0L);
                float weight = weightArr[i];
                for (int j = 0; j < size; j++)
                {
                    accBuf[j] += weight * LengthTable[(uint)(byte)values[j]];
                }
            }

            for (int i = 0; i < size; i++)
            {
                if (accBuf[i] == 0F)
                {
                    values[i] = defaultValue;
                }
                else
                {
                    values[i] = SmallFloat.IntToByte4((int)MathUtils.Round(accBuf[i]));
                }
            }
        }
    }
}
