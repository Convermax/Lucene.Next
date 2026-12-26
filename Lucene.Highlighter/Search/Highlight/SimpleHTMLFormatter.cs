using System.Text;

namespace Lucene.Search.Highlight;

/// <summary>
/// Simple <see cref="IFormatter"/> implementation to highlight terms with a pre and post tag.
/// </summary>
public class SimpleHTMLFormatter : IFormatter
{
    private static readonly string DefaultPreTag = "<B>";
    private static readonly string DefaultPostTag = "</B>";

    private string preTag;
    private string postTag;

    public SimpleHTMLFormatter(string preTag, string postTag)
    {
        this.preTag = preTag;
        this.postTag = postTag;
    }

    /// <summary>
    /// Default constructor uses HTML: &lt;B&gt; tags to markup terms.
    /// </summary>
    public SimpleHTMLFormatter() : this(DefaultPreTag, DefaultPostTag)
    {
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Formatter#highlightTerm(java.lang.String, org.apache.lucene.search.highlight.TokenGroup)
    */
    public virtual string HighlightTerm(string originalText, TokenGroup tokenGroup)
    {
        if (tokenGroup.TotalScore <= 0)
        {
            return originalText;
        }

        // Allocate StringBuilder with the right number of characters from the
        // beginning, to avoid char[] allocations in the middle of appends.
        StringBuilder returnBuffer = new StringBuilder(preTag.Length + originalText.Length + postTag.Length);
        returnBuffer.Append(preTag);
        returnBuffer.Append(originalText);
        returnBuffer.Append(postTag);
        return returnBuffer.ToString();
    }
}
