using Lucene.Analysis;
using Lucene.Analysis.En;
using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Search.Suggest.Analyzing;

public class TestSuggestStopFilterFactory : BaseTokenStreamTestCase
{
    public virtual void TestInform()
    {
        IResourceLoader loader = new ClasspathResourceLoader(GetType());
        AssertTrue("loader is null and it shouldn't be", loader != null);
        SuggestStopFilterFactory factory = CreateFactory("words", "stop-1.txt", "ignoreCase", "true");
        CharArraySet words = factory.StopWords;
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count + " is not: " + 2, words.Count == 2);
        AssertTrue(factory.IsIgnoreCase + " does not equal: " + true, factory.IsIgnoreCase == true);

        factory = CreateFactory("words", "stop-1.txt, stop-2.txt", "ignoreCase", "true");
        words = factory.StopWords;
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count + " is not: " + 4, words.Count == 4);
        AssertTrue(factory.IsIgnoreCase + " does not equal: " + true, factory.IsIgnoreCase == true);

        factory = CreateFactory("words", "stop-snowball.txt", "format", "snowball", "ignoreCase", "true");
        words = factory.StopWords;
        AssertEquals(8, words.Count);
        AssertTrue(words.Contains("he"));
        AssertTrue(words.Contains("him"));
        AssertTrue(words.Contains("his"));
        AssertTrue(words.Contains("himself"));
        AssertTrue(words.Contains("she"));
        AssertTrue(words.Contains("her"));
        AssertTrue(words.Contains("hers"));
        AssertTrue(words.Contains("herself"));

        // defaults
        factory = CreateFactory();
        AssertEquals(EnglishAnalyzer.EnglishStopWordsSet, factory.StopWords);
        AssertEquals(false, factory.IsIgnoreCase);
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            CreateFactory("bogusArg", "bogusValue");
        });
        AssertTrue(expected.Message.Contains("Unknown parameters"));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusFormats()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            CreateFactory("words", "stop-snowball.txt", "format", "bogus");
        });

        string msg = expected.Message;
        AssertTrue(msg, msg.Contains("Unknown"));
        AssertTrue(msg, msg.Contains("format"));
        AssertTrue(msg, msg.Contains("bogus"));

        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            CreateFactory( /* implicit default words file */ "format", "bogus");
        });
        msg = expected.Message;
        AssertTrue(msg, msg.Contains("can not be specified"));
        AssertTrue(msg, msg.Contains("format"));
        AssertTrue(msg, msg.Contains("bogus"));
    }

    private SuggestStopFilterFactory CreateFactory(params string[] @params)
    {
        if (@params.Length % 2 != 0)
        {
            throw new ArgumentException("invalid keysAndValues map");
        }

        Dictionary<string, string> args = new Dictionary<string, string>(@params.Length / 2);
        for (int i = 0; i < @params.Length; i += 2)
        {
            string previous = args.Put(@params[i], @params[i + 1]);
            AssertNull("duplicate values for key: " + @params[i], previous);
        }

        args.Put("luceneMatchVersion", Version.Latest.ToString());

        SuggestStopFilterFactory factory = new SuggestStopFilterFactory(args);
        factory.Inform(new ClasspathResourceLoader(GetType()));
        return factory;
    }
}
