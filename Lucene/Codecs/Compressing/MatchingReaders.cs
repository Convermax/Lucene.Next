using Lucene.Index;

namespace Lucene.Codecs.Compressing;

/// <summary>
/// Computes which segments have identical field name to number mappings, which allows stored fields
/// and term vectors in this codec to be bulk-merged.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class MatchingReaders
{
    /// <summary>
    /// <see cref="SegmentReader"/>s that have identical field name/number mapping, so their stored fields
    /// and term vectors may be bulk merged.
    /// </summary>
    public readonly bool[] matchingReaders;
    /// <summary>
    /// How many <c>MatchingReaders</c> are set.
    /// </summary>
    internal readonly int count;
    public MatchingReaders(MergeState mergeState)
    {
        // If the i'th reader is a SegmentReader and has
        // identical fieldName -> number mapping, then this
        // array will be non-null at position i:
        int numReaders = mergeState.MaxDocs.Length;
        int matchedCount = 0;
        matchingReaders = new bool[numReaders];
        for (int i = 0; i < numReaders; i++)
        {
            foreach (FieldInfo fi in mergeState.FieldInfos[i])
            {
                FieldInfo other = mergeState.MergeFieldInfos.GetFieldInfo(fi.Number);
                if (other == null || !other.Name.Equals(fi.Name))
                {
                    goto nextReader;
                }
            }

            matchingReaders[i] = true;
            matchedCount++;
        nextReader:;
        }

        this.count = matchedCount;
        if (mergeState.InfoStream.IsEnabled("SM"))
        {
            mergeState.InfoStream.Message("SM", "merge store matchedCount=" + count + " vs " + numReaders);
            if (count != numReaders)
            {
                mergeState.InfoStream.Message("SM", "" + (numReaders - count) + " non-bulk merges");
            }
        }
    }
}
