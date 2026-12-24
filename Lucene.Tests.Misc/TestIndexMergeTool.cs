using J2N;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Misc.IndexMergeTool;

namespace Lucene.Misc;

public class TestIndexMergeTool : LuceneTestCase
{
    public virtual void TestNoParameters()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Options.Parse(new string[] { });
        }));
    }

    public virtual void TestOneParameter()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Options.Parse(new string[] { "target" });
        }));
    }

    public virtual void TestTwoParameters()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            Options.Parse(new string[] { "target", "source1" });
        }));
    }

    public virtual void TestThreeParameters()
    {
        Options options = Options.Parse(new string[] { "target", "source1", "source2" });
        AssertEquals("target", options.mergedIndexPath);
        AssertArrayEquals(new string[] { "source1", "source2" }, options.indexPaths);
    }

    public virtual void TestVerboseOption()
    {
        Options options = Options.Parse(new string[] { "-verbose", "target", "source1", "source2" });
        AssertEquals(typeof(PrintStreamInfoStream), options.config.GetInfoStream().GetType());
    }

    public virtual void TestMergePolicyOption()
    {
        Options options = Options.Parse(new string[] { "-merge-policy", typeof(LogDocMergePolicy).GetName(), "target", "source1", "source2" });
        AssertEquals(typeof(LogDocMergePolicy), options.config.GetMergePolicy().GetType());
    }

    public virtual void TestMaxSegmentsOption()
    {
        Options options = Options.Parse(new string[] { "-max-segments", "42", "target", "source1", "source2" });
        AssertEquals(42, options.maxSegments);
    }
}
