using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for a <see cref="ProtectedTermFilter"/>
/// </para>
/// <para>
/// CustomAnalyzer example:
/// </para>
/// <code>
/// Analyzer ana = CustomAnalyzer.builder()
///   .withTokenizer("standard")
///   .when("protectedterm", "ignoreCase", "true", "protected", "protectedTerms.txt")
///     .addTokenFilter("truncate", "truncateAfterChars", "4")
///     .addTokenFilter("lowercase")
///   .endwhen()
///   .build();
/// </code>
/// <para>
/// Solr example, in which conditional filters are specified via the <c>wrappedFilters</c>
/// parameter - a comma-separated list of case-insensitive TokenFilter SPI names - and conditional
/// filter args are specified via <c>filterName.argName</c> parameters:
/// </para>
/// <code>
/// &lt;fieldType name="reverse_lower_with_exceptions" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.ProtectedTermFilterFactory" ignoreCase="true" protected="protectedTerms.txt"
///             wrappedFilters="truncate,lowercase" truncate.truncateAfterChars="4" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// When using the <c>wrappedFilters</c> parameter, each filter name must be unique, so if
/// you need to specify the same filter more than once, you must add case-insensitive unique '-id'
/// suffixes (note that the '-id' suffix is stripped prior to SPI lookup), e.g.:
/// </para>
/// <code>
/// &lt;fieldType name="double_synonym_with_exceptions" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.ProtectedTermFilterFactory" ignoreCase="true" protected="protectedTerms.txt"
///             wrappedFilters="synonymgraph-A,synonymgraph-B"
///             synonymgraph-A.synonyms="synonyms-1.txt"
///             synonymgraph-B.synonyms="synonyms-2.txt"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// See related <c>Lucene.Analysis.Custom.CustomAnalyzer.Builder.WhenTerm(Predicate)</c>
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 7.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ProtectedTermFilterFactory : ConditionalTokenFilterFactory
{
    public new static readonly string NAME = "protectedTerm";
    public static readonly string PROTECTED_TERMS = "protected";
    public static readonly char FILTER_ARG_SEPARATOR = '.';
    public static readonly char FILTER_NAME_ID_SEPARATOR = '-';
    private readonly string termFiles;
    private readonly bool ignoreCase;
    private readonly string wrappedFilters;
    private CharArraySet protectedTerms;
    public ProtectedTermFilterFactory(Dictionary<string, string> args) : base(args)
    {
        termFiles = Require(args, PROTECTED_TERMS);
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        wrappedFilters = Get(args, "wrappedFilters");
        if (wrappedFilters != null)
        {
            HandleWrappedFilterArgs(args);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ProtectedTermFilterFactory()
    {
        throw DefaultCtorException();
    }

    private void HandleWrappedFilterArgs(Dictionary<string, string> args)
    {
        LinkedHashMap<string, Dictionary<string, string>> wrappedFilterArgs = new LinkedHashMap<string, Dictionary<string, string>>();
        SplitAt(',', wrappedFilters).ForEach((filterName) =>
        {
            // Format: SPIname[-id]
            // Treat case-insensitively
            filterName = filterName.Trim().ToLowerCase(Locale.ROOT);
            if (wrappedFilterArgs.ContainsKey(filterName))
            {
                throw new ArgumentException("wrappedFilters contains duplicate '" + filterName + "'. Add unique '-id' suffixes (stripped prior to SPI lookup).");
            }

            wrappedFilterArgs.Put(filterName, new Dictionary<string, string>());
        });
        var toRemove = new List<string>();
        for (IEnumerator<KeyValuePair<string, string>> iterator = args.EntrySet().GetEnumerator(); iterator.MoveNext();)
        {
            KeyValuePair<string, string> entry = iterator.Current;
            string filterArgKey = entry.GetKey();
            string argValue = entry.GetValue();
            IList<string> splitKey = SplitAt(FILTER_ARG_SEPARATOR, filterArgKey); // Format: filterName.argKey
            if (splitKey.Count == 2)
            {
                // Skip if no slash
                string filterName = splitKey[0].ToLowerCase(Locale.ROOT);
                if (wrappedFilterArgs.ContainsKey(filterName))
                {
                    // Skip if not in "wrappedFilter" arg
                    Dictionary<string, string> filterArgs = wrappedFilterArgs.ComputeIfAbsent(filterName, (_) => new Dictionary<string, string>());
                    string argKey = splitKey[1];
                    filterArgs.Put(argKey, argValue); // argKey is guaranteed unique, don't need to check for duplicates
                    toRemove.Add(entry.Key);
                    //iterator.Remove();
                }
            }
        }
        foreach (var item in toRemove)
        {
            args.Remove(item);
        }

        if (args.IsEmpty())
        {
            PopulateInnerFilters(wrappedFilterArgs);
        }
    }

    private void PopulateInnerFilters(LinkedHashMap<string, Dictionary<string, string>> wrappedFilterArgs)
    {
        IList<TokenFilterFactory> innerFilters = new List<TokenFilterFactory>();
        wrappedFilterArgs.ForEach((filterName, filterArgs) =>
        {
            // Format: SPIname[-id]
            int idSuffixPos = filterName.IndexOf(FILTER_NAME_ID_SEPARATOR);
            if (idSuffixPos != -1)
            {
                // Strip '-id' suffix, if any, prior to SPI lookup
                filterName = filterName.Substring(0, idSuffixPos);
            }

            innerFilters.Add(TokenFilterFactory.ForName(filterName, filterArgs));
        });
        SetInnerFilters(innerFilters);
    }

    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }

    public virtual CharArraySet GetProtectedTerms()
    {
        return protectedTerms;
    }

    protected override ConditionalTokenFilter Create(TokenStream input, Func<TokenStream, TokenStream> inner)
    {
        return new ProtectedTermFilter(protectedTerms, input, inner);
    }

    protected override void DoInform(IResourceLoader loader)
    {
        protectedTerms = GetWordSet(loader, termFiles, ignoreCase);
    }
}
