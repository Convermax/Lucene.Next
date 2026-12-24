using System.Text;
using J2N;
using J2N.Text;

namespace Lucene.Analysis;

public class CharArraySet : AbstractSet<object>, IEnumerable<object>
{
    /// <summary>
    /// An empty {@code CharArraySet}.
    /// </summary>
    public static readonly CharArraySet EMPTY_SET = new CharArraySet(CharArrayMap<object>.EmptyMap<object>());
    private static readonly object PLACEHOLDER = new object();
    private readonly CharArrayMap<object> map;
    /// <summary>
    /// Create set with enough capacity to hold startSize terms
    /// </summary>
    /// <param name = "startSize">the initial capacity</param>
    /// <param name = "ignoreCase"><code>false</code> if and only if the set should be case sensitive otherwise
    ///     <code>true</code>.</param>
    public CharArraySet(int startSize, bool ignoreCase) : this(new CharArrayMap<object>(startSize, ignoreCase))
    {
    }

    /// <summary>
    /// Creates a set from a Collection of objects.
    /// </summary>
    /// <param name = "c">a collection whose elements to be placed into the set</param>
    /// <param name = "ignoreCase"><code>false</code> if and only if the set should be case sensitive otherwise
    ///     <code>true</code>.</param>
    public CharArraySet(ISet<object> c, bool ignoreCase) : this(c.Count, ignoreCase)
    {
        AddAll(c);
    }

    public CharArraySet(IReadOnlyCollection<object> c, bool ignoreCase) : this(c.Count, ignoreCase)
    {
        AddAll(c);
    }

    public CharArraySet(CharArraySet c, bool ignoreCase) : this(c.Count, ignoreCase)
    {
        AddAll(c);
    }

    /// <summary>
    /// Create set from the specified map (internal only), used also by {@link CharArrayMap#keySet()}
    /// </summary>
    internal CharArraySet(CharArrayMap<object> map)
    {
        this.map = map;
    }

    /// <summary>
    /// Clears all entries in this set. This method is supported for reusing, but not {@link
    /// Set#remove}.
    /// </summary>
    public override void Clear()
    {
        map.Clear();
    }

    /// <summary>
    /// true if the <code>len</code> chars of <code>text</code> starting at <code>off</code> are in the
    /// set
    /// </summary>
    public virtual bool Contains(char[] text, int off, int len)
    {
        return map.ContainsKey(text, off, len);
    }

    /// <summary>
    /// true if the <code>CharSequence</code> is in the set
    /// </summary>
    public virtual bool Contains(string cs)
    {
        return map.ContainsKey(cs);
    }

    public override bool Contains(object o)
    {
        return map.ContainsKey(o);
    }

    public override bool Add(object o)
    {
        return map.Put(o, PLACEHOLDER) == null;
    }

    /// <summary>
    /// Add this CharSequence into the set
    /// </summary>
    public virtual bool Add(ICharSequence text)
    {
        return map.Put(text, PLACEHOLDER) == null;
    }

    /// <summary>
    /// Add this String into the set
    /// </summary>
    public virtual bool Add(string text)
    {
        return map.Put(text, PLACEHOLDER) == null;
    }

    /// <summary>
    /// Add this char[] directly to the set. If ignoreCase is true for this Set, the text array will be
    /// directly modified. The user should never modify this text array after calling this method.
    /// </summary>
    public virtual bool Add(char[] text)
    {
        return map.Put(text, PLACEHOLDER) == null;
    }

    public override int Size()
    {
        return map.Size();
    }

    /// <summary>
    /// Returns an unmodifiable {@link CharArraySet}. This allows to provide unmodifiable views of
    /// internal sets for "read-only" use.
    /// </summary>
    /// <param name = "set">a set for which the unmodifiable set is returned.</param>
    /// <returns>an new unmodifiable {@link CharArraySet}.</returns>
    /// <exception cref = "NullPointerException">if the given set is <code>null</code>.</exception>
    public static CharArraySet UnmodifiableSet(CharArraySet set)
    {
        if (set == null)
            throw new NullReferenceException("Given set is null");
        if (set == EMPTY_SET)
            return EMPTY_SET;
        if (set.map is CharArrayMap<object>.UnmodifiableCharArrayMap<object>)
            return set;
        return new CharArraySet(CharArrayMap<object>.UnmodifiableMap(set.map));
    }

    /// <summary>
    /// Returns a copy of the given set as a {@link CharArraySet}. If the given set is a {@link
    /// CharArraySet} the ignoreCase property will be preserved.
    /// </summary>
    /// <param name = "en">a set to copy</param>
    /// <returns>a copy of the given set as a {@link CharArraySet}. If the given set is a {@link
    ///     CharArraySet} the ignoreCase property as well as the matchVersion will be of the given set
    ///     will be preserved.</returns>
    public static CharArraySet Copy(IEnumerable<object> en)
    {
        if (en == EMPTY_SET)
            return EMPTY_SET;
        switch (en)
        {
            case CharArraySet csa:
                {
                    return new CharArraySet(CharArrayMap<object>.Copy(csa.map));
                }
            case IReadOnlyCollection<object> roColl:
                return new CharArraySet(roColl, false);
            default:
                throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Returns an {@link Iterator} for {@code char[]} instances in this set.
    /// </summary>
    public override IEnumerator<object> GetEnumerator()
    {
        // use the AbstractSet#keySet()'s iterator (to not produce endless recursion)
        return map.OriginalKeySet().GetEnumerator();
    }

    /// <summary>
    /// Returns {@code true} if this set matches entries case-insensitively.
    /// </summary>
    public virtual bool IsIgnoreCase()
    {
        return map.IsIgnoreCase();
    }

    // Ahead of Java: #16261, sets of the same words are equal and have the same hash code
    public override bool Equals(object o)
    {
        if (o == this)
            return true;
        if (!(o is CharArraySet other))
            return false;
        if (IsIgnoreCase() != other.IsIgnoreCase())
            return false;
        if (Size() != other.Size())
            return false;
        return IsSupersetOf(other);
    }

    public override int GetHashCode()
    {
        int h = IsIgnoreCase() ? 1231 : 1237;
        foreach (char[] key in map.keys)
        {
            if (key != null)
            {
                h += DummyArrays.GetHashCode(key);
            }
        }

        return h;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("[");
        foreach (object item in this)
        {
            if (sb.Length > 1)
                sb.Append(", ");
            if (item is char[])
            {
                sb.Append((char[])(item));
            }
            else
            {
                sb.Append(item);
            }
        }

        return sb.Append(']').ToString();
    }
}
