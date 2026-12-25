namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// <para>
/// Determines how many positions this token spans. Very few analyzer components actually produce
/// this attribute, and indexing ignores it, but it's useful to express the graph structure naturally
/// produced by decompounding, word splitting/joining, synonym filtering, etc.
/// </para>
/// <para>
/// NOTE: this is optional, and most analyzers don't change the default value (1).
/// </para>
/// </summary>
public interface IPositionLengthAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// <para>
    /// Set the position length of this Token.
    /// </para>
    /// <para>
    /// The default value is one.
    /// </para>
    /// </summary>
    /// <param name="positionLength">how many positions this token spans.</param>
    /// <exception cref="ArgumentException">if <c>positionLength</c> is zero or negative.</exception>
    /// <remarks>See <c>GetPositionLength()</c></remarks>
    void SetPositionLength(int positionLength);
    /// <summary>
    /// Returns the position length of this Token.
    /// </summary>
    /// <remarks>See <c>SetPositionLength</c></remarks>
    int GetPositionLength();
}
