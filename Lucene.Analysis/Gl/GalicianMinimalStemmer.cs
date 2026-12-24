using Lucene.Analysis.Pt;

namespace Lucene.Analysis.Gl;

internal class GalicianMinimalStemmer : RSLPStemmerBase
{
    private static readonly Step pluralStep = Parse(typeof(GalicianMinimalStemmer), "galician.rslp")["Plural"];
    internal virtual int Stem(char[] s, int len)
    {
        return pluralStep.Apply(s, len);
    }
}
