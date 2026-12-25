using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.En;

/// <summary>
/// <para>
/// Transforms the token stream as per the Porter stemming algorithm. Note: the input to the stemming
/// filter must already be in lower case, so you will need to use LowerCaseFilter or
/// LowerCaseTokenizer farther down the Tokenizer chain in order for this to work properly!
/// </para>
/// <para>
/// To use this filter with other analyzers, you'll want to write an Analyzer class that sets up
/// the TokenStream chain as you want it. To use this with LowerCaseTokenizer, for example, you'd
/// write an analyzer like this: <br/>
/// </para>
/// <code>
/// class MyAnalyzer extends Analyzer {
///   @Override
///   protected TokenStreamComponents createComponents(String fieldName) {
///     Tokenizer source = new LowerCaseTokenizer(version, reader);
///     return new TokenStreamComponents(source, new PorterStemFilter(source));
///   }
/// }
/// </code>
/// <para>
/// Note: This filter is aware of the <see cref="IKeywordAttribute"/>. To prevent certain terms from
/// being passed to the stemmer <c>KeywordAttribute.IsKeyword()</c> should be set to <c>true</c> in a previous <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// <para>
/// Note: For including the original term as well as the stemmed version, see <c>Lucene.Analysis.Miscellaneous.KeywordRepeatFilterFactory</c>
/// </para>
/// </summary>
public sealed class PorterStemFilter : TokenFilter
{
    private readonly PorterStemmer stemmer = new PorterStemmer();
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAttr;
    public PorterStemFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        if ((!keywordAttr.IsKeyword()) && stemmer.Stem(termAtt.Buffer, 0, termAtt.Length))
            termAtt.CopyBuffer(stemmer.GetResultBuffer(), 0, stemmer.GetResultLength());
        return true;
    }
}
