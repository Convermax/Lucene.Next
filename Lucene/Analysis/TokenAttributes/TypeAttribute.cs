namespace Lucene.Analysis.TokenAttributes;

public interface TypeAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// the default type
    /// </summary>
    public static readonly string DEFAULT_TYPE = "word";
    /// <summary>
    /// Returns this Token's lexical type. Defaults to "word".
    /// </summary>
    /// <remarks>@see#setType(String)</remarks>
    string Type();
    /// <summary>
    /// Set the lexical type.
    /// </summary>
    /// <remarks>@see#type()</remarks>
    void SetType(string type);
}
