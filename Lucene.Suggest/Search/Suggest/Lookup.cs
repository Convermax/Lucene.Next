using Lucene.Search.Spell;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Search.Suggest;

/// <summary>
/// Simple Lookup interface for <see cref="string"/> suggestions.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class Lookup : IAccountable
{
    /// <summary>
    /// Result of a lookup.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public sealed class LookupResult : IComparable<LookupResult>
    {
        /// <summary>
        /// the key's text
        /// </summary>
        public readonly string Key;

        /// <summary>
        /// Expert: custom Object to hold the result of a highlighted suggestion.
        /// </summary>
        public readonly object HighlightKey;

        /// <summary>
        /// the key's weight
        /// </summary>
        public readonly long Value;

        /// <summary>
        /// the key's payload (null if not present)
        /// </summary>
        public readonly BytesRef Payload;

        /// <summary>
        /// the key's contexts (null if not present)
        /// </summary>
        public readonly HashSet<BytesRef> Contexts;

        /// <summary>
        /// Create a new result from a key+weight pair.
        /// </summary>
        public LookupResult(string key, long value) : this(key, null, value, null, null)
        {
        }

        /// <summary>
        /// Create a new result from a key+weight+payload triple.
        /// </summary>
        public LookupResult(string key, long value, BytesRef payload) : this(key, null, value, payload, null)
        {
        }

        /// <summary>
        /// Create a new result from a key+highlightKey+weight+payload triple.
        /// </summary>
        public LookupResult(string key, object highlightKey, long value, BytesRef payload) : this(key, highlightKey, value, payload, null)
        {
        }

        /// <summary>
        /// Create a new result from a key+weight+payload+contexts triple.
        /// </summary>
        public LookupResult(string key, long value, BytesRef payload, HashSet<BytesRef> contexts) : this(key, null, value, payload, contexts)
        {
        }

        /// <summary>
        /// Create a new result from a key+weight+contexts triple.
        /// </summary>
        public LookupResult(string key, long value, HashSet<BytesRef> contexts) : this(key, null, value, null, contexts)
        {
        }

        /// <summary>
        /// Create a new result from a key+highlightKey+weight+payload+contexts triple.
        /// </summary>
        public LookupResult(string key, object highlightKey, long value, BytesRef payload, HashSet<BytesRef> contexts)
        {
            this.Key = key;
            this.HighlightKey = highlightKey;
            this.Value = value;
            this.Payload = payload;
            this.Contexts = contexts;
        }

        public override string ToString()
        {
            return Key + "/" + Value;
        }

        /// <summary>
        /// Compare alphabetically.
        /// </summary>
        public int CompareTo(LookupResult o)
        {
            return CharsequenceComparator.Compare(Key, o.Key);
        }
    }

    /// <summary>
    /// A simple char-by-char comparator for <see cref="string"/>
    /// </summary>
    public static readonly IComparer<string> CharsequenceComparator = new CharSequenceComparator();

    private class CharSequenceComparator : IComparer<string>
    {
        public virtual int Compare(string o1, string o2)
        {
            int l1 = o1.Length;
            int l2 = o2.Length;
            int aStop = Math.Min(l1, l2);
            for (int i = 0; i < aStop; i++)
            {
                int diff = o1.CharAt(i) - o2.CharAt(i);
                if (diff != 0)
                {
                    return diff;
                }
            }
            // One is a prefix of the other, or, they are equal:
            return l1 - l2;
        }
    }

    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public Lookup()
    {
    }

    /// <summary>
    /// Build lookup from a dictionary. Some implementations may require sorted or unsorted keys from
    /// the dictionary's iterator - use <see cref="SortedInputIterator"/> or <see cref="UnsortedInputIterator"/> in
    /// such case.
    /// </summary>
    public virtual void Build(IDictionary dict)
    {
        Build(dict.GetEntryIterator());
    }

    /// <summary>
    /// Calls <see cref="Load(DataInput)"/> after converting <see cref="Stream"/> to <see cref="DataInput"/>
    /// </summary>
    public virtual bool Load(Stream input)
    {
        DataInput dataIn = new InputStreamDataInput(input);
        try
        {
            return Load(dataIn);
        }
        finally
        {
            IOUtils.Dispose(input);
        }
    }

    /// <summary>
    /// Calls <see cref="Store(DataOutput)"/> after converting <see cref="Stream"/> to <see cref="DataOutput"/>
    /// </summary>
    public virtual bool Store(Stream output)
    {
        DataOutput dataOut = new OutputStreamDataOutput(output);
        try
        {
            return Store(dataOut);
        }
        finally
        {
            IOUtils.Dispose(output);
        }
    }

    public abstract long RamBytesUsed { get; }

    public virtual ICollection<IAccountable> GetChildResources() => Collections.EmptyList<IAccountable>();

    /// <summary>
    /// Get the number of entries the lookup was built with
    /// </summary>
    /// <returns>total number of suggester entries</returns>
    public abstract long Count { get; }

    /// <summary>
    /// Builds up a new internal <see cref="Lookup"/> representation based on the given <see cref="IInputIterator"/>. The implementation might re-sort the data internally.
    /// </summary>
    public abstract void Build(IInputIterator inputIterator);

    /// <summary>
    /// Look up a key and return possible completion for this key.
    /// </summary>
    /// <param name="key">lookup key. Depending on the implementation this may be a prefix, misspelling, or
    ///     even infix.</param>
    /// <param name="onlyMorePopular">return only more popular results</param>
    /// <param name="num">maximum number of results to return</param>
    /// <returns>a list of possible completions, with their relative weight (e.g. popularity)</returns>
    public virtual IList<LookupResult> DoLookup(string key, bool onlyMorePopular, int num)
    {
        return DoLookup(key, null, onlyMorePopular, num);
    }

    /// <summary>
    /// Look up a key and return possible completion for this key.
    /// </summary>
    /// <param name="key">lookup key. Depending on the implementation this may be a prefix, misspelling, or
    ///     even infix.</param>
    /// <param name="contexts">contexts to filter the lookup by, or null if all contexts are allowed; if the
    ///     suggestion contains any of the contexts, it's a match</param>
    /// <param name="onlyMorePopular">return only more popular results</param>
    /// <param name="num">maximum number of results to return</param>
    /// <returns>a list of possible completions, with their relative weight (e.g. popularity)</returns>
    public abstract IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, bool onlyMorePopular, int num);

    /// <summary>
    /// Look up a key and return possible completion for this key. This needs to be overridden by all
    /// implementing classes as the default implementation just returns null
    /// </summary>
    /// <param name="key">the lookup key</param>
    /// <param name="contextFilerQuery">A query for further filtering the result of the key lookup</param>
    /// <param name="num">maximum number of results to return</param>
    /// <param name="allTermsRequired">true is all terms are required</param>
    /// <param name="doHighlight">set to true if key should be highlighted</param>
    /// <returns>a list of suggestions/completions. The default implementation returns null, meaning
    ///     each @Lookup implementation should override this and provide their own implementation</returns>
    /// <exception cref="IOException">when IO exception occurs</exception>
    public virtual IList<LookupResult> DoLookup(string key, BooleanQuery contextFilerQuery, int num, bool allTermsRequired, bool doHighlight)
    {
        return null;
    }

    /// <summary>
    /// Persist the constructed lookup data to a directory. Optional operation.
    /// </summary>
    /// <param name="output"><see cref="DataOutput"/> to write the data to.</param>
    /// <returns>true if successful, false if unsuccessful or not supported.</returns>
    /// <exception cref="IOException">when fatal IO error occurs.</exception>
    public abstract bool Store(DataOutput output);

    /// <summary>
    /// Discard current lookup data and load it from a previously saved copy. Optional operation.
    /// </summary>
    /// <param name="input">the <see cref="DataInput"/> to load the lookup data.</param>
    /// <returns>true if completed successfully, false if unsuccessful or not supported.</returns>
    /// <exception cref="IOException">when fatal IO error occurs.</exception>
    public abstract bool Load(DataInput input);
}
