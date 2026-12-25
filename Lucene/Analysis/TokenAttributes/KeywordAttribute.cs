namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// This attribute can be used to mark a token as a keyword. Keyword aware <see cref="Lucene.Analysis.TokenStream"/>s can
/// decide to modify a token based on the return value of <c>IsKeyword()</c> if the token is
/// modified. Stemming filters for instance can use this attribute to conditionally skip a term if
/// <c>IsKeyword()</c> returns <c>true</c>.
/// </summary>
public interface IKeywordAttribute : Lucene.Util.IAttribute
{
    /// <summary>
    /// Returns <c>true</c> if the current token is a keyword, otherwise <c>false</c>
    /// </summary>
    /// <returns><c>true</c> if the current token is a keyword, otherwise <c>false</c></returns>
    /// <remarks>See <c>SetKeyword(bool)</c></remarks>
    bool IsKeyword();
    /// <summary>
    /// Marks the current token as keyword if set to <c>true</c>.
    /// </summary>
    /// <param name="isKeyword"><c>true</c> if the current token is a keyword, otherwise <c>false</c>.</param>
    /// <remarks>See <c>IsKeyword()</c></remarks>
    void SetKeyword(bool isKeyword);
}
