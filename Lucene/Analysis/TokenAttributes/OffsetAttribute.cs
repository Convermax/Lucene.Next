namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// The start and end character offset of a Token.
/// </summary>
public interface IOffsetAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// <para>
    /// Returns this Token's starting offset, the position of the first character corresponding to this
    /// token in the source text.
    /// </para>
    /// <para>
    /// Note that the difference between <c>EndOffset</c> and <c>StartOffset</c> may not
    /// be equal to termText.length(), as the term text may have been altered by a stemmer or some
    /// other filter.
    /// </para>
    /// </summary>
    /// <remarks>See <c>SetOffset(int, int)</c></remarks>
    int StartOffset { get; }
    /// <summary>
    /// Set the starting and ending offset.
    /// </summary>
    /// <exception cref="ArgumentException">If <c>startOffset</c> or <c>endOffset</c> are
    ///     negative, or if <c>startOffset</c> is greater than <c>endOffset</c></exception>
    /// <remarks>
    /// <para>See <c>StartOffset</c></para>
    /// <para>See <c>EndOffset</c></para>
    /// </remarks>
    void SetOffset(int startOffset, int endOffset);
    /// <summary>
    /// Returns this Token's ending offset, one greater than the position of the last character
    /// corresponding to this token in the source text. The length of the token in the source text is (
    /// <c>EndOffset</c> - <c>StartOffset</c>).
    /// </summary>
    /// <remarks>See <c>SetOffset(int, int)</c></remarks>
    int EndOffset { get; }
}
