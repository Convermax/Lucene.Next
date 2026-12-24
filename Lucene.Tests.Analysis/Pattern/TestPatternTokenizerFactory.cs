using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Pattern;

public class TestPatternTokenizerFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestFactory()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Günther Günther is here");
        // create PatternTokenizer
        Tokenizer stream = TokenizerFactory("Pattern", "pattern", "[,;/\\s]+").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "Günther", "Günther", "is", "here" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("Pattern", "pattern", "something", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
