using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// This wrapper buffers the incoming elements and makes sure they are in random order.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class UnsortedInputIterator : BufferedInputIterator
{
    // TODO keep this for now
    private readonly int[] ords;
    private int currentOrd = -1;
    private readonly BytesRefBuilder spare = new BytesRefBuilder();
    private readonly BytesRefBuilder payloadSpare = new BytesRefBuilder();

    /// <summary>
    /// Creates a new iterator, wrapping the specified iterator and returning elements in a random
    /// order.
    /// </summary>
    public UnsortedInputIterator(IInputIterator source) : base(source)
    {
        ords = new int[entries.Count];
        Random random = new Random();
        for (int i = 0; i < ords.Length; i++)
        {
            ords[i] = i;
        }

        for (int i = 0; i < ords.Length; i++)
        {
            int randomPosition = random.NextInt(ords.Length);
            int temp = ords[i];
            ords[i] = ords[randomPosition];
            ords[randomPosition] = temp;
        }
    }

    public override long Weight()
    {
        if (Asserts.Enabled && !(currentOrd == ords[curPos]))
            throw new InvalidOperationException("currentOrd==ords[curPos]");
        return freqs[currentOrd];
    }

    public override BytesRef Next()
    {
        if (++curPos < entries.Count)
        {
            currentOrd = ords[curPos];
            return entries.Get(spare, currentOrd);
        }

        return null;
    }

    public override BytesRef Payload()
    {
        if (HasPayloads() && curPos < payloads.Count)
        {
            if (Asserts.Enabled && !(currentOrd == ords[curPos]))
                throw new InvalidOperationException("currentOrd==ords[curPos]");
            return payloads.Get(payloadSpare, currentOrd);
        }

        return null;
    }

    public override HashSet<BytesRef> Contexts()
    {
        if (HasContexts() && curPos < contextSets.Count)
        {
            if (Asserts.Enabled && !(currentOrd == ords[curPos]))
                throw new InvalidOperationException("currentOrd==ords[curPos]");
            return contextSets[currentOrd];
        }

        return null;
    }
}
