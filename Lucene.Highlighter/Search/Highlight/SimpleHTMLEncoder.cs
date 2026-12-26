using System.Text;

namespace Lucene.Search.Highlight;

/// <summary>
/// Simple <see cref="IEncoder"/> implementation to escape text for HTML output
/// </summary>
public class SimpleHTMLEncoder : IEncoder
{
    public SimpleHTMLEncoder()
    {
    }

    public virtual string EncodeText(string originalText)
    {
        return HtmlEncode(originalText);
    }

    /// <summary>
    /// Encode string into HTML
    /// </summary>
    public static string HtmlEncode(string plainText)
    {
        if (plainText == null || plainText.Length == 0)
        {
            return "";
        }

        StringBuilder result = new StringBuilder(plainText.Length);

        for (int index = 0; index < plainText.Length; index++)
        {
            char ch = plainText.CharAt(index);

            switch (ch)
            {
                case '"':
                    result.Append("&quot;");
                    break;
                case '&':
                    result.Append("&amp;");
                    break;
                case '<':
                    result.Append("&lt;");
                    break;
                case '>':
                    result.Append("&gt;");
                    break;
                case '\'':
                    result.Append("&#x27;");
                    break;
                case '/':
                    result.Append("&#x2F;");
                    break;
                default:
                    result.Append(ch);
                    break;
            }
        }

        return result.ToString();
    }
}
