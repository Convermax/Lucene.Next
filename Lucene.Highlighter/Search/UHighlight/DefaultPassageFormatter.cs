using System.Text;

namespace Lucene.Search.UHighlight;

/// <summary>
/// <para>
/// Creates a formatted snippet from the top passages.
/// </para>
/// <para>
/// The default implementation marks the query terms as bold, and places ellipses between
/// unconnected passages.
/// </para>
/// </summary>
public class DefaultPassageFormatter : PassageFormatter
{
    /// <summary>
    /// text that will appear before highlighted terms
    /// </summary>
    protected readonly string preTag;

    /// <summary>
    /// text that will appear after highlighted terms
    /// </summary>
    protected readonly string postTag;

    /// <summary>
    /// text that will appear between two unconnected passages
    /// </summary>
    protected readonly string ellipsis;

    /// <summary>
    /// true if we should escape for html
    /// </summary>
    protected readonly bool escape;

    /// <summary>
    /// Creates a new DefaultPassageFormatter with the default tags.
    /// </summary>
    public DefaultPassageFormatter() : this("<b>", "</b>", "... ", false)
    {
    }

    /// <summary>
    /// Creates a new DefaultPassageFormatter with custom tags.
    /// </summary>
    /// <param name="preTag">text which should appear before a highlighted term.</param>
    /// <param name="postTag">text which should appear after a highlighted term.</param>
    /// <param name="ellipsis">text which should be used to connect two unconnected passages.</param>
    /// <param name="escape">true if text should be html-escaped</param>
    public DefaultPassageFormatter(string preTag, string postTag, string ellipsis, bool escape)
    {
        if (preTag == null || postTag == null || ellipsis == null)
        {
            throw new NullReferenceException();
        }

        this.preTag = preTag;
        this.postTag = postTag;
        this.ellipsis = ellipsis;
        this.escape = escape;
    }

    public override string Format(Passage[] passages, string content)
    {
        StringBuilder sb = new StringBuilder();
        int pos = 0;
        foreach (Passage passage in passages)
        {
            // don't add ellipsis if its the first one, or if its connected.
            if (!sb.IsEmpty() && passage.StartOffset != pos)
            {
                sb.Append(ellipsis);
            }

            pos = passage.StartOffset;
            for (int i = 0; i < passage.NumMatches; i++)
            {
                int start = passage.MatchStarts[i];
                if (Asserts.Enabled && !(start >= pos && start < passage.EndOffset))
                    throw new InvalidOperationException("start>=pos&&start<passage.EndOffset");
                // append content before this start
                Append(sb, content, pos, start);

                int end = passage.MatchEnds[i];
                if (Asserts.Enabled && !(end > start))
                    throw new InvalidOperationException("end>start");
                // It's possible to have overlapping terms.
                //   Look ahead to expand 'end' past all overlapping.
                //   Only take new end if it is larger than current end.
                while (i + 1 < passage.NumMatches && passage.MatchStarts[i + 1] < end)
                {
                    end = Math.Max(end, passage.MatchEnds[++i]);
                }

                end = Math.Min(end, passage.EndOffset); // in case match straddles past passage

                sb.Append(preTag);
                Append(sb, content, start, end);
                sb.Append(postTag);

                pos = end;
            }
            // its possible a "term" from the analyzer could span a sentence boundary.
            Append(sb, content, pos, Math.Max(pos, passage.EndOffset));
            pos = passage.EndOffset;
        }

        return sb.ToString();
    }

    /// <summary>
    /// Appends original text to the response.
    /// </summary>
    /// <param name="dest">resulting text, possibly transformed or encoded</param>
    /// <param name="content">original text content</param>
    /// <param name="start">index of the first character in content</param>
    /// <param name="end">index of the character following the last character in content</param>
    protected virtual void Append(StringBuilder dest, string content, int start, int end)
    {
        if (escape)
        {
            // note: these are the rules from owasp.org
            for (int i = start; i < end; i++)
            {
                char ch = content.CharAt(i);
                switch (ch)
                {
                    case '&':
                        dest.Append("&amp;");
                        break;
                    case '<':
                        dest.Append("&lt;");
                        break;
                    case '>':
                        dest.Append("&gt;");
                        break;
                    case '"':
                        dest.Append("&quot;");
                        break;
                    case '\'':
                        dest.Append("&#x27;");
                        break;
                    case '/':
                        dest.Append("&#x2F;");
                        break;
                    default:
                        dest.Append(ch);
                        break;
                }
            }
        }
        else
        {
            dest.AppendFromTo(content, start, end);
        }
    }
}
