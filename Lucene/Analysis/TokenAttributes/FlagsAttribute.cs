namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// <para>
/// This attribute can be used to pass different flags down the <see cref="Lucene.Analysis.Tokenizer"/> chain, e.g. from
/// one TokenFilter to another one.
/// </para>
/// <para>
/// This is completely distinct from <see cref="ITypeAttribute"/>, although they do share similar
/// purposes. The flags can be used to encode information about the token for use by other <c>Lucene.Analysis.TokenFilter</c>s.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IFlagsAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// Get the bitset for any bits that have been set.
    /// </summary>
    /// <returns>The bits</returns>
    /// <remarks>See <c>GetFlags()</c></remarks>
    int GetFlags();
    /// <summary>
    /// Set the flags to a new bitset.
    /// </summary>
    /// <remarks>See <c>GetFlags()</c></remarks>
    void SetFlags(int flags);
}
