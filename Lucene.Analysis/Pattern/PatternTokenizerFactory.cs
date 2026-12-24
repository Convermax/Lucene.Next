using System.Text.RegularExpressions;
using Lucene.Util;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// <para>
/// Factory for <see cref="PatternTokenizer"/>. This tokenizer uses regex pattern matching to construct
/// distinct tokens for the input stream. It takes two arguments: "pattern" and "group". <br/>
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
/// <code>
/// &lt;fieldType name="text_ptn" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.PatternTokenizerFactory" pattern="\'([^\']+)\'" group="1"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: solr1.2</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="PatternTokenizer"/>
public class PatternTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "pattern";
    public static readonly string PATTERN = "pattern";
    public static readonly string GROUP = "group";
    protected readonly Regex pattern;
    protected readonly int group;
    /// <summary>
    /// Creates a new PatternTokenizerFactory
    /// </summary>
    public PatternTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, PATTERN);
        group = GetInt(args, GROUP, -1);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Split the input using configured pattern
    /// </summary>
    public override PatternTokenizer Create(AttributeFactory factory)
    {
        return new PatternTokenizer(factory, pattern, group);
    }
}
