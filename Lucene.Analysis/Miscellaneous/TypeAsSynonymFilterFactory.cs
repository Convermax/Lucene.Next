namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <see cref="TypeAsSynonymFilter"/>.
/// </para>
/// <para>
/// In Solr this might be used as such
/// </para>
/// <code>
/// &lt;fieldType name="text_type_as_synonym" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.UAX29URLEmailTokenizerFactory"/&gt;
///     &lt;filter class="solr.TypeAsSynonymFilterFactory" prefix="_type_" synFlagsMask="5" ignore="foo,bar"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// If the optional <c>prefix</c> parameter is used, the specified value will be prepended to the
/// type, e.g. with prefix="_type_", for a token "example.com" with type "&lt;URL&gt;", the emitted
/// synonym will have text "_type_&lt;URL&gt;". If the optional synFlagsMask is used then the flags
/// on the synonym will be set to <c>synFlagsMask &amp; tokenFlags</c>. The example above
/// transfers only the lowest and third lowest bits. If no mask is set then all flags are
/// transferred. The ignore parameter can be used to avoid creating synonyms for some types.
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 7.3.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class TypeAsSynonymFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "typeAsSynonym";
    private readonly string prefix;
    private readonly HashSet<string> ignore;
    private readonly int synFlagMask;
    public TypeAsSynonymFilterFactory(Dictionary<string, string> args) : base(args)
    {
        // default value is null
        prefix = Get(args, "prefix");
        ignore = GetSet(args, "ignore");
        synFlagMask = GetInt(args, "synFlagsMask", ~0);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TypeAsSynonymFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new TypeAsSynonymFilter(input, prefix, ignore, synFlagMask);
    }
}
