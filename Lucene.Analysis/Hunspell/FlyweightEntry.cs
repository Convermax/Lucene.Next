using Lucene.Util;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// A mutable entry object used when enumerating dictionary entries.
/// </summary>
public abstract class FlyweightEntry
{
    internal FlyweightEntry()
    {
    }

    /// <summary>
    /// whether this entry's root is title-cased
    /// </summary>
    public abstract bool HasTitleCase { get; }

    /// <summary>
    /// the dictionary root
    /// </summary>
    public abstract CharsRef Root { get; }

    /// <summary>
    /// the lower-case dictionary root
    /// </summary>
    public abstract ReadOnlyMemory<char> LowerCaseRoot { get; }

    /// <summary>
    /// encoded form data for this entry
    /// </summary>
    public abstract IntsRef Forms();
}
