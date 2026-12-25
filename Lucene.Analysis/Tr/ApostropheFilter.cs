using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Tr;

/// <summary>
/// <para>
/// Strips all characters after an apostrophe (including the apostrophe itself).
/// </para>
/// <para>
/// In Turkish, apostrophe is used to separate suffixes from proper names (continent, sea, river,
/// lake, mountain, upland, proper names related to religion and mythology). This filter intended to
/// be used before stem filters. For more information, see <see href="http://www.ipcsit.com/vol57/015-ICNI2012-M021.pdf">Role of Apostrophes in Turkish
/// Information Retrieval</see>
/// </para>
/// </summary>
public sealed class ApostropheFilter : TokenFilter
{
    private readonly ICharTermAttribute termAtt;
    public ApostropheFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        char[] buffer = termAtt.Buffer;
        int length = termAtt.Length;
        for (int i = 0; i < length; i++)
            if (buffer[i] == '\'' || buffer[i] == '’')
            {
                termAtt.SetLength(i);
                return true;
            }

        return true;
    }
}
