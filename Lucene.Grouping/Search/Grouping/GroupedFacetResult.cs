using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// The grouped facet result. Containing grouped facet entries, total count and total missing count.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class GroupedFacetResult
{
    private readonly int maxSize;
    private readonly TreeSet<FacetEntry> facetEntries;
    private readonly int totalMissingCount;
    private readonly int totalCount;

    private int currentMin;

    internal GroupedFacetResult(int size, int minCount, bool orderByCount, int totalCount, int totalMissingCount)
    {
        this.facetEntries = new TreeSet<FacetEntry>(Comparer<FacetEntry>.Create(orderByCount ? (a, b) =>
        {
            int cmp = b.Count - a.Count; // Highest count first!
            if (cmp != 0)
            {
                return cmp;
            }

            return a.Value.CompareTo(b.Value);
        }
        : (a, b) => a.Value.CompareTo(b.Value)));
        this.totalMissingCount = totalMissingCount;
        this.totalCount = totalCount;
        maxSize = size;
        currentMin = minCount;
    }

    internal virtual void AddFacetCount(BytesRef facetValue, int count)
    {
        if (count < currentMin)
        {
            return;
        }

        FacetEntry facetEntry = new FacetEntry(facetValue, count);
        if (facetEntries.Count == maxSize)
        {
            if (facetEntries.Count == 0 || facetEntries.Comparer.Compare(facetEntry, facetEntries.Max) >= 0)
            {
                return;
            }

            facetEntries.PollLast();
        }

        facetEntries.Add(facetEntry);

        if (facetEntries.Count == maxSize)
        {
            currentMin = facetEntries.Last().Count;
        }
    }

    /// <summary>
    /// Returns a list of facet entries to be rendered based on the specified offset and limit. The
    /// facet entries are retrieved from the facet entries collected during merging.
    /// </summary>
    /// <param name="offset">The offset in the collected facet entries during merging</param>
    /// <param name="limit">The number of facets to return starting from the offset.</param>
    /// <returns>a list of facet entries to be rendered based on the specified offset and limit</returns>
    public virtual IList<FacetEntry> GetFacetEntries(int offset, int limit)
    {
        if (offset >= facetEntries.Count)
        {
            return Collections.EmptyList<FacetEntry>();
        }

        IList<FacetEntry> entries = new List<FacetEntry>(Math.Min(limit, facetEntries.Count - offset));

        int skipped = 0;
        int included = 0;
        foreach (FacetEntry facetEntry in facetEntries)
        {
            if (skipped < offset)
            {
                skipped++;
                continue;
            }

            if (included++ >= limit)
            {
                break;
            }

            entries.Add(facetEntry);
        }

        return entries;
    }

    /// <summary>
    /// Returns the sum of all facet entries counts.
    /// </summary>
    /// <returns>the sum of all facet entries counts</returns>
    public virtual int TotalCount => totalCount;

    /// <summary>
    /// Returns the number of groups that didn't have a facet value.
    /// </summary>
    /// <returns>the number of groups that didn't have a facet value</returns>
    public virtual int TotalMissingCount => totalMissingCount;

    /// <summary>
    /// Represents a facet entry with a value and a count.
    /// </summary>
    public record FacetEntry(BytesRef Value, int Count)
    {
        public override string ToString()
        {
            return "FacetEntry{" + "value=" + Value.Utf8ToString() + ", count=" + Count + '}';
        }
    }
}
