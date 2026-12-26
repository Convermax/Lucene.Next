using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// This wrapper buffers incoming elements.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BufferedInputIterator : IInputIterator
{
    // TODO keep this for now
    /// <summary>
    /// buffered term entries
    /// </summary>
    protected BytesRefArray entries = new BytesRefArray(Counter.NewCounter());

    /// <summary>
    /// buffered payload entries
    /// </summary>
    protected BytesRefArray payloads = new BytesRefArray(Counter.NewCounter());

    /// <summary>
    /// buffered context set entries
    /// </summary>
    protected IList<HashSet<BytesRef>> contextSets = new List<HashSet<BytesRef>>();

    /// <summary>
    /// current buffer position
    /// </summary>
    protected int curPos = -1;

    /// <summary>
    /// buffered weights, parallel with <see cref="entries"/>
    /// </summary>
    protected long[] freqs = new long[1];

    private readonly BytesRefBuilder spare = new BytesRefBuilder();
    private readonly BytesRefBuilder payloadSpare = new BytesRefBuilder();
    private readonly bool hasPayloads;
    private readonly bool hasContexts;

    /// <summary>
    /// Creates a new iterator, buffering entries from the specified iterator
    /// </summary>
    public BufferedInputIterator(IInputIterator source)
    {
        BytesRef spare;
        int freqIndex = 0;
        hasPayloads = source.HasPayloads();
        hasContexts = source.HasContexts();
        while ((spare = source.Next()) != null)
        {
            entries.Append(spare);
            if (hasPayloads)
            {
                payloads.Append(source.Payload());
            }

            if (hasContexts)
            {
                contextSets.Add(source.Contexts());
            }

            if (freqIndex >= freqs.Length)
            {
                freqs = ArrayUtil.Grow(freqs, freqs.Length + 1);
            }

            freqs[freqIndex++] = source.Weight();
        }
    }

    public virtual long Weight()
    {
        return freqs[curPos];
    }

    public virtual BytesRef Next()
    {
        if (++curPos < entries.Count)
        {
            entries.Get(spare, curPos);
            return spare.Get();
        }

        return null;
    }

    public virtual BytesRef Payload()
    {
        if (hasPayloads && curPos < payloads.Count)
        {
            return payloads.Get(payloadSpare, curPos);
        }

        return null;
    }

    public virtual bool HasPayloads()
    {
        return hasPayloads;
    }

    public virtual HashSet<BytesRef> Contexts()
    {
        if (hasContexts && curPos < contextSets.Count)
        {
            return contextSets[curPos];
        }

        return null;
    }

    public virtual bool HasContexts()
    {
        return hasContexts;
    }
}
