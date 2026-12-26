using System.Text;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// A simple class that stores Strings as char[]'s in a hash table. Note that this is not a general
/// purpose class. For example, it cannot remove items from the set, nor does it resize its hash
/// table to be smaller, etc. It is designed to be quick to test if a char[] is in the set without
/// the necessity of converting it to a String first.
/// </para>
/// <para>
/// <i>Please note:</i> This class implements <see cref="ISet{T}">Set</see> but does not behave like
/// it should in all cases. The generic type is <c>Set&lt;Object&gt;</c>, because you can add any object
/// to it, that has a string representation. The add methods will use <c>object.ToString</c> and
/// store the result using a <c>char[]</c> buffer. The same behavior have the <c>contains()</c>
/// methods. The <c>GetEnumerator()</c> returns an <c>Iterator&lt;char[]&gt;</c>.
/// </para>
/// </summary>
public class CharArraySet : AbstractSet<object>, IEnumerable<object>
{
    /// <summary>
    /// An empty <c>CharArraySet</c>.
    /// </summary>
    public static readonly CharArraySet EmptySet = new CharArraySet(CharArrayMap<object>.EmptyMap<object>());
    private static readonly object Placeholder = new object();
    private readonly CharArrayMap<object> map;
    /// <summary>
    /// Create set with enough capacity to hold startSize terms
    /// </summary>
    /// <param name="startSize">the initial capacity</param>
    /// <param name="ignoreCase"><c>false</c> if and only if the set should be case sensitive otherwise
    ///     <c>true</c>.</param>
    public CharArraySet(int startSize, bool ignoreCase) : this(new CharArrayMap<object>(startSize, ignoreCase))
    {
    }

    /// <summary>
    /// Creates a set from a Collection of objects.
    /// </summary>
    /// <param name="c">a collection whose elements to be placed into the set</param>
    /// <param name="ignoreCase"><c>false</c> if and only if the set should be case sensitive otherwise
    ///     <c>true</c>.</param>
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
    /// Create set from the specified map (internal only), used also by <see cref="CharArrayMap{T}.KeySet()"/>
    /// </summary>
    internal CharArraySet(CharArrayMap<object> map)
    {
        this.map = map;
    }

    /// <summary>
    /// Clears all entries in this set. This method is supported for reusing, but not <c>ISet.Remove</c>.
    /// </summary>
    public override void Clear()
    {
        map.Clear();
    }

    /// <summary>
    /// true if the <c>len</c> chars of <c>text</c> starting at <c>off</c> are in the
    /// set
    /// </summary>
    public virtual bool Contains(char[] text, int off, int len)
    {
        return map.ContainsKey(text, off, len);
    }

    /// <summary>
    /// true if the <c>text</c> is in the set
    /// </summary>
    public virtual bool Contains(ReadOnlySpan<char> text)
    {
        return map.ContainsKey(text);
    }

    /// <summary>
    /// true if the <c>string</c> is in the set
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
        return map.Put(o, Placeholder) == null;
    }

    /// <summary>
    /// Add this span into the set
    /// </summary>
    public virtual bool Add(ReadOnlySpan<char> text)
    {
        return map.Put(text, Placeholder) == null;
    }

    /// <summary>
    /// Add this String into the set
    /// </summary>
    public virtual bool Add(string text)
    {
        return map.Put(text, Placeholder) == null;
    }

    /// <summary>
    /// Add this char[] directly to the set. If ignoreCase is true for this Set, the text array will be
    /// directly modified. The user should never modify this text array after calling this method.
    /// </summary>
    public virtual bool Add(char[] text)
    {
        return map.Put(text, Placeholder) == null;
    }

    public override int Count => map.Count;

    /// <summary>
    /// Returns an unmodifiable <see cref="Lucene.Analysis.CharArraySet"/>. This allows to provide unmodifiable views of
    /// internal sets for "read-only" use.
    /// </summary>
    /// <param name="set">a set for which the unmodifiable set is returned.</param>
    /// <returns>an new unmodifiable <see cref="Lucene.Analysis.CharArraySet"/>.</returns>
    /// <exception cref="NullReferenceException">if the given set is <c>null</c>.</exception>
    public static CharArraySet UnmodifiableSet(CharArraySet set)
    {
        if (set == null)
            throw new NullReferenceException("Given set is null");
        if (set == EmptySet)
            return EmptySet;
        if (set.map is CharArrayMap<object>.UnmodifiableCharArrayMap<object>)
            return set;
        return new CharArraySet(CharArrayMap<object>.UnmodifiableMap(set.map));
    }

    /// <summary>
    /// Returns a copy of the given set as a <see cref="Lucene.Analysis.CharArraySet"/>. If the given set is a <see cref="Lucene.Analysis.CharArraySet"/> the ignoreCase property will be preserved.
    /// </summary>
    /// <param name="en">a set to copy</param>
    /// <returns>a copy of the given set as a <see cref="Lucene.Analysis.CharArraySet"/>. If the given set is a <see cref="Lucene.Analysis.CharArraySet"/> the ignoreCase property as well as the matchVersion will be of the given set
    ///     will be preserved.</returns>
    public static CharArraySet Copy(IEnumerable<object> en)
    {
        if (en == EmptySet)
            return EmptySet;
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
    /// Returns an <see cref="IEnumerator{T}"/> for <c>char[]</c> instances in this set.
    /// </summary>
    public override IEnumerator<object> GetEnumerator()
    {
        // use the AbstractSet#keySet()'s iterator (to not produce endless recursion)
        return map.OriginalKeySet().GetEnumerator();
    }

    /// <summary>
    /// Returns <c>true</c> if this set matches entries case-insensitively.
    /// </summary>
    public virtual bool IsIgnoreCase => map.IsIgnoreCase;

    // Ahead of Java: #16261, sets of the same words are equal and have the same hash code
    public override bool Equals(object o)
    {
        if (o == this)
            return true;
        if (!(o is CharArraySet other))
            return false;
        if (IsIgnoreCase != other.IsIgnoreCase)
            return false;
        if (Count != other.Count)
            return false;
        return IsSupersetOf(other);
    }

    public override int GetHashCode()
    {
        int h = IsIgnoreCase ? 1231 : 1237;
        foreach (char[] key in map.keys)
        {
            if (key != null)
            {
                h += Arrays.GetHashCode(key);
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
                sb.Append((char[])item);
            }
            else
            {
                sb.Append(item);
            }
        }

        return sb.Append(']').ToString();
    }
}
