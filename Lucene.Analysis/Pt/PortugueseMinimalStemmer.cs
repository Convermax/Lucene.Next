namespace Lucene.Analysis.Pt;

internal class PortugueseMinimalStemmer : RSLPStemmerBase
{
    private static readonly Step pluralStep = Parse(typeof(PortugueseMinimalStemmer), "portuguese.rslp")["Plural"];
    internal virtual int Stem(char[] s, int len)
    {
        return pluralStep.Apply(s, len);
    }
}
