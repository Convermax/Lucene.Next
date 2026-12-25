using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// A TokenFilter that only keeps tokens with text contained in the required words. This filter
/// behaves like the inverse of StopFilter.
/// </summary>
/// <remarks>Since: solr 1.3</remarks>
public sealed class KeepWordFilter : FilteringTokenFilter
{
    private readonly CharArraySet words;
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// <para>
    /// Create a new <see cref="Lucene.Analysis.Miscellaneous.KeepWordFilter"/>.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The words set passed to this constructor will be directly used by this filter
    /// and should not be modified.
    /// </para>
    /// </summary>
    /// <param name="in">the <see cref="Lucene.Analysis.TokenStream"/> to consume</param>
    /// <param name="words">the words to keep</param>
    public KeepWordFilter(TokenStream @in, CharArraySet words) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.words = Objects.RequireNonNull(words, "words");
    }

    protected override bool Accept()
    {
        return words.Contains(termAtt.Buffer, 0, termAtt.Length);
    }
}
