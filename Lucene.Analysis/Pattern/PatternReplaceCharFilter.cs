using System.Text;
using System.Text.RegularExpressions;
using Lucene.Analysis.CharFilters;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// <para>
/// CharFilter that uses a regular expression for the target of replace string. The pattern match
/// will be done in each "block" in char stream.
/// </para>
/// <para>
/// ex1) source="aa  bb aa bb", pattern="(aa)\\s+(bb)" replacement="$1#$2"<br/>
/// output="aa#bb aa#bb" NOTE: If you produce a phrase that has different length to source
/// string and the field is used for highlighting for a term of the phrase, you will face a trouble.
/// </para>
/// <para>
/// ex2) source="aa123bb", pattern="(aa)\\d+(bb)" replacement="$1 $2"<br/>
/// output="aa bb"<br/>
/// and you want to search bb and highlight it, you will get<br/>
/// highlight snippet="aa1&lt;em&gt;23bb&lt;/em&gt;"
/// </para>
/// </summary>
/// <remarks>Since: Solr 1.5</remarks>
public class PatternReplaceCharFilter : BaseCharFilter
{
    private readonly Regex pattern;
    private readonly string replacement;
    private TextReader transformedInput;
    public PatternReplaceCharFilter(Regex pattern, string replacement, TextReader @in) : base(@in)
    {
        this.pattern = Objects.RequireNonNull(pattern, "pattern");
        this.replacement = Objects.RequireNonNull(replacement, "replacement");
    }

    public override int Read(char[] cbuf, int off, int len)
    {
        // Buffer all input on the first call.
        if (transformedInput == null)
        {
            Fill();
        }

        return transformedInput.Read(cbuf, off, len);
    }

    private void Fill()
    {
        StringBuilder buffered = new StringBuilder();
        char[] temp = new char[1024];
        for (int cnt = input.Read(temp); cnt > 0; cnt = input.Read(temp))
        {
            buffered.Append(temp, 0, cnt);
        }

        transformedInput = new StringReader(ProcessPattern(buffered).ToString());
    }

    public override int Read()
    {
        if (transformedInput == null)
        {
            Fill();
        }

        return transformedInput.Read();
    }

    protected override int Correct(int currentOff)
    {
        return Math.Max(0, base.Correct(currentOff));
    }

    /// <summary>
    /// Replace pattern in input and mark correction offsets.
    /// </summary>
    internal virtual string ProcessPattern(StringBuilder input)
    {
        Matcher m = pattern.Matcher(input);
        StringBuilder cumulativeOutput = new StringBuilder();
        int cumulative = 0;
        int lastMatchEnd = 0;
        while (m.Find())
        {
            int groupSize = m.End() - m.Start();
            int skippedSize = m.Start() - lastMatchEnd;
            lastMatchEnd = m.End();
            int lengthBeforeReplacement = cumulativeOutput.Length + skippedSize;
            m.AppendReplacement(cumulativeOutput, replacement);
            // Matcher doesn't tell us how many characters have been appended before the replacement.
            // So we need to calculate it. Skipped characters have been added as part of
            // appendReplacement.
            int replacementSize = cumulativeOutput.Length - lengthBeforeReplacement;
            if (groupSize != replacementSize)
            {
                if (replacementSize < groupSize)
                {
                    // The replacement is smaller.
                    // Add the 'backskip' to the next index after the replacement (this is possibly
                    // after the end of string, but it's fine -- it just means the last character
                    // of the replaced block doesn't reach the end of the original string.
                    cumulative += groupSize - replacementSize;
                    int atIndex = lengthBeforeReplacement + replacementSize;
                    // System.err.println(atIndex + "!" + cumulative);
                    AddOffCorrectMap(atIndex, cumulative);
                }
                else
                {
                    // The replacement is larger. Every new index needs to point to the last
                    // element of the original group (if any).
                    for (int i = groupSize; i < replacementSize; i++)
                    {
                        AddOffCorrectMap(lengthBeforeReplacement + i, --cumulative); // System.err.println((lengthBeforeReplacement + i) + " " + cumulative);
                    }
                }
            }
        }

        // Append the remaining output, no further changes to indices.
        m.AppendTail(cumulativeOutput);
        return cumulativeOutput.ToString();
    }
}
