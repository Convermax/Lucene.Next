using Lucene.Store;
using Lucene.Util;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// Holder for suggester and field-level info for a suggest field
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class CompletionsTermsReader : IAccountable
{
    /// <summary>
    /// Minimum entry weight for the suggester
    /// </summary>
    public readonly long MinWeight;

    /// <summary>
    /// Maximum entry weight for the suggester
    /// </summary>
    public readonly long MaxWeight;

    /// <summary>
    /// type of suggester (context-enabled or not)
    /// </summary>
    public readonly byte Type;

    private readonly IndexInput dictIn;
    private readonly long offset;

    private NRTSuggester suggester;

    /// <summary>
    /// Creates a CompletionTermsReader to load a field-specific suggester from the index <c>dictIn</c> with <c>offset</c>
    /// </summary>
    internal CompletionsTermsReader(IndexInput dictIn, long offset, long minWeight, long maxWeight, byte type)
    {
        if (Asserts.Enabled && !(minWeight <= maxWeight))
            throw new InvalidOperationException("minWeight<=maxWeight");
        if (Asserts.Enabled && !(offset >= 0L && offset < dictIn.Length))
            throw new InvalidOperationException("offset>=0L&&offset<dictIn.Length");
        this.dictIn = dictIn;
        this.offset = offset;
        this.MinWeight = minWeight;
        this.MaxWeight = maxWeight;
        this.Type = type;
    }

    /// <summary>
    /// Returns the suggester for a field, if not loaded already, loads the appropriate suggester from
    /// CompletionDictionary
    /// </summary>
    public NRTSuggester Suggester()
    {
        lock (this)
        {
            if (suggester == null)
            {
                IndexInput indexInput = dictIn.Slice("NRTSuggester", offset, dictIn.Length - offset);
                suggester = NRTSuggester.Load(indexInput);
            }

            return suggester;
        }
    }

    public long RamBytesUsed => (suggester != null) ? suggester.RamBytesUsed : 0;

    public ICollection<IAccountable> GetChildResources()
    {
        return Collections.EmptyList<IAccountable>();
    }
}
