using System.Collections;
using System.Text;
using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// A simple class that stores key Strings as char[]'s in a hash table. Note that this is not a
/// general purpose class. For example, it cannot remove items from the map, nor does it resize its
/// hash table to be smaller, etc. It is designed to be quick to retrieve items by char[] keys
/// without the necessity of converting to a String first.
/// </summary>
public class CharArrayMap<V> : AbstractMap<object, V>
{
    // private only because missing generics
    private static readonly CharArrayMap<V> EMPTY_MAP = new EmptyCharArrayMap<V>();
    private static readonly int INIT_SIZE = 8;
    private readonly bool ignoreCase;
    private int count;
    // package private because used in CharArraySet's non Set-conform CharArraySetIterator
    internal char[][] keys;
    // package private because used in CharArraySet's non Set-conform CharArraySetIterator
    internal V[] values;
    /// <summary>
    /// Create map with enough capacity to hold startSize terms
    /// </summary>
    /// <param name="startSize">the initial capacity</param>
    /// <param name="ignoreCase"><c>false</c> if and only if the set should be case sensitive otherwise
    ///     <c>true</c>.</param>
    public CharArrayMap(int startSize, bool ignoreCase)
    {
        this.ignoreCase = ignoreCase;
        int size = INIT_SIZE;
        while (startSize + (startSize >> 2) > size)
        {
            size <<= 1;
        }

        keys = new char[size][];
        values = (V[])(new V[size]);
    }

