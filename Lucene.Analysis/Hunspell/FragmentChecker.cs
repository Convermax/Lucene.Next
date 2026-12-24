using J2N.Text;

namespace Lucene.Analysis.Hunspell;

public interface FragmentChecker
{
    public static FragmentChecker EVERYTHING_POSSIBLE = ((word, start, end) => false);
    /// <summary>
    /// Check if the given word range intersects any fragment which is impossible in the current
    /// language. For example, if the word is "aaax", and there are no "aaa" combinations in words
    /// accepted by the spellchecker (but "aax" is valid), then {@code true} can be returned for all
    /// ranges in {@code 0..3}, but not for {@code 3..4}.
    ///
    /// <p>The implementation must be monotonic: if some range is considered impossible, larger ranges
    /// encompassing it should also produce {@code true}.
    /// </summary>
    /// <param name = "word">the whole word being checked for impossible substrings</param>
    /// <param name = "start">the start of the range in question, inclusive</param>
    /// <param name = "end">the end of the range in question, inclusive, not smaller than {@code start}</param>
    public delegate bool FragmentChecker(ICharSequence word, int start, int end);
}
