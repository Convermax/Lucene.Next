namespace Lucene.Analysis.Hunspell;

/// <summary>
/// An object representing *.dic file entry with its word, flags and morphological data.
/// </summary>
public abstract class DictEntry
{
    private readonly string stem;
    internal DictEntry(string stem)
    {
        this.stem = stem;
    }

    public override string ToString()
    {
        string result = stem;
        string flags = Flags;
        if (!flags.IsEmpty())
        {
            result += "/" + flags;
        }

        string morph = MorphologicalData;
        if (!morph.IsEmpty())
        {
            result += " " + morph;
        }

        return result;
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is DictEntry that))
            return false;
        return stem.Equals(that.stem) && MorphologicalData.Equals(that.MorphologicalData) && Flags.Equals(that.Flags);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(stem, Flags, MorphologicalData);
    }

    /// <summary>
    /// </summary>
    /// <returns>the stem word in the dictionary</returns>
    public virtual string Stem => stem;

    /// <summary>
    /// </summary>
    /// <returns>the flags associated with the dictionary entry, encoded in the same format as in the
    ///     *.dic file, but possibly in a different order</returns>
    public abstract string Flags { get; }
    /// <returns>morphological fields (of <c>kk:vvvvvv</c> form, sorted, space-separated, excluding
    ///     <c>ph:</c>) associated with the homonym at the given entry index, or an empty string</returns>
    public abstract string MorphologicalData { get; }
    /// <param name="key">the key in the form <c>kk:</c> by which to filter the morphological fields</param>
    /// <returns>the values (of <c>vvvvvv</c> form) of morphological fields with the given key
    ///     associated with the homonym at the given entry index</returns>
    public virtual IList<string> GetMorphologicalValues(string key)
    {
        if (Asserts.Enabled && !(key.Length == 3 && key.CharAt(2) == ':'))
            throw new InvalidOperationException("A morphological data key should consist of two letters followed by a semicolon, found: " + key);
        string data = MorphologicalData;
        if (data.IsEmpty() || !data.Contains(key))
            return Collections.EmptyList<string>();
        return Arrays.Stream(data.SplitJava(" ")).Filter((s) => s.StartsWith(key, StringComparison.Ordinal)).Map((s) => s.Substring(3)).ToList();
    }

    internal static DictEntry Create(string stem, string flags)
    {
        return new AnonymousDictEntry(stem, flags);
    }

    private sealed class AnonymousDictEntry : DictEntry
    {
        public override string Flags => flags;

        public override string MorphologicalData => "";

        private readonly string flags;
        public AnonymousDictEntry(string stem, string flags) : base(stem)
        {
            this.flags = flags;
        }
    }
}
