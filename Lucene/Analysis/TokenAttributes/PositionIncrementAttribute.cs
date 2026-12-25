namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// <para>
/// Determines the position of this token relative to the previous Token in a TokenStream, used in
/// phrase searching.
/// </para>
/// <para>
/// The default value is one.
/// </para>
/// <para>
/// Some common uses for this are:
/// </para>
/// <list type="bullet">
/// <item><description>Set it to zero to put multiple terms in the same position. This is useful if, e.g., a word
///       has multiple stems. Searches for phrases including either stem will match. In this case,
///       all but the first stem's increment should be set to zero: the increment of the first
///       instance should be one. Repeating a token with an increment of zero can also be used to
///       boost the scores of matches on that token.</description></item>
/// <item><description>Set it to values greater than one to inhibit exact phrase matches. If, for example, one
///       does not want phrases to match across removed stop words, then one could build a stop word
///       filter that removes stop words and also sets the increment to the number of stop words
///       removed before each non-stop word. Then exact phrase queries will only match when the terms
///       occur with no intervening stop words.</description></item>
/// </list>
/// </summary>
/// <remarks>See <c>Lucene.Index.PostingsEnum</c></remarks>
public interface IPositionIncrementAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// Set the position increment. The default value is one.
    /// </summary>
    /// <param name="positionIncrement">the distance from the prior term</param>
    /// <exception cref="ArgumentException">if <c>positionIncrement</c> is negative.</exception>
    /// <remarks>See <c>GetPositionIncrement()</c></remarks>
    void SetPositionIncrement(int positionIncrement);
    /// <summary>
    /// Returns the position increment of this Token.
    /// </summary>
    /// <remarks>See <c>SetPositionIncrement(int)</c></remarks>
    int GetPositionIncrement();
}
