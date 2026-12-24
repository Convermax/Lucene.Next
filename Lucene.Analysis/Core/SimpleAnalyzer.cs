namespace Lucene.Analysis.Core;

/// <summary>
/// An <see cref="Lucene.Analysis.Analyzer"/> that filters <see cref="LetterTokenizer"/> with <see cref="LowerCaseFilter"/>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class SimpleAnalyzer : Analyzer
{
    /// <summary>
    /// Creates a new <see cref="SimpleAnalyzer"/>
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
