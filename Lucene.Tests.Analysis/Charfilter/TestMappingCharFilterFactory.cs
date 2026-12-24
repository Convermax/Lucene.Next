using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Charfilter;

public class TestMappingCharFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestParseString()
    {
        MappingCharFilterFactory f = (MappingCharFilterFactory)(CharFilterFactory("Mapping"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.ParseString("\\");
        }));
        AssertEquals("unexpected escaped characters", "\\\"\n\t\r\b\f", f.ParseString("\\\\\\\"\\n\\t\\r\\b\\f"));
        AssertEquals("unexpected escaped characters", "A", f.ParseString("\\u0041"));
        AssertEquals("unexpected escaped characters", "AB", f.ParseString("\\u0041\\u0042"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.ParseString("\\u000");
        }));
        // invalid hex number
        ExpectThrows<FormatException>(typeof(FormatException), (() =>
        {
            f.ParseString("\\u123x");
        }));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("Mapping", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
