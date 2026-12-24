namespace Lucene.Analysis.TokenAttributes;

public interface PositionLengthAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Set the position length of this Token.
    ///
    /// <p>The default value is one.
    /// </summary>
    /// <param name = "positionLength">how many positions this token spans.</param>
    /// <exception cref = "IllegalArgumentException">if <code>positionLength</code> is zero or negative.</exception>
    /// <remarks>@see#getPositionLength()</remarks>
    void SetPositionLength(int positionLength);
    /// <summary>
    /// Returns the position length of this Token.
    /// </summary>
    /// <remarks>@see#setPositionLength</remarks>
    int GetPositionLength();
}
