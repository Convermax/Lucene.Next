using J2N;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
using Lucene.Util;
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Commongrams;

public class TestCommonGramsQueryFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestInform()
    {
        ResourceLoader loader = new ClasspathResourceLoader(typeof(TestStopFilterFactory));
        AssertTrue("loader is null and it shouldn't be", loader != null);
        CommonGramsQueryFilterFactory factory = (CommonGramsQueryFilterFactory)(TokenFilterFactory("CommonGramsQuery", Version.LATEST, loader, "words", "stop-1.txt", "ignoreCase", "true"));
        CharArraySet words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 2, words.Count() == 2);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        factory = (CommonGramsQueryFilterFactory)(TokenFilterFactory("CommonGramsQuery", Version.LATEST, loader, "words", "stop-1.txt, stop-2.txt", "ignoreCase", "true"));
        words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 4, words.Count() == 4);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        factory = (CommonGramsQueryFilterFactory)(TokenFilterFactory("CommonGramsQuery", Version.LATEST, loader, "words", "stop-snowball.txt", "format", "snowball", "ignoreCase", "true"));
        words = factory.GetCommonWords();
        AssertEquals(8, words.Count);
        AssertTrue(words.Contains("he"));
        AssertTrue(words.Contains("him"));
        AssertTrue(words.Contains("his"));
        AssertTrue(words.Contains("himself"));
        AssertTrue(words.Contains("she"));
        AssertTrue(words.Contains("her"));
        AssertTrue(words.Contains("hers"));
        AssertTrue(words.Contains("herself"));
    }

    /// <summary>
    /// If no words are provided, then a set of english default stopwords is used.
    /// </summary>
    public virtual void TestDefaults()
    {
        CommonGramsQueryFilterFactory factory = (CommonGramsQueryFilterFactory)(TokenFilterFactory("CommonGramsQuery"));
        CharArraySet words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue(words.Contains("the"));
        Tokenizer tokenizer = WhitespaceMockTokenizer("testing the factory");
        TokenStream stream = factory.Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "testing_the", "the_factory" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("CommonGramsQuery", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    public virtual void TestCompleteGraph()
    {
        CommonGramsQueryFilterFactory factory = (CommonGramsQueryFilterFactory)(TokenFilterFactory("CommonGramsQuery"));
        CharArraySet words = factory.GetCommonWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue(words.Contains("the"));
        Tokenizer tokenizer = WhitespaceMockTokenizer("testing the factory works");
        TokenStream stream = factory.Create(tokenizer);
        AssertGraphStrings(stream, "testing_the the_factory factory works");
    }
}
