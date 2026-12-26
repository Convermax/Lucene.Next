using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// corresponds to <see cref="IInputIterator"/>'s entries
/// </summary>
public sealed class Input
{
    public readonly BytesRef term;
    public readonly long v;
    public readonly BytesRef payload;
    public readonly bool hasPayloads;
    public readonly HashSet<BytesRef> contexts;
    public readonly bool hasContexts;

    public Input(BytesRef term, long v, BytesRef payload) : this(term, v, payload, true, null, false)
    {
    }

    public Input(string term, long v, BytesRef payload) : this(new BytesRef(term), v, payload)
    {
    }

    public Input(BytesRef term, long v, HashSet<BytesRef> contexts) : this(term, v, null, false, contexts, true)
    {
    }

    public Input(string term, long v, HashSet<BytesRef> contexts) : this(new BytesRef(term), v, null, false, contexts, true)
    {
    }

    public Input(BytesRef term, long v) : this(term, v, null, false, null, false)
    {
    }

    public Input(string term, long v) : this(new BytesRef(term), v, null, false, null, false)
    {
    }

    public Input(string term, int v, BytesRef payload, HashSet<BytesRef> contexts) : this(new BytesRef(term), v, payload, true, contexts, true)
    {
    }

    public Input(BytesRef term, long v, BytesRef payload, HashSet<BytesRef> contexts) : this(term, v, payload, true, contexts, true)
    {
    }

    public Input(BytesRef term, long v, BytesRef payload, bool hasPayloads, HashSet<BytesRef> contexts, bool hasContexts)
    {
        this.term = term;
        this.v = v;
        this.payload = payload;
        this.hasPayloads = hasPayloads;
        this.contexts = contexts;
        this.hasContexts = hasContexts;
    }

    public bool HasContexts()
    {
        return hasContexts;
    }

    public bool HasPayloads()
    {
        return hasPayloads;
    }
}
