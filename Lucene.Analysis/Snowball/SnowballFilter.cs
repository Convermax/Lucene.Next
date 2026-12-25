using Lucene.Analysis.TokenAttributes;
// javadoc @link
using Snowball;

namespace Lucene.Analysis.Snowball;

/// <summary>
/// <para>
/// A filter that stems words using a Snowball-generated stemmer.
/// </para>
/// <para>
/// Available stemmers are listed in <c>org.tartarus.snowball.ext</c>.
/// </para>
/// <para>
/// <b>NOTE</b>: SnowballFilter expects lowercased text.
/// </para>
/// <list type="bullet">
/// <item><description>For the Turkish language, see <see cref="Lucene.Analysis.Tr.TurkishLowerCaseFilter"/>.</description></item>
/// <item><description>For other languages, see <c>LowerCaseFilter</c>.</description></item>
/// </list>
/// <para>
/// Note: This filter is aware of the <see cref="IKeywordAttribute"/>. To prevent certain terms from
/// being passed to the stemmer <c>KeywordAttribute.IsKeyword()</c> should be set to <c>true</c> in a previous <see cref="Lucene.Analysis.TokenStream"/>.
/// </para>
/// <para>
/// Note: For including the original term as well as the stemmed version, see <c>Lucene.Analysis.Miscellaneous.KeywordRepeatFilterFactory</c>
/// </para>
/// </summary>
public sealed class SnowballFilter : TokenFilter
{
    private readonly SnowballStemmer stemmer;
    private readonly ICharTermAttribute termAtt;
    private readonly IKeywordAttribute keywordAttr;
    public SnowballFilter(TokenStream input, SnowballStemmer stemmer) : base(input)
    {
        this.stemmer = Objects.RequireNonNull(stemmer, "stemmer");
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
    }

    /// <summary>
    /// <para>
    /// Construct the named stemming filter.
    /// </para>
    /// <para>
    /// Available stemmers are listed in <c>org.tartarus.snowball.ext</c>. The name of a stemmer is
    /// the part of the class name before "Stemmer", e.g., the stemmer in <c>org.tartarus.snowball.ext.EnglishStemmer</c> is named "English".
    /// </para>
    /// </summary>
    /// <param name="in">the input tokens to stem</param>
    /// <param name="name">the name of a stemmer</param>
    public SnowballFilter(TokenStream @in, string name) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        keywordAttr = AddAttribute<IKeywordAttribute>(typeof(IKeywordAttribute));
        Objects.RequireNonNull(name, "name");
        // it was called "German2" for eons, but snowball folded it into "German" and deleted "German2"
        // for now, don't annoy our users...
        if (name.Equals("German2"))
        {
            name = "German";
        }

        // Class.forName is frowned upon in place of the ResourceLoader but in this case,
        // the factory will use the other constructor so that the program is already loaded.
        try
        {
            Type stemClass = Class.ForName("Snowball." + name + "Stemmer").AsSubclass(typeof(SnowballStemmer));
            stemmer = stemClass.GetConstructor().NewInstance<SnowballStemmer>();
        }
        catch (ReflectiveOperationException e)
        {
            throw new ArgumentException("Invalid stemmer class specified: " + name, e);
        }
    }

    /// <summary>
    /// Returns the next input Token, after being stemmed
    /// </summary>
    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttr.IsKeyword())
            {
                char[] termBuffer = termAtt.Buffer;
                int length = termAtt.Length;
                stemmer.SetCurrent(termBuffer, length);
                stemmer.Stem();
                char[] finalTerm = stemmer.GetCurrentBuffer();
                int newLength = stemmer.GetCurrentBufferLength();
                if (finalTerm != termBuffer)
                    termAtt.CopyBuffer(finalTerm, 0, newLength);
                else
                    termAtt.SetLength(newLength);
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}
