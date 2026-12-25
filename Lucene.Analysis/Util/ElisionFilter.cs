using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Util;

/// <summary>
/// Removes elisions from a <see cref="Lucene.Analysis.TokenStream"/>. For example, "l'avion" (the plane) will be tokenized
/// as "avion" (plane).
/// </summary>
/// <seealso href="http://fr.wikipedia.org/wiki/%C3%89lision">Elision in Wikipedia</seealso>
public sealed class ElisionFilter : TokenFilter
{
    private readonly CharArraySet articles;
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Constructs an elision filter with a Set of stop words
    /// </summary>
    /// <param name="input">the source <see cref="Lucene.Analysis.TokenStream"/></param>
    /// <param name="articles">a set of stopword articles</param>
    public ElisionFilter(TokenStream input, CharArraySet articles) : base(input)
    {
        this.articles = Objects.RequireNonNull(articles, "articles");
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    /// <summary>
    /// Increments the <see cref="Lucene.Analysis.TokenStream"/> with a <see cref="ICharTermAttribute"/> without elisioned start
    /// </summary>
    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] termBuffer = termAtt.Buffer;
            int termLength = termAtt.Length;
            int index = -1;
            for (int i = 0; i < termLength; i++)
            {
                char ch = termBuffer[i];
                if (ch == '\'' || ch == '’')
                {
                    index = i;
                    break;
                }
            }

            // An apostrophe has been found. If the prefix is an article strip it off.
            if (index >= 0 && articles.Contains(termBuffer, 0, index))
            {
                termAtt.CopyBuffer(termBuffer, index + 1, termLength - (index + 1));
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}
