using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Core;

public class TestWhitespaceAnalyzer : BaseTokenStreamTestCase
{
    private static readonly string Longtoken = "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz";
    public virtual void TestDefaultMaximumTokenLength()
    {
        using (Analyzer a = new WhitespaceAnalyzer())
        {
            AssertAnalyzesTo(a, Longtoken + " extra", new string[] { "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz" + "abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstu", "vwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz", "extra" });
        }
    }

    public virtual void TestCustomMaximumTokenLength()
    {
        using (Analyzer a = new WhitespaceAnalyzer(1024))
        {
            AssertAnalyzesTo(a, Longtoken + " extra", new string[] { Longtoken, "extra" });
        }
    }
}
