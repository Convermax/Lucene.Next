using J2N;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Miscellaneous;

public sealed class KeepWordFilter : FilteringTokenFilter
{
    private readonly CharArraySet words;
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new {@link KeepWordFilter}.
    ///
    /// <p><b>NOTE</b>: The words set passed to this constructor will be directly used by this filter
    /// and should not be modified.
    /// </summary>
    /// <param name = "in">the {@link TokenStream} to consume</param>
    /// <param name = "words">the words to keep</param>
    public KeepWordFilter(TokenStream @in, CharArraySet words) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.words = Objects.RequireNonNull(words, "words");
    }

    protected override bool Accept()
    {
        return words.Contains(termAtt.Buffer, 0, termAtt.Length);
    }
}
