using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// <para>
/// Factory for <see cref="SimplePatternSplitTokenizer"/>, for producing tokens by splitting according to
/// the provided regexp.
/// </para>
/// <para>
/// This tokenizer uses Lucene <see cref="RegExp"/> pattern matching to construct distinct tokens for
/// the input stream. The syntax is more limited than <see cref="PatternTokenizer"/>, but the tokenization
/// is quite a bit faster. It takes one argument: <br/>
/// </para>
/// <list type="bullet">
/// <item><description>"pattern" (required) is the regular expression, according to the syntax described at <see cref="RegExp"/></description></item>
/// </list>
/// <para>
/// The pattern matches the characters that should split tokens, like <c>String.split</c>, and
/// the matching is greedy such that the longest token separator matching at a given point is
/// matched. Empty tokens are never created.
/// </para>
/// <para>
/// For example, to match tokens delimited by simple whitespace characters:
/// </para>
/// <code>
/// &lt;fieldType name="text_ptn" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.SimplePatternSplitTokenizerFactory" pattern="[ \t\r\n]+"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>Since: 6.5.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="SimplePatternSplitTokenizer"/>
public class SimplePatternSplitTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "simplePatternSplit";
    public static readonly string PATTERN = "pattern";
    private readonly Automaton automaton;
    /// <summary>
    /// Creates a new SimpleSplitPatternTokenizerFactory
    /// </summary>
    public SimplePatternSplitTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        automaton = new RegExp(Require(args, PATTERN)).ToAutomaton();
        if (args.IsEmpty() == false)
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SimplePatternSplitTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override SimplePatternSplitTokenizer Create(AttributeFactory factory)
    {
        return new SimplePatternSplitTokenizer(factory, automaton);
    }
}
