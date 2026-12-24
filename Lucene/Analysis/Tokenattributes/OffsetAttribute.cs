namespace Lucene.Analysis.Tokenattributes;

public interface OffsetAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Returns this Token's starting offset, the position of the first character corresponding to this
    /// token in the source text.
    ///
    /// <p>Note that the difference between {@link #endOffset()} and <code>startOffset()</code> may not
    /// be equal to termText.length(), as the term text may have been altered by a stemmer or some
    /// other filter.
    /// </summary>
    /// <remarks>@see#setOffset(int, int)</remarks>
    int StartOffset();
    /// <summary>
    /// Set the starting and ending offset.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">If <code>startOffset</code> or <code>endOffset</code> are
    ///     negative, or if <code>startOffset</code> is greater than <code>endOffset</code></exception>
    /// <remarks>
    /// @see#startOffset()
    /// @see#endOffset()
    /// </remarks>
    void SetOffset(int startOffset, int endOffset);
    /// <summary>
    /// Returns this Token's ending offset, one greater than the position of the last character
    /// corresponding to this token in the source text. The length of the token in the source text is (
    /// <code>endOffset()</code> - {@link #startOffset()}).
    /// </summary>
    /// <remarks>@see#setOffset(int, int)</remarks>
    int EndOffset();
}
