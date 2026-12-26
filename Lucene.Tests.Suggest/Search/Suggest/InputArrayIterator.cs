using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// A <see cref="IInputIterator"/> over a sequence of <see cref="Input"/>s.
/// </summary>
public sealed class InputArrayIterator : IInputIterator
{
    private readonly IEnumerator<Input> i;
    private readonly bool hasPayloads;
    private readonly bool hasContexts;
    private bool first;
    private Input current;
    private readonly BytesRefBuilder spare = new BytesRefBuilder();

    public InputArrayIterator(IEnumerator<Input> i)
    {
        this.i = i;
        if (i.MoveNext())
        {
            current = i.Current;
            first = true;
            this.hasPayloads = current.hasPayloads;
            this.hasContexts = current.hasContexts;
        }
        else
        {
            this.hasPayloads = false;
            this.hasContexts = false;
        }
    }

    public InputArrayIterator(Input[] i) : this(Arrays.AsList(i))
    {
    }

    public InputArrayIterator(IEnumerable<Input> i) : this(i.GetEnumerator())
    {
    }

    public long Weight()
    {
        return current.v;
    }

    public BytesRef Next()
    {
        if (first)
        {
            first = false;
            if (current != null)
            {
                spare.CopyBytes(current.term);
                return spare.Get();
            }

            return null;
        }

        if (i.MoveNext())
        {
            current = i.Current;
            spare.CopyBytes(current.term);
            return spare.Get();
        }

        return null;
    }

    public BytesRef Payload()
    {
        return current.payload;
    }

    public bool HasPayloads()
    {
        return hasPayloads;
    }

    public HashSet<BytesRef> Contexts()
    {
        return current.contexts;
    }

    public bool HasContexts()
    {
        return hasContexts;
    }
}
