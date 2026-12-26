using System.Text;

namespace Lucene.Search.Highlight;

/// <summary>
/// Formats text with different color intensity depending on the score of the term using the span
/// tag. GradientFormatter uses a bgcolor argument to the font tag which doesn't work in Mozilla,
/// thus this class.
/// </summary>
/// <seealso cref="GradientFormatter"/>
public class SpanGradientFormatter : GradientFormatter
{
    public SpanGradientFormatter(float maxScore, string minForegroundColor, string maxForegroundColor, string minBackgroundColor, string maxBackgroundColor) : base(maxScore, minForegroundColor, maxForegroundColor, minBackgroundColor, maxBackgroundColor)
    {
    }

    public override string HighlightTerm(string originalText, TokenGroup tokenGroup)
    {
        float score = tokenGroup.TotalScore;
        if (score == 0)
        {
            return originalText;
        }

        // try to size sb correctly
        StringBuilder sb = new StringBuilder(originalText.Length + Extra);

        sb.Append("<span style=\"");
        if (highlightForeground)
        {
            sb.Append("color: ");
            sb.Append(GetForegroundColorString(score));
            sb.Append("; ");
        }

        if (highlightBackground)
        {
            sb.Append("background: ");
            sb.Append(GetBackgroundColorString(score));
            sb.Append("; ");
        }

        sb.Append("\">");
        sb.Append(originalText);
        sb.Append("</span>");
        return sb.ToString();
    }

    // guess how much extra text we'll add to the text we're highlighting to try to avoid a
    // StringBuilder resize
    private static readonly string Template = "<span style=\"background: #EEEEEE; color: #000000;\">...</span>";
    private static readonly int Extra = Template.Length;
}
