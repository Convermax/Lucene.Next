using System.Text;
using System.Text.RegularExpressions;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// <para>
/// This tokenizer uses regex pattern matching to construct distinct tokens for the input stream. It
/// takes two arguments: "pattern" and "group".
/// </para>
/// <list type="bullet">
/// <item><description>"pattern" is the regular expression.</description></item>
/// <item><description>"group" says which group to extract into tokens.</description></item>
/// </list>
/// <para>
/// group=-1 (the default) is equivalent to "split". In this case, the tokens will be equivalent
/// to the output from (without empty tokens): <c>string.Split(string)</c>
/// </para>
/// <para>
/// Using group &gt;= 0 selects the matching group as the token. For example, if you have:<br/>
/// </para>
/// <code>
///  pattern = \'([^\']+)\'
///  group = 0
///  input = aaa 'bbb' 'ccc'
/// </code>
/// <para>
/// the output will be two tokens: 'bbb' and 'ccc' (including the ' marks). With the same input but
/// using group=1, the output would be: bbb and ccc (no ' marks)
/// </para>
/// <para>
/// NOTE: This Tokenizer does not output tokens that are of zero length.
/// </para>
/// </summary>
/// <remarks>See <c>Pattern</c></remarks>
public sealed class PatternTokenizer : Tokenizer
{
    private readonly ICharTermAttribute termAtt;
    private readonly IOffsetAttribute offsetAtt;
    private readonly StringBuilder str = new StringBuilder();
    private int index;
    private readonly int group;
    private readonly Matcher matcher;
    /// <summary>
    /// creates a new PatternTokenizer returning tokens from group (-1 for split functionality)
    /// </summary>
    public PatternTokenizer(Regex pattern, int group) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, pattern, group)
    {
    }

    /// <summary>
    /// creates a new PatternTokenizer returning tokens from group (-1 for split functionality)
    /// </summary>
    public PatternTokenizer(AttributeFactory factory, Regex pattern, int group) : base(factory)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        this.group = group;
        // Use "" instead of str so don't consume chars
        // (fillBuffer) from the input on throwing IAE below:
        matcher = pattern.Matcher("");
        // confusingly group count depends ENTIRELY on the pattern but is only accessible via matcher
        if (group >= 0 && group > matcher.GroupCount())
        {
            throw new ArgumentException("invalid group specified: pattern only has: " + matcher.GroupCount() + " capturing groups");
        }
    }

    public override bool IncrementToken()
    {
        if (index >= str.Length)
            return false;
        ClearAttributes();
        if (group >= 0)
        {
            // match a specific group
            while (matcher.Find())
            {
                index = matcher.Start(group);
                int endIndex = matcher.End(group);
                if (index == endIndex)
                    continue;
                termAtt.SetEmpty().Append(str, index, endIndex);
                offsetAtt.SetOffset(CorrectOffset(index), CorrectOffset(endIndex));
                return true;
            }

            // mark exhausted
            index = int.MaxValue;
            return false;
        }
        else
        {
            // String.split() functionality
            while (matcher.Find())
            {
                if (matcher.Start() - index > 0)
                {
                    // found a non-zero-length token
                    termAtt.SetEmpty().Append(str, index, matcher.Start());
                    offsetAtt.SetOffset(CorrectOffset(index), CorrectOffset(matcher.Start()));
                    index = matcher.End();
                    return true;
                }

                index = matcher.End();
            }

            if (str.Length - index == 0)
            {
                // mark exhausted
                index = int.MaxValue;
                return false;
            }

            termAtt.SetEmpty().Append(str, index, str.Length);
            offsetAtt.SetOffset(CorrectOffset(index), CorrectOffset(str.Length));
            // mark exhausted
            index = int.MaxValue;
            return true;
        }
    }

    public override void End()
    {
        base.End();
        int ofs = CorrectOffset(str.Length);
        offsetAtt.SetOffset(ofs, ofs);
    }

    public override void Dispose()
    {
        try
        {
            base.Dispose();
        }
        finally
        {
            str.SetLength(0);
            str.TrimToSize();
            matcher.Reset("");
        }
    }

    public override void Reset()
    {
        base.Reset();
        FillBuffer(input);
        matcher.Reset(str);
        index = 0;
    }

    // TODO: we should see if we can make this tokenizer work without reading
    // the entire document into RAM, perhaps with Matcher.hitEnd/requireEnd ?
    internal readonly char[] buffer = new char[8192];
    private void FillBuffer(TextReader input)
    {
        int len;
        str.SetLength(0);
        while ((len = input.Read(buffer)) > 0)
        {
            str.Append(buffer, 0, len);
        }
    }
}
