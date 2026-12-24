using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Core;

public class TestWhitespaceAnalyzer : BaseTokenStreamTestCase
{
    private static readonly string LONGTOKEN = "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz";
    public virtual void TestDefaultMaximumTokenLength()
    {
        using (Analyzer a = new WhitespaceAnalyzer())
        {
            AssertAnalyzesTo(a, LONGTOKEN + " extra", new string[] { "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstu", "vwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz", "extra" });
        }
    }

    public virtual void TestCustomMaximumTokenLength()
    {
        using (Analyzer a = new WhitespaceAnalyzer(1024))
        {
            AssertAnalyzesTo(a, LONGTOKEN + " extra", new string[] { LONGTOKEN, "extra" });
        }
    }
}
