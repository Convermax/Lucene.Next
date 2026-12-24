using Lucene.Codecs;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestNamedSPILoader : LuceneTestCase
{
    public virtual void TestLookup()
    {
        string currentName = TestUtil.GetDefaultCodec().GetName();
        Codec codec = Codec.ForName(currentName);
        AssertEquals(currentName, codec.GetName());
    }

    // we want an exception if it's not found.
    public virtual void TestBogusLookup()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Codec.ForName("dskfdskfsdfksdfdsf");
        }));
    }

    public virtual void TestAvailableServices()
    {
        ISet<string> codecs = Codec.AvailableCodecs();
        AssertTrue(codecs.Contains(TestUtil.GetDefaultCodec().GetName()));
    }
}
