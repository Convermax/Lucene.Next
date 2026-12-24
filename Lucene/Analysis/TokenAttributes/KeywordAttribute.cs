namespace Lucene.Analysis.TokenAttributes;

public interface KeywordAttribute : Lucene.Util.Attribute
{
    /// <summary>
    /// Returns <code>true</code> if the current token is a keyword, otherwise <code>false</code>
    /// </summary>
    /// <returns><code>true</code> if the current token is a keyword, otherwise <code>false</code></returns>
    /// <remarks>@see#setKeyword(boolean)</remarks>
    bool IsKeyword();
    /// <summary>
    /// Marks the current token as keyword if set to <code>true</code>.
    /// </summary>
    /// <param name = "isKeyword"><code>true</code> if the current token is a keyword, otherwise <code>false
    ///     </code>.</param>
    /// <remarks>@see#isKeyword()</remarks>
    void SetKeyword(bool isKeyword);
}
