using Lucene.Index;
using Lucene.Internal.Hppc;
using static Lucene.Search.CombinedFieldQuery;
using static Lucene.Search.Similarities.Similarity;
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

namespace Lucene.Search;
internal sealed class MultiNormsLeafSimScorer
{
    /// <summary>
    /// Cache of decoded norms.
    /// </summary>
    private static readonly float[] LENGTH_TABLE = new float[256];
    static MultiNormsLeafSimScorer()
    {
        for (int i = 0; i < 256; i++)
        {
            LENGTH_TABLE[i] = SmallFloat.Byte4ToInt((byte)(i));
        }
    }

    private readonly Lucene.Search.Similarities.Similarity.SimScorer scorer;
    private readonly BulkSimScorer bulkScorer;
    private readonly NumericDocValues norms;
    private long[] normValues = LongsRef.EMPTY_LONGS;
    /// <summary>
    /// Sole constructor: Score documents of {@code reader} with {@code scorer}.
    /// </summary>
    internal MultiNormsLeafSimScorer(Lucene.Search.Similarities.Similarity.SimScorer scorer, LeafReader reader, ICollection<FieldAndWeight> normFields, bool needsScores)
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
                if (Asserts.Enabled && !(duplicateCheckingSet.Add(field.field)))
                    throw new InvalidOperationException("There is a duplicated field [" + field.field + "] used to construct MultiNormsLeafSimScorer");
                NumericDocValues norms = reader.GetNormValues(field.field);
                if (norms != null)
                {
                    normsList.Add(norms);
                    weightList.Add(field.weight);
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

    internal Lucene.Search.Similarities.Similarity.SimScorer GetSimScorer()
    {
        return scorer;
    }

    private long GetNormValue(int doc)
    {
        if (norms != null)
        {
            bool found = norms.AdvanceExact(doc);
            if (Asserts.Enabled && !(found))
                throw new InvalidOperationException("found");
            return norms.LongValue();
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
    /// <remarks>@seeSimScorer#score(float, long)</remarks>
    public float Score(int doc, float freq)
    {
        return scorer.Score(freq, GetNormValue(doc));
    }

    /// <summary>
    /// score the provided documents contained in buffer. This method assumes the float feature store
    /// is {@code freq}
    /// </summary>
    /// <remarks>@seeSimScorer#score(float, long)</remarks>
    public void ScoreRange(DocAndFloatFeatureBuffer buffer)
    {
        normValues = ArrayUtil.GrowNoCopy(normValues, buffer.size);
        if (norms != null)
        {
            norms.LongValues(buffer.size, buffer.docs, normValues, 1L);
        }
        else
        {
            DummyArrays.Fill(normValues, 0, buffer.size, 1L);
        }

        bulkScorer.Score(buffer.size, buffer.features, normValues, buffer.features);
    }

    /// <summary>
    /// Explain the score for the provided document assuming the given term document frequency. This
    /// method must be called on non-decreasing sequences of doc ids.
    /// </summary>
    /// <remarks>@seeSimScorer#explain(Explanation, long)</remarks>
    public Explanation Explain(int doc, Explanation freqExpl)
    {
        return scorer.Explain(freqExpl, GetNormValue(doc));
    }

    private class MultiFieldNormValues : NumericDocValues
    {
        private readonly NumericDocValues[] normsArr;
        private float[] accBuf = FloatArrayList.EMPTY_ARRAY;
        private readonly float[] weightArr;
        private long current;
        private int docID = -1;
        internal MultiFieldNormValues(NumericDocValues[] normsArr, float[] weightArr)
        {
            this.normsArr = normsArr;
            this.weightArr = weightArr;
        }

        public override long LongValue()
        {
            return current;
        }

        public override bool AdvanceExact(int target)
        {
            float normValue = 0;
            bool found = false;
            for (int i = 0; i < normsArr.Length; i++)
            {
                if (normsArr[i].AdvanceExact(target))
                {
                    normValue += weightArr[i] * LENGTH_TABLE[(uint)((byte)(normsArr[i].LongValue()))];
                    found = true;
                }
            }

            current = SmallFloat.IntToByte4((int)MathUtils.Round(normValue));
            return found;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        public override void LongValues(int size, int[] docs, long[] values, long defaultValue)
        {
            if (accBuf.Length < size)
            {
                accBuf = new float[ArrayUtil.Oversize(size, sizeof(float))];
            }
            else
            {
                DummyArrays.Fill(accBuf, 0F);
            }

            for (int i = 0; i < normsArr.Length; i++)
            {
                // this code relies on the assumption that document length can never be equal to 0,
                // so we can use 0L to indicate whether we have a norm value or not
                normsArr[i].LongValues(size, docs, values, 0L);
                float weight = weightArr[i];
                for (int j = 0; j < size; j++)
                {
                    accBuf[j] += weight * LENGTH_TABLE[(uint)((byte)(values[j]))];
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