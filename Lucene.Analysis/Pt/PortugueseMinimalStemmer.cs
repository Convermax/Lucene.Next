namespace Lucene.Analysis.Pt;

/// <summary>
/// <para>
/// Minimal Stemmer for Portuguese
/// </para>
/// <para>
/// This follows the "RSLP-S" algorithm presented in: <i>A study on the Use of Stemming for
/// Monolingual Ad-Hoc Portuguese Information Retrieval</i> (Orengo, et al) which is just the plural
/// reduction step of the RSLP algorithm from <i>A Stemming Algorithm for the Portuguese
/// Language</i>, Orengo et al.
/// </para>
/// </summary>
/// <seealso cref="RSLPStemmerBase"/>
internal class PortugueseMinimalStemmer : RSLPStemmerBase
{
    private static readonly Step pluralStep = Parse(typeof(PortugueseMinimalStemmer), "portuguese.rslp")["Plural"];
    internal virtual int Stem(char[] s, int len)
    {
        return pluralStep.Apply(s, len);
    }
}
