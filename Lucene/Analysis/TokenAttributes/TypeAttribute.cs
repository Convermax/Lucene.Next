namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// A Token's lexical type. The Default value is "word".
/// </summary>
public interface ITypeAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// the default type
    /// </summary>
    public static readonly string DEFAULT_TYPE = "word";
    /// <summary>
    /// Returns this Token's lexical type. Defaults to "word".
    /// </summary>
    /// <remarks>See <c>SetType(string)</c></remarks>
    string Type();
    /// <summary>
    /// Set the lexical type.
    /// </summary>
    /// <remarks>See <c>Type()</c></remarks>
    void SetType(string type);
}
