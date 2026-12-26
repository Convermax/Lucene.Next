using Lucene.Search;
using Lucene.Util;

namespace Lucene.Facet.Ranges;

/// <summary>
/// Methods to create dynamic ranges for numeric fields.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class DynamicRangeUtil
{
    private DynamicRangeUtil()
    {
    }

    /// <summary>
    /// Construct dynamic ranges using the specified weight field to generate equi-weight range for the
    /// specified numeric bin field
    /// </summary>
    /// <param name="weightFieldName">Name of the specified weight field</param>
    /// <param name="weightValueSource">Value source of the weight field</param>
    /// <param name="fieldValueSource">Value source of the value field</param>
    /// <param name="facetsCollector">FacetsCollector</param>
    /// <param name="topN">Number of requested ranges</param>
    /// <param name="exec">An executor service that is used to do the computation</param>
    /// <returns>A list of DynamicRangeInfo that contains count, relevance, min, max, and centroid for
    ///     each range</returns>
    public static IList<DynamicRangeInfo> ComputeDynamicRanges(string weightFieldName, LongValuesSource weightValueSource, LongValuesSource fieldValueSource, FacetsCollector facetsCollector, int topN, TaskScheduler exec)
    {
        IList<FacetsCollector.MatchingDocs> matchingDocsList = facetsCollector.GetMatchingDocs();
        int totalDoc = matchingDocsList.Stream().MapToInt(x => x.TotalHits).Sum();
        long[] values = new long[totalDoc];
        long[] weights = new long[totalDoc];
        long totalWeight = 0;
        int overallLength = 0;

        IList<Task> futures = new List<Task>();
        IList<SegmentTask> tasks = new List<SegmentTask>();
        foreach (FacetsCollector.MatchingDocs matchingDocs in matchingDocsList)
        {
            if (matchingDocs.TotalHits > 0)
            {
                SegmentOutput segmentOutput = new SegmentOutput(matchingDocs.TotalHits);

                // [1] retrieve values and associated weights concurrently
                SegmentTask task = new SegmentTask(matchingDocs, fieldValueSource, weightValueSource, segmentOutput);
                tasks.Add(task);
                futures.Add(Task.Factory.StartNew(task.Run, CancellationToken.None, TaskCreationOptions.DenyChildAttach, exec));
            }
        }

        // [2] wait for all segment runs to finish
        foreach (Task future in futures)
        {
            try
            {
                future.GetAwaiter().GetResult();
            }
            catch (System.Threading.ThreadInterruptedException ie)
            {
                throw new Exception(ie.Message, ie);
            }
        }

        // [3] merge the segment value and weight arrays into one array respectively and update the
        // total weights
        // and valid value length
        foreach (SegmentTask task in tasks)
        {
            SegmentOutput curSegmentOutput = task.segmentOutput;
            // if segment total weight overflows, return null
            if (curSegmentOutput == null)
            {
                return null;
            }

            if (Asserts.Enabled && !(curSegmentOutput.values.Length == curSegmentOutput.weights.Length))
                throw new InvalidOperationException("curSegmentOutput.values.Length==curSegmentOutput.weights.Length");

            try
            {
                totalWeight = checked(curSegmentOutput.segmentTotalWeight + totalWeight);
            }
            catch (OverflowException ae)
            {
                throw new ArgumentException("weight field \"" + weightFieldName + "\": long totalWeight value out of bounds", ae);
            }

            int currSegmentLen = curSegmentOutput.segmentIdx;
            Array.Copy(curSegmentOutput.values, 0, values, overallLength, currSegmentLen);
            Array.Copy(curSegmentOutput.weights, 0, weights, overallLength, currSegmentLen);
            overallLength += currSegmentLen;
        }

        return ComputeDynamicNumericRanges(values, weights, overallLength, totalWeight, topN);
    }

    private class SegmentTask
    {
        private readonly FacetsCollector.MatchingDocs matchingDocs;
        private readonly DocIdSetIterator matchingParentDocsItr;
        private readonly LongValuesSource fieldValueSource;
        private readonly LongValuesSource weightValueSource;
        internal SegmentOutput segmentOutput;

        internal SegmentTask(FacetsCollector.MatchingDocs matchingDocs, LongValuesSource fieldValueSource, LongValuesSource weightValueSource, SegmentOutput segmentOutput)
        {
            this.matchingDocs = matchingDocs;
            this.matchingParentDocsItr = matchingDocs.Bits.GetIterator();
            this.fieldValueSource = fieldValueSource;
            this.weightValueSource = weightValueSource;
            this.segmentOutput = segmentOutput;
        }

        public virtual void Run()
        {
            Lucene.Search.LongValues fieldValue = fieldValueSource.GetValues(matchingDocs.Context, null);
            Lucene.Search.LongValues weightValue = weightValueSource.GetValues(matchingDocs.Context, null);
            for (int doc = matchingParentDocsItr.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = matchingParentDocsItr.NextDoc())
            {
                // If this doc doesn't have a weight, we skip it.
                if (fieldValue.AdvanceExact(doc) == false || weightValue.AdvanceExact(doc) == false)
                {
                    continue;
                }

                long curValue = fieldValue.LongValue();

                long curWeight = weightValue.LongValue();
                // We skip weights equal to zero, otherwise they can skew the ranges.
                // Imagine all the weights were zero - any ranges would be valid.
                if (curWeight == 0)
                {
                    continue;
                }

                segmentOutput.values[segmentOutput.segmentIdx] = curValue;
                segmentOutput.weights[segmentOutput.segmentIdx] = curWeight;
                try
                {
                    segmentOutput.segmentTotalWeight = checked(segmentOutput.segmentTotalWeight + curWeight);
                }
                catch (OverflowException ae)
                {
                    throw new ArgumentException("segment long totalWeight value out of bounds", ae);
                }

                segmentOutput.segmentIdx++;
            }
        }
    }

    /// <summary>
    /// Holds field value array, weight array, totalWeight, valid value index for each segment
    /// </summary>
    private sealed class SegmentOutput
    {
        internal readonly long[] values;
        internal readonly long[] weights;
        internal long segmentTotalWeight;
        internal int segmentIdx;

        public SegmentOutput(int hitsLength)
        {
            this.values = new long[hitsLength];
            this.weights = new long[hitsLength];
        }
    }

    /// <summary>
    /// Compute dynamic numeric ranges using weights.
    /// </summary>
    /// <param name="values">an array that contains the values of matching documents</param>
    /// <param name="weights">an array that contains the weights of matching documents</param>
    /// <param name="len">actual length of values and weights</param>
    /// <param name="totalWeight">the sum of weight values</param>
    /// <param name="topN">the requested top-n parameter</param>
    /// <returns>A list of DynamicRangeInfo that contains count, relevance, min, max, and centroid
    ///     values for each range. The size of dynamic ranges may not be exactly equal to top-N. top-N
    ///     is used to compute the equi-weight per bin.</returns>
    public static IList<DynamicRangeInfo> ComputeDynamicNumericRanges(long[] values, long[] weights, int len, long totalWeight, int topN)
    {
        if (Asserts.Enabled && !(values.Length == weights.Length && len <= values.Length && len >= 0))
            throw new InvalidOperationException("values.Length==weights.Length&&len<=values.Length&&len>=0");
        if (Asserts.Enabled && !(topN >= 0))
            throw new InvalidOperationException("topN>=0");
        IList<DynamicRangeInfo> dynamicRangeResult = new List<DynamicRangeInfo>();
        if (len == 0 || topN == 0)
        {
            return dynamicRangeResult;
        }

        new AnonymousInPlaceMergeSorter(values, weights).Sort(0, len);

        long accuWeight = 0;
        long valueSum = 0;
        int count = 0;
        int minIdx = 0;

        double rangeWeightTarget = (double)totalWeight / Math.Min(topN, len);

        for (int i = 0; i < len; i++)
        {
            accuWeight += weights[i];
            valueSum += values[i];
            count++;

            if (accuWeight >= rangeWeightTarget)
            {
                dynamicRangeResult.Add(new DynamicRangeInfo(count, accuWeight, values[minIdx], values[i], (double)valueSum / count));
                count = 0;
                accuWeight = 0;
                valueSum = 0;
                minIdx = i + 1;
            }
        }

        // capture the remaining values to create the last range
        if (minIdx < len)
        {
            dynamicRangeResult.Add(new DynamicRangeInfo(count, accuWeight, values[minIdx], values[len - 1], (double)valueSum / count));
        }

        return dynamicRangeResult;
    }

    private sealed class AnonymousInPlaceMergeSorter(long[] values, long[] weights) : InPlaceMergeSorter
    {
        protected override int Compare(int index1, int index2)
        {
            int cmp = values[index1].CompareTo(values[index2]);
            if (cmp == 0)
            {
                // If the values are equal, sort based on the weights.
                // Any weight order is correct as long as it's deterministic.
                return weights[index1].CompareTo(weights[index2]);
            }

            return cmp;
        }

        protected override void Swap(int index1, int index2)
        {
            long tmp = values[index1];
            values[index1] = values[index2];
            values[index2] = tmp;
            tmp = weights[index1];
            weights[index1] = weights[index2];
            weights[index2] = tmp;
        }
    }

    /// <summary>
    /// Holds parameters of a dynamic numeric range.
    /// </summary>
    /// <param name="Count">the number of items in the range</param>
    /// <param name="Weight">the summed weight of the items in the range</param>
    /// <param name="Min">the lower bound of the range (inclusive)</param>
    /// <param name="Max">the upper bound of the range (inclusive)</param>
    /// <param name="Centroid">the average value in the range</param>
    public record DynamicRangeInfo(int Count, long Weight, long Min, long Max, double Centroid)
    {
    }
}
