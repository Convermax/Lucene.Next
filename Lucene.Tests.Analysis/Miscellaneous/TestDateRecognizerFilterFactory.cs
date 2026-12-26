using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestDateRecognizerFilterFactory : BaseTokenStreamTestCase
{
    public virtual void TestBadLanguageTagThrowsException()
    {
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            Dictionary<string, string> args = new Dictionary<string, string>();
            args.Put(DateRecognizerFilterFactory.Locale, "en_US");
            new DateRecognizerFilterFactory(args);
        }));
    }

    public virtual void TestGoodLocaleParsesWell()
    {
        Dictionary<string, string> args = new Dictionary<string, string>();
        args.Put(DateRecognizerFilterFactory.Locale, "en-US");
        new DateRecognizerFilterFactory(args);
    }
}
