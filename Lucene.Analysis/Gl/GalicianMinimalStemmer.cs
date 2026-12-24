using Lucene.Analysis.Pt;

namespace Lucene.Analysis.Gl;

/// <summary>
/// <para>
/// Minimal Stemmer for Galician
/// </para>
/// <para>
/// This follows the "RSLP-S" algorithm, but modified for Galician. Hence this stemmer only
/// applies the plural reduction step of: "Regras do lematizador para o galego"
/// </para>
/// </summary>
/// <seealso cref="RSLPStemmerBase"/>
internal class GalicianMinimalStemmer : RSLPStemmerBase
{
    private static readonly Step pluralStep = Parse(typeof(GalicianMinimalStemmer), "galician.rslp")["Plural"];
    internal virtual int Stem(char[] s, int len)
    {
        return pluralStep.Apply(s, len);
    }
}
