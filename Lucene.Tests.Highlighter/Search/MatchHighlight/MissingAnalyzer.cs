using Lucene.Analysis;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// An <see cref="Analyzer"/> that throws a runtime exception when used for anything.
/// </summary>
internal sealed class MissingAnalyzer : Analyzer
{
    protected override TextReader InitReader(string fieldName, TextReader reader)
    {
        throw new Exception("Field must have an explicit Analyzer: " + fieldName);
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        throw new Exception("Field must have an explicit Analyzer: " + fieldName);
    }

    public override int GetOffsetGap(string fieldName)
    {
        return 0;
    }
}