    /// <summary>
    /// Returns <c>true</c> if this map matches keys case-insensitively.
    /// </summary>
    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }

    /// <summary>
    /// Creates a map from the mappings in another map.
    /// </summary>
    /// <param name="c">a map whose mappings to be copied</param>
    /// <param name="ignoreCase"><c>false</c> if and only if the set should be case sensitive otherwise
    ///     <c>true</c>.</param>
    public CharArrayMap(IDictionary<object, V> c, bool ignoreCase) : this(c.Count, ignoreCase)
    {
        foreach (var kv in c)
        {
            char[] key = kv.Key is char[] chArr ? chArr : kv.Key.ToString().ToCharArray();
            this.TryPut(key, kv.Value, out V dummy);
        }
    }

    /// <summary>
    /// Create set from the supplied map (used internally for readonly maps...)
    /// </summary>
    private CharArrayMap(CharArrayMap<V> toCopy)
    {
        this.keys = toCopy.keys;
        this.values = toCopy.values;
        this.ignoreCase = toCopy.ignoreCase;
        this.count = toCopy.count;
    }

    /// <summary>
    /// Clears all entries in this map. This method is supported for reusing, but not <c>Dictionary.Remove</c>.
    /// </summary>
    public virtual void Clear()
    {
        count = 0;
        Arrays.Fill(keys, null);
        Arrays.Fill(values, default);
    }

    /// <summary>
    /// true if the <c>len</c> chars of <c>text</c> starting at <c>off</c> are in the
    /// <see cref="KeySet()"/>
    /// </summary>
    public virtual bool ContainsKey(char[] text, int off, int len)
    {
        return keys[GetSlot(text, off, len)] != null;
    }

    /// <summary>
    /// true if the <c>CharSequence</c> is in the <see cref="KeySet()"/>
    /// </summary>
    public virtual bool ContainsKey(string cs)
    {
        return keys[GetSlot(cs)] != null;
    }

    public override bool ContainsKey(object o)
    {
        if (o is char[] text)
        {
            return ContainsKey(text, 0, text.Length);
        }

        return ContainsKey(o.ToString());
    }

    /// <summary>
    /// returns the value of the mapping of <c>len</c> chars of <c>text</c> starting at
    /// <c>off</c>
    /// </summary>
    public virtual bool TryGetValue(char[] text, int off, int len, out V? val)
    {
        var slotId = GetSlot(text, off, len);
        var hasSlot = keys[slotId] != null;
        if (!hasSlot)
        {
            val = default;
            return false;
        }
        val = values[slotId];
        return true;
    }

    /// <summary>
    /// returns the value of the mapping of the chars inside this <c>CharSequence</c>
    /// </summary>
    public virtual bool TryGetValue(string cs, out V? val)
    {
        var slotId = GetSlot(cs);
        var hasSlot = keys[slotId] != null;
        if (!hasSlot)
        {
            val = default;
            return false;
        }
        val = values[slotId];
        return true;
    }

    public override bool TryGetValue(object o, out V? val)
    {
        if (o is char[] text)
        {
            return TryGetValue(text, 0, text.Length, out val);
        }
        return TryGetValue(o.ToString(), out val);
    }

    private int GetSlot(char[] text, int off, int len)
    {
        int code = GetHashCode(text, off, len);
        int pos = code & (keys.Length - 1);
        char[] text2 = keys[pos];
        if (text2 != null && !Equals(text, off, len, text2))
        {
            int inc = ((code >> 8) + code) | 1;
            do
            {
                code += inc;
                pos = code & (keys.Length - 1);
                text2 = keys[pos];
            }
            while (text2 != null && !Equals(text, off, len, text2));
        }

        return pos;
    }

    /// <summary>
    /// Returns true if the String is in the set
    /// </summary>
    private int GetSlot(string text)
    {
        int code = GetHashCode(text);
        int pos = code & (keys.Length - 1);
        char[] text2 = keys[pos];
        if (text2 != null && !Equals(text, text2))
        {
            int inc = ((code >> 8) + code) | 1;
            do
            {
                code += inc;
                pos = code & (keys.Length - 1);
                text2 = keys[pos];
            }
            while (text2 != null && !Equals(text, text2));
        }

        return pos;
    }

    /// <summary>
    /// Add the given mapping.
    /// </summary>
    public virtual K? Put<K>(ICharSequence text, K value, K? def = null)
        where K : struct, V
    {
        // could be more efficient
        return Put(text.ToString(), value);
    }

    public virtual K? Put<K>(ICharSequence text, K value)
        where K : class, V
    {
        // could be more efficient
        return Put(text.ToString(), value);
    }

    public override K? Put<K>(object o, K value, K? def = null)
        where K : struct
    {
        if (o is char[])
        {
            return Put<K>((char[])o, value);
        }

        return Put<K>(o.ToString(), value);
    }

    public override K? Put<K>(object o, K value)
        where K : class
    {
        if (o is char[])
        {
            return Put<K>((char[])o, value);
        }

        return Put<K>(o.ToString(), value);
    }

    /// <summary>
    /// Add the given mapping.
    /// </summary>
    public virtual K? Put<K>(string text, K value, K? def = null)
        where K : struct, V
    {
        return Put<K>(text.ToCharArray(), value);
    }

    public virtual K? Put<K>(string text, K value)
        where K : class, V
    {
        return Put<K>(text.ToCharArray(), value);
    }

    /// <summary>
    /// Add the given mapping. If ignoreCase is true for this Set, the text array will be directly
    /// modified. The user should never modify this text array after calling this method.
    /// </summary>
    public virtual K? Put<K>(char[] text, K value, K? def = null)
        where K : struct, V
    {
        if (!TryPut(text, value, out V old))
        {
            return null;
        }

        return (K)old;
    }

    public virtual K? Put<K>(char[] text, K value, K? def = null)
        where K : class, V
    {
        if (!TryPut(text, value, out V old))
        {
            return null;
        }

        return (K)old;
    }

    private bool TryPut(char[] text, V value, out V oldValue)
    {
        if (ignoreCase)
        {
            CharacterUtils.ToLowerCase(text, 0, text.Length);
        }

        int slot = GetSlot(text, 0, text.Length);
        if (keys[slot] != null)
        {
            oldValue = values[slot];
            values[slot] = value;
            return true;
        }

        keys[slot] = text;
        values[slot] = value;
        count++;
        if (count + (count >> 2) > keys.Length)
        {
            Rehash();
        }

        oldValue = default;
        return false;
    }

    private void Rehash()
    {
        if (Asserts.Enabled && !(keys.Length == values.Length))
            throw new InvalidOperationException("keys.length==values.length");
        int newSize = 2 * keys.Length;
        char[][] oldkeys = keys;
        V[] oldvalues = values;
        keys = new char[newSize][];
        values = (V[])(new V[newSize]);
        for (int i = 0; i < oldkeys.Length; i++)
        {
            char[] text = oldkeys[i];
            if (text != null)
            {
                // todo: could be faster... no need to compare strings on collision
                int slot = GetSlot(text, 0, text.Length);
                keys[slot] = text;
                values[slot] = oldvalues[i];
            }
        }
    }

    private bool Equals(char[] text1, int off, int len, char[] text2)
    {
        if (len != text2.Length)
            return false;
        int limit = off + len;
        if (ignoreCase)
        {
            for (int i = 0; i < len;)
            {
                int codePointAt = Character.CodePointAt(text1, off + i, limit);
                if (CharUtils.ToLower(codePointAt) != Character.CodePointAt(text2, i, text2.Length))
                    return false;
                i += Character.CharCount(codePointAt);
            }
        }
        else
        {
            for (int i = 0; i < len; i++)
            {
                if (text1[off + i] != text2[i])
                    return false;
            }
        }

        return true;
    }

    private bool Equals(string text1, char[] text2)
    {
        int len = text1.Length;
        if (len != text2.Length)
            return false;
        if (ignoreCase)
        {
            for (int i = 0; i < len;)
            {
                int codePointAt = Character.CodePointAt(text1, i);
                if (CharUtils.ToLower(codePointAt) != Character.CodePointAt(text2, i, text2.Length))
                    return false;
                i += Character.CharCount(codePointAt);
            }
        }
        else
        {
            for (int i = 0; i < len; i++)
            {
                if (text1.CharAt(i) != text2[i])
                    return false;
            }
        }

        return true;
    }

    private int GetHashCode(char[] text, int offset, int len)
    {
        if (text == null)
            throw new NullReferenceException();
        if (ignoreCase)
        {
            int stop = offset + len;
            int code = 0;
            for (int i = offset; i < stop;)
            {
                int codePointAt = Character.CodePointAt(text, i, stop);
                code = code * 31 + CharUtils.ToLower(codePointAt);
                i += Character.CharCount(codePointAt);
            }

            return code;
        }

        return CharsRef.StringHashCode(text, offset, len);
    }

    private int GetHashCode(string text)
    {
        if (text == null)
            throw new NullReferenceException();
        int code = 0;
        int len = text.Length;
        if (ignoreCase)
        {
            for (int i = 0; i < len;)
            {
                int codePointAt = Character.CodePointAt(text, i);
                code = code * 31 + CharUtils.ToLower(codePointAt);
                i += Character.CharCount(codePointAt);
            }
        }
        else
        {
            for (int i = 0; i < len; i++)
            {
                code = code * 31 + text.CharAt(i);
            }
        }

        return code;
    }

    public virtual V Remove(object key)
    {
        throw new NotSupportedException();
    }

    public override int Size()
    {
        return count;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("{");
        foreach (var entry in EntrySet())
        {
            if (sb.Length > 1)
                sb.Append(", ");
            sb.Append(entry);
        }

        return sb.Append('}').ToString();
    }

    private EntrySetClass entrySet = null;
    //private CharArraySet keySet = null;
    private ICollection<object> keySet = null;

    internal virtual EntrySetClass CreateEntrySet()
    {
        return new EntrySetClass(true, this);
    }

    public virtual EntrySetClass EntrySet()
    {
        if (entrySet == null)
        {
            entrySet = CreateEntrySet();
        }

        return entrySet;
    }

    // helper for CharArraySet to not produce endless recursion
    internal IEnumerable<object> OriginalKeySet()
    {
        return Keys;
    }

    /// <summary>
    /// Returns an <see cref="CharArraySet"/> view on the map's keys. The set will use the same <c>matchVersion</c> as this map.
    /// </summary>
    public virtual ICollection<object> KeySet()
    //public virtual CharArraySet KeySet()
    {
        if (keySet == null)
        {
            // prevent adding of entries
            keySet = new AnonymousCharArrayList(this);
            //keySet = new AnonymousCharArraySet((this));
        }

        return keySet;
    }

    private sealed class AnonymousCharArrayList : ICollection<object>
    {
        private CharArrayMap<V> vs;

        public AnonymousCharArrayList(CharArrayMap<V> vs)
        {
            this.vs = vs;
        }

        public int Count => vs.Size();

        public bool IsReadOnly => false;

        public void Add(object item)
        {
            throw new NotSupportedException();
        }

        public void Clear()
        {
            vs.Clear();
        }

        public bool Contains(object item)
        {
            return vs.ContainsKey(item);
        }

        public void CopyTo(object[] array, int arrayIndex)
        {
            ArgumentNullException.ThrowIfNull(array);
            if (arrayIndex < 0 || arrayIndex > array.Length)
                throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < vs.Size())
                throw new ArgumentException("Destination array is not long enough.");
            int i = arrayIndex;
            foreach (object item in this)
                array[i++] = item;
        }

        public IEnumerator<object> GetEnumerator()
        {
            return vs.OriginalKeySet().GetEnumerator();
        }

        public bool Remove(object item)
        {
            throw new NotSupportedException();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public override string ToString()
        {
            return $"[{string.Join(", ", this.Select(v => new string((char[])v)))}]";
        }
    }
    //private sealed class AnonymousCharArraySet<T> : CharArraySet
    //    where T : class
    //{
    //    internal AnonymousCharArraySet(CharArrayMap<T> map) : base(map)
    //    {
    //    }

    //    public override bool Add(object o)
    //    {
    //        throw new NotSupportedException();
    //    }

    //    public override bool Add(ICharSequence text)
    //    {
    //        throw new NotSupportedException();
    //    }

    //    public override bool Add(string text)
    //    {
    //        throw new NotSupportedException();
    //    }

    //    public override bool Add(char[] text)
    //    {
    //        throw new NotSupportedException();
    //    }
    //}

    /// <summary>
    /// public iterator class so efficient methods are exposed to users
    /// </summary>
    public class EntryIterator : JavaIteratorAdapter<MapEntry/*KeyValuePair<object, V>*/>
    {
        private int pos = -1;
        private int lastPos;
        private readonly bool allowModify;
        internal EntryIterator(bool allowModify, CharArrayMap<V> pclass)
        {
            this.pclass = pclass;
            this.allowModify = allowModify;
            GoNext();
        }

        private void GoNext()
        {
            lastPos = pos;
            pos++;
            while (pos < this.pclass.keys.Length && this.pclass.keys[pos] == null)
                pos++;
        }

        public override bool HasNext()
        {
            return pos < this.pclass.keys.Length;
        }

        /// <summary>
        /// gets the next key... do not modify the returned char[]
        /// </summary>
        public virtual char[] NextKey()
        {
            GoNext();
            return this.pclass.keys[lastPos];
        }

        /// <summary>
        /// gets the next key as a newly created String object
        /// </summary>
        public virtual string NextKeyString()
        {
            return new string(NextKey());
        }

        /// <summary>
        /// returns the value associated with the last key returned
        /// </summary>
        public virtual V CurrentValue()
        {
            return this.pclass.values[lastPos];
        }

        /// <summary>
        /// sets the value associated with the last key returned
        /// </summary>
        public virtual V SetValue(V value)
        {
            if (!allowModify)
                throw new NotSupportedException();
            V old = this.pclass.values[lastPos];
            this.pclass.values[lastPos] = value;
            return old;
        }

        /// <summary>
        /// use nextCharArray() + currentValue() for better efficiency.
        /// </summary>
        public override MapEntry Next()
        {
            GoNext();
            return new MapEntry(lastPos, allowModify, pclass);
        }

        public virtual void Remove()
        {
            throw new NotSupportedException();
        }

        private readonly CharArrayMap<V> pclass;
    }

    public sealed class MapEntry/* : KeyValuePair<object, V>*/
    {
        private readonly int pos;
        private readonly bool allowModify;
        internal MapEntry(int pos, bool allowModify, CharArrayMap<V> pclass)
        {
            this.pclass = pclass;
            this.pos = pos;
            this.allowModify = allowModify;
        }

        public object GetKey()
        {
            // we must clone here, as putAll to another CharArrayMap
            // with other case sensitivity flag would corrupt the keys
            return this.pclass.keys[pos].Clone();
        }

        public V GetValue()
        {
            return this.pclass.values[pos];
        }

        public V SetValue(V value)
        {
            if (!allowModify)
                throw new NotSupportedException();
            V old = this.pclass.values[pos];
            this.pclass.values[pos] = value;
            return old;
        }

        public override string ToString()
        {
            return new StringBuilder().Append(this.pclass.keys[pos]).Append('=').Append(Object.Equals(this.pclass.values[pos], this) ? "(this Map)" : this.pclass.values[pos]).ToString();
        }

        private readonly CharArrayMap<V> pclass;
    }

    /// <summary>
    /// public EntrySet class so efficient methods are exposed to users
    /// </summary>
    public sealed class EntrySetClass : IEnumerable<MapEntry> /* : AbstractSet<MapEntry>*/
    {
        private readonly bool allowModify;
        internal EntrySetClass(bool allowModify, CharArrayMap<V> pclass)
        {
            this.allowModify = allowModify;
            this.pclass = pclass;
        }

        public EntryIterator GetEnumerator()
        {
            return new EntryIterator(allowModify, pclass);
        }

        public bool Contains(object o)
        {
            if (!(o is KeyValuePair<object, V>))
                return false;
            KeyValuePair<object, V> e = (KeyValuePair<object, V>)o;
            object key = e.GetKey();
            V val = e.GetValue();
            bool result = this.pclass.TryGetValue(key, out V v);
            return !result ? val == null : v.Equals(val);
        }

        public bool Remove(object o)
        {
            throw new NotSupportedException();
        }

        public int Size()
        {
            return this.pclass.count;
        }

        public void Clear()
        {
            if (!allowModify)
                throw new NotSupportedException();
            this.pclass.Clear();
        }

        public override string ToString()
        {
            return $"[{string.Join(", ", this.Select(v => $"{new string((char[])v.GetKey())}={v.GetValue()}"))}]";
        }

        IEnumerator<MapEntry> IEnumerable<MapEntry>.GetEnumerator()
        {
            return GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private readonly CharArrayMap<V> pclass;
    }

    /// <summary>
    /// Returns an unmodifiable <see cref="Lucene.Analysis.CharArrayMap{T}"/>. This allows to provide unmodifiable views of
    /// internal map for "read-only" use.
    /// </summary>
    /// <param name="map">a map for which the unmodifiable map is returned.</param>
    /// <returns>an new unmodifiable <see cref="Lucene.Analysis.CharArrayMap{T}"/>.</returns>
    /// <exception cref="NullReferenceException">if the given map is <c>null</c>.</exception>
    public static CharArrayMap<V> UnmodifiableMap<V>(CharArrayMap<V> map)
    {
        if (map == null)
            throw new NullReferenceException("Given map is null");
        if (map == EmptyMap<V>() || map.IsEmpty())
            return EmptyMap<V>();
        if (map is UnmodifiableCharArrayMap<V>)
            return map;
        return new UnmodifiableCharArrayMap<V>(map);
    }

    /// <summary>
    /// Returns a copy of the given map as a <see cref="Lucene.Analysis.CharArrayMap{T}"/>. If the given map is a <see cref="Lucene.Analysis.CharArrayMap{T}"/> the ignoreCase property will be preserved.
    /// </summary>
    /// <param name="map">a map to copy</param>
    /// <returns>a copy of the given map as a <see cref="Lucene.Analysis.CharArrayMap{T}"/>. If the given map is a <see cref="Lucene.Analysis.CharArrayMap{T}"/> the ignoreCase property as well as the matchVersion will be of the given map
    ///     will be preserved.</returns>
    public static CharArrayMap<V> Copy<V>(CharArrayMap<V> map)
        where V : class
    {
        if (Object.Equals(map, EMPTY_MAP))
            return EmptyMap<V>();
        if (map is CharArrayMap<V>)
        {
            CharArrayMap<V> m = (CharArrayMap<V>)map;
            // use fast path instead of iterating all values
            // this is even on very small sets ~10 times faster than iterating
            char[][] keys = new char[m.keys.Length][];
            Array.Copy(m.keys, 0, keys, 0, keys.Length);
            V[] values = (V[])(new V[m.values.Length]);
            Array.Copy(m.values, 0, values, 0, values.Length);
            m = new CharArrayMap<V>(m);
            m.keys = keys;
            m.values = values;
            return m;
        }

        throw new NullReferenceException("Given map is null");
        //return new CharArrayMap<V>(map, false);
    }

    /// <summary>
    /// Returns an empty, unmodifiable map.
    /// </summary>
    public static CharArrayMap<V> EmptyMap<V>()
    {
        return (CharArrayMap<V>)CharArrayMap<V>.EMPTY_MAP;
    }

    // package private CharArraySet instanceof check in CharArraySet
    internal class UnmodifiableCharArrayMap<V> : CharArrayMap<V>
    {
        internal UnmodifiableCharArrayMap(CharArrayMap<V> map) : base(map)
        {
        }

        public override void Clear()
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(ICharSequence text, K value, K? def = null)
            where K : struct
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(ICharSequence text, K value)
            where K : class
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(object o, K value, K? def = null)
            where K : struct
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(object o, K value)
            where K : class
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(string text, K value, K? def = null)
            where K : struct
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(string text, K value)
            where K : class
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(char[] text, K value, K? def = null)
            where K : struct
        {
            throw new NotSupportedException();
        }

        public override K? Put<K>(char[] text, K value, K? def = null)
            where K : class
        {
            throw new NotSupportedException();
        }

        public override V Remove(object key)
        {
            throw new NotSupportedException();
        }

        internal override EntrySetClass CreateEntrySet()
        {
            return new EntrySetClass(false, this);
        }
    }

    /// <summary>
    /// Empty <c>lucene.analysis.CharArrayMap.UnmodifiableCharArrayMap</c> optimized for
    /// speed. Contains checks will always return <c>false</c> or throw NPE if necessary.
    /// </summary>
    private sealed class EmptyCharArrayMap<V> : UnmodifiableCharArrayMap<V>
    {
        internal EmptyCharArrayMap() : base(new CharArrayMap<V>(0, false))
        {
        }

        public override bool ContainsKey(char[] text, int off, int len)
        {
            if (text == null)
                throw new NullReferenceException();
            return false;
        }

        public override bool ContainsKey(string cs)
        {
            if (cs == null)
                throw new NullReferenceException();
            return false;
        }

        public override bool ContainsKey(object o)
        {
            if (o == null)
                throw new NullReferenceException();
            return false;
        }

        public override bool TryGetValue(char[] text, int off, int len, out V val)
        {
            if (text == null)
                throw new NullReferenceException();
            val = default;
            return false;
        }

        public override bool TryGetValue(string cs, out V val)
        {
            if (cs == null)
                throw new NullReferenceException();
            val = default;
            return false;
        }

        public override bool TryGetValue(object o, out V val)
        {
            if (o == null)
                throw new NullReferenceException();
            val = default;
            return false;
        }
    }

    public override IEnumerator<KeyValuePair<object, V>> GetEnumerator()
    {
        foreach (var item in EntrySet())
        {
            yield return new KeyValuePair<object, V>(item.GetKey(), item.GetValue());
        }
    }

    public override IEnumerable<V> Values => new DebuggableValues(this.AsEnumerable().Select(kv => kv.Value));
    public override IEnumerable<object> Keys => this.AsEnumerable().Select(kv => kv.Key);

    private class DebuggableValues : IEnumerable<V>
    {
        private IEnumerable<V> enumerable;

        public DebuggableValues(IEnumerable<V> enumerable)
        {
            this.enumerable = enumerable;
        }

        public IEnumerator<V> GetEnumerator()
        {
            return enumerable.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public override string ToString()
        {
            return $"[{string.Join(", ", this.Select(v => v.ToString()))}]";
        }
    }
}
