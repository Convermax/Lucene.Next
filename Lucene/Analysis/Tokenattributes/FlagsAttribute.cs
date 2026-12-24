namespace Lucene.Analysis.Tokenattributes;

public interface FlagsAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Get the bitset for any bits that have been set.
    /// </summary>
    /// <returns>The bits</returns>
    /// <remarks>@see#getFlags()</remarks>
    int GetFlags();
    /// <summary>
    /// Set the flags to a new bitset.
    /// </summary>
    /// <remarks>@see#getFlags()</remarks>
    void SetFlags(int flags);
}
