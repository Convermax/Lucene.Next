namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// A Token's lexical type. The Default value is "word".
/// </summary>
public interface ITypeAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// the default type
    /// </summary>
    public static readonly string DefaultType = "word";
    /// <summary>
    /// Gets or sets the lexical type.
    /// </summary>
    string Type { get; set; }
}
