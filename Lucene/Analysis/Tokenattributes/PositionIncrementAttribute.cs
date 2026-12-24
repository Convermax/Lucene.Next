namespace Lucene.Analysis.Tokenattributes;

public interface PositionIncrementAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Set the position increment. The default value is one.
    /// </summary>
    /// <param name = "positionIncrement">the distance from the prior term</param>
    /// <exception cref = "IllegalArgumentException">if <code>positionIncrement</code> is negative.</exception>
    /// <remarks>@see#getPositionIncrement()</remarks>
    void SetPositionIncrement(int positionIncrement);
    /// <summary>
    /// Returns the position increment of this Token.
    /// </summary>
    /// <remarks>@see#setPositionIncrement(int)</remarks>
    int GetPositionIncrement();
}
