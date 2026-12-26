namespace Lucene.Analysis.Hunspell;

/// <summary>
/// An oracle for quickly checking that a specific part of a word can never be a valid word. This
/// allows speeding up the "Modification" part of <see cref="Suggester"/> by avoiding expensive checks on
/// impossible words. Implementations may use character case, n-grams or whatever they like.
/// </summary>
/// <seealso cref="NGramFragmentChecker"/>
public interface IFragmentChecker
{
    public static FragmentChecker EverythingPossible = (word, start, end) => false;
    /// <summary>
    /// <para>
    /// Check if the given word range intersects any fragment which is impossible in the current
    /// language. For example, if the word is "aaax", and there are no "aaa" combinations in words
    /// accepted by the spellchecker (but "aax" is valid), then <c>true</c> can be returned for all
    /// ranges in <c>0..3</c>, but not for <c>3..4</c>.
    /// </para>
    /// <para>
    /// The implementation must be monotonic: if some range is considered impossible, larger ranges
    /// encompassing it should also produce <c>true</c>.
    /// </para>
    /// </summary>
    /// <param name="word">the whole word being checked for impossible substrings</param>
    /// <param name="start">the start of the range in question, inclusive</param>
    /// <param name="end">the end of the range in question, inclusive, not smaller than <c>start</c></param>
    public delegate bool FragmentChecker(ReadOnlySpan<char> word, int start, int end);
}
