namespace Lucene.Analysis.Core;

public sealed class SimpleAnalyzer : Analyzer
{
    /// <summary>
    /// Creates a new {@link SimpleAnalyzer}
    /// </summary>
    public SimpleAnalyzer()
    {
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer tokenizer = new LetterTokenizer();
        return new TokenStreamComponents(tokenizer, new LowerCaseFilter(tokenizer));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
