using Lucene.Internal.Hppc;

namespace Lucene.Util.Automaton;

/// <summary>
/// A thin wrapper of <see cref="IntIntHashMap"/> Maps from state in integer representation to its
/// reference count Whenever the count of a state is 0, that state will be removed from the set
/// </summary>
internal sealed class StateSet : IntSet
{
    private readonly IntIntHashMap inner;
    private long hashCode;
    private bool hashUpdated = true;
    private bool arrayUpdated = true;
    private int[] arrayCache = new int[0];
    internal StateSet(int capacity)
    {
        inner = new IntIntHashMap(capacity);
    }

    /// <summary>
    /// Add the state into this set, if it is already there, increase its reference count by 1
    /// </summary>
    /// <param name = "state">an integer representing this state</param>
    internal void Incr(int state)
    {
        if (inner.AddTo(state, 1) == 1)
        {
            KeyChanged();
        }
    }

    /// <summary>
    /// Decrease the reference count of the state, if the count down to 0, remove the state from this
    /// set
    /// </summary>
    /// <param name = "state">an integer representing this state</param>
    internal void Decr(int state)
    {
        if (Asserts.Enabled && !inner.ContainsKey(state))
            throw new InvalidOperationException("inner.ContainsKey(state)");
        int keyIndex = inner.IndexOf(state);
        int count = inner.IndexGet(keyIndex) - 1;
        if (count == 0)
        {
            inner.IndexRemove(keyIndex);
            KeyChanged();
        }
        else
        {
            inner.IndexReplace(keyIndex, count);
        }
    }

    internal void Reset()
    {
        inner.Clear();
        KeyChanged();
    }

    /// <summary>
    /// Create a snapshot of this int set associated with a given state. The snapshot will not retain
    /// any frequency information about the elements of this set, only existence.
    /// </summary>
    /// <param name = "state">the state to associate with the frozen set.</param>
    /// <returns>A new FrozenIntSet with the same values as this set.</returns>
    internal FrozenIntSet Freeze(int state)
    {
        return new FrozenIntSet(GetArray(), LongHashCode(), state);
    }

    private void KeyChanged()
    {
        hashUpdated = false;
        arrayUpdated = false;
    }

    internal override int[] GetArray()
    {
        if (arrayUpdated)
        {
            return arrayCache;
        }

        arrayCache = new int[inner.Count()];
        int i = 0;
        foreach (IntCursor key in inner.Keys())
        {
            arrayCache[i++] = key.value;
        }

        // we need to sort this array since "equals" method depend on this
        Arrays.Sort(arrayCache);
        arrayUpdated = true;
        return arrayCache;
    }

    internal override int Size()
    {
        return inner.Count();
    }

    internal override long LongHashCode()
    {
        if (hashUpdated)
        {
            return hashCode;
        }

        hashCode = inner.Count();
        foreach (IntCursor key in inner.Keys())
        {
            hashCode += BitMixer.Mix(key.value);
        }

        hashUpdated = true;
        return hashCode;
    }
}
