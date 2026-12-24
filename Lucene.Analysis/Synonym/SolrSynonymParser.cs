using System.Text;
using Lucene.Util;

namespace Lucene.Analysis.Synonym;

/// <summary>
/// Parser for the Solr synonyms format.
///
/// <list type="number">
/// <item><description>Blank lines and lines starting with '#' are comments.</description></item>
/// <item><description>Explicit mappings match any token sequence on the LHS of "=&gt;" and replace with all
///       alternatives on the RHS. These types of mappings ignore the expand parameter in the
///       constructor. Example:
///       &lt;blockquote&gt;
///       i-pod, i pod =&gt; ipod
///       &lt;/blockquote&gt;</description></item>
/// <item><description>Equivalent synonyms may be separated with commas and give no explicit mapping. In this case
///       the mapping behavior will be taken from the expand parameter in the constructor. This
///       allows the same synonym file to be used in different synonym handling strategies. Example:
///       &lt;blockquote&gt;
///       ipod, i-pod, i pod
///       &lt;/blockquote&gt;</description></item>
/// <item><description>Multiple synonym mapping entries are merged. Example:
///       &lt;blockquote&gt;
///       foo =&gt; foo bar<br/>
///       foo =&gt; baz<br/>
///       <br/>
///       is equivalent to<br/>
///       <br/>
///       foo =&gt; foo bar, baz
///       &lt;/blockquote&gt;</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SolrSynonymParser : SynonymMap.Parser
{
    private readonly bool expand;
    public SolrSynonymParser(bool dedup, bool expand, Analyzer analyzer) : base(dedup, analyzer)
    {
        this.expand = expand;
    }

    public override void Parse(TextReader @in)
    {
        LineNumberReader br = new LineNumberReader(@in);
        try
        {
            AddInternal(br);
        }
        catch (ArgumentException e)
        {
            ParseException ex = new ParseException("Invalid synonym rule at line " + br.GetLineNumber(), 0);
            ex.InitCause(e);
            throw ex;
        }
        finally
        {
            br.Dispose();
        }
    }

    private void AddInternal(TextReader @in)
    {
        string line = null;
        while ((line = @in.ReadLine()) != null)
        {
            if (line.Length == 0 || line.CharAt(0) == '#')
            {
                // ignore empty lines and comments
                continue;
            }

            // TODO: we could process this more efficiently.
            string[] sides = Split(line, "=>");
            if (sides.Length > 1)
            {
                // explicit mapping
                if (sides.Length != 2)
                {
                    throw new ArgumentException("more than one explicit mapping specified on the same line");
                }

                string[] inputStrings = Split(sides[0], ",");
                CharsRef[] inputs = new CharsRef[inputStrings.Length];
                for (int i = 0; i < inputs.Length; i++)
                {
                    inputs[i] = Analyze(Unescape(inputStrings[i]).Trim(), new CharsRefBuilder());
                }

                string[] outputStrings = Split(sides[1], ",");
                CharsRef[] outputs = new CharsRef[outputStrings.Length];
                for (int i = 0; i < outputs.Length; i++)
                {
                    outputs[i] = Analyze(Unescape(outputStrings[i]).Trim(), new CharsRefBuilder());
                }

                // these mappings are explicit and never preserve original
                for (int i = 0; i < inputs.Length; i++)
                {
                    for (int j = 0; j < outputs.Length; j++)
                    {
                        Add(inputs[i], outputs[j], false);
                    }
                }
            }
            else
            {
                string[] inputStrings = Split(line, ",");
                CharsRef[] inputs = new CharsRef[inputStrings.Length];
                for (int i = 0; i < inputs.Length; i++)
                {
                    inputs[i] = Analyze(Unescape(inputStrings[i]).Trim(), new CharsRefBuilder());
                }

                if (expand)
                {
                    // all pairs
                    for (int i = 0; i < inputs.Length; i++)
                    {
                        for (int j = 0; j < inputs.Length; j++)
                        {
                            if (i != j)
                            {
                                Add(inputs[i], inputs[j], true);
                            }
                        }
                    }
                }
                else
                {
                    // all subsequent inputs map to first one; we also add inputs[0] here
                    // so that we "effectively" (because we remove the original input and
                    // add back a synonym with the same text) change that token's type to
                    // SYNONYM (matching legacy behavior):
                    for (int i = 0; i < inputs.Length; i++)
                    {
                        Add(inputs[i], inputs[0], false);
                    }
                }
            }
        }
    }

    private static string[] Split(string s, string separator)
    {
        List<string> list = new List<string>(2);
        StringBuilder sb = new StringBuilder();
        int pos = 0, end = s.Length;
        while (pos < end)
        {
            if (s.AsSpan().Slice(pos).StartsWith(separator))
            {
                if (sb.Length > 0)
                {
                    list.Add(sb.ToString());
                    sb = new StringBuilder();
                }

                pos += separator.Length;
                continue;
            }

            char ch = s.CharAt(pos++);
            if (ch == '\\')
            {
                sb.Append(ch);
                // ERROR, or let it go?
                if (pos >= end)
                    break;
                ch = s.CharAt(pos++);
            }

            sb.Append(ch);
        }

        if (sb.Length > 0)
        {
            list.Add(sb.ToString());
        }

        return list.ToArray();
    }

    private string Unescape(string s)
    {
        if (s.IndexOf('\\') >= 0)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s.CharAt(i);
                if (ch == '\\' && i < s.Length - 1)
                {
                    sb.Append(s.CharAt(++i));
                }
                else
                {
                    sb.Append(ch);
                }
            }

            return sb.ToString();
        }

        return s;
    }
}
