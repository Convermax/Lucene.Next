using Lucene.Index;

namespace Lucene.Codecs.Bloom;

/// <summary>
/// Default policy is to allocate a bitset targeting a max false-positive rate of 10%. Bits are set
/// via MurmurHash3 hashing function.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class DefaultBloomFilterFactory : BloomFilterFactory
{
    public override FuzzySet GetSetForField(SegmentWriteState state, FieldInfo info)
    {
        // Initially assume all the docs have a unique term (e.g., a primary key) and target a
        // false-positive rate of 10%. If the "all docs have a unique term" assumptions ends up false,
        // the underlying bitset may be downsized in a way that reduces the memory footprint while
        // still maintaining the target max 10% false-positive probability.
        return FuzzySet.CreateOptimalSet(state.segmentInfo.MaxDoc(), 0.1023F);
    }

    public override bool IsSaturated(FuzzySet bloomFilter, FieldInfo fieldInfo)
    {
        // Don't bother saving bitsets if >90% of bits are set - we don't want to
        // throw any more memory at this problem.
        return bloomFilter.GetSaturation() > 0.9F;
    }
}
