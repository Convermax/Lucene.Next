using System.Globalization;
using System.Text.RegularExpressions;
using Lucene.Util;
using static Lucene.Analysis.Pattern.PatternTypingFilter;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// <para>
/// Provides a filter that will analyze tokens with the analyzer from an arbitrary field type. By
/// itself this filter is not very useful. Normally it is combined with a filter that reacts to types
/// or flags.
/// </para>
/// <code>
/// &lt;fieldType name="text_taf" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="com.example.PatternTypingFilter" patternFile="patterns.txt"/&gt;
///     &lt;filter class="solr.TokenAnalyzerFilter" asType="text_en" preserveType="true"/&gt;
///     &lt;filter class="solr.TypeAsSynonymFilterFactory" prefix="__TAS__"
///               ignore="word,&amp;lt;ALPHANUM&amp;gt;,&amp;lt;NUM&amp;gt;,&amp;lt;SOUTHEAST_ASIAN&amp;gt;,&amp;lt;IDEOGRAPHIC&amp;gt;,&amp;lt;HIRAGANA&amp;gt;,&amp;lt;KATAKANA&amp;gt;,&amp;lt;HANGUL&amp;gt;,&amp;lt;EMOJI&amp;gt;"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// Note that a configuration such as above may interfere with multi-word synonyms. The patterns
/// file has the format:
/// </para>
/// <code>
/// (flags) (pattern) ::: (replacement)
/// </code>
/// <para>
/// Therefore to set the first 2 flag bits on the original token matching 401k or 401(k) and adding a
/// type of 'legal2_401_k' whenever either one is encountered one would use:
/// </para>
/// <code>
/// 3 (\d+)\(?([a-z])\)? ::: legal2_$1_$2
/// </code>
/// <para>
/// Note that the number indicating the flag bits to set must not have leading spaces and be followed
/// by a single space, and must be 0 if no flags should be set. The flags number should not contain
/// commas or a decimal point. Lines for which the first character is <c>#</c> will be ignored
/// as comments. Does not support producing a synonym textually identical to the original term.
/// </para>
/// </summary>
/// <remarks>
/// <para>@lucene.spi <c>NAME</c></para>
/// <para>Since: 8.8</para>
/// </remarks>
public class PatternTypingFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternTyping";
    private readonly string patternFile;
    private PatternTypingRule[] rules;
    /// <summary>
    /// Creates a new PatternTypingFilterFactory
    /// </summary>
    public PatternTypingFilterFactory(Dictionary<string, string> args) : base(args)
    {
        patternFile = Require(args, "patternFile");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternTypingFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        IList<PatternTypingRule> ruleList = new List<PatternTypingRule>();
        IList<string> lines = GetLines(loader, patternFile);
        // format: # regex ::: typename[_$1[_$2 ...]]    (technically _$1 does not need the '_' but it
        // usually makes sense)
        // eg: 2 (\d+\(?([a-z])\)?\(?(\d+)\)? ::: legal3_$1_$2_3
        // which yields legal3_501_c_3 for 501(c)(3) or 501c3 and sets the second lowest bit in flags
        foreach (string curr in lines)
        {
            string line = curr;
            // no leading spaces allowed
            int firstSpace = line.IndexOf(' ');
            int flagsVal = int.Parse(line.Substring(0, firstSpace), CultureInfo.InvariantCulture);
            line = line.Substring(firstSpace + 1);
            string[] split = line.SplitJava(" ::: "); // arbitrary, unlikely to occur in a useful regex easy to read
            if (split.Length != 2)
            {
                throw new Exception("The PatternTypingFilter: Always two there are, no more, no less, a pattern and a replacement (separated by ' ::: ' )");
            }

            Regex compiled = new Regex(split[0], RegexOptions.Compiled);
            ruleList.Add(new PatternTypingRule(compiled, flagsVal, split[1]));
        }

        this.rules = ruleList.ToArray();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new PatternTypingFilter(input, rules);
    }
}
