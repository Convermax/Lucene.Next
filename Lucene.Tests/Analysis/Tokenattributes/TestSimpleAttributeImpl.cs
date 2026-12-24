using J2N;
using Lucene.Tests.Util;

namespace Lucene.Analysis.Tokenattributes;

public class TestSimpleAttributeImpl : LuceneTestCase
{
    // this checks using reflection API if the defaults are correct
    public virtual void TestAttributes()
    {
        TestUtil.AssertAttributeReflection(new PositionIncrementAttributeImpl(), Collections.SingletonMap(typeof(PositionIncrementAttribute).GetName() + "#positionIncrement", 1));
        TestUtil.AssertAttributeReflection(new PositionLengthAttributeImpl(), Collections.SingletonMap(typeof(PositionLengthAttribute).GetName() + "#positionLength", 1));
        TestUtil.AssertAttributeReflection(new FlagsAttributeImpl(), Collections.SingletonMap(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute).GetName() + "#flags", 0));
        TestUtil.AssertAttributeReflection(new TypeAttributeImpl(), Collections.SingletonMap(typeof(TypeAttribute).GetName() + "#type", TypeAttribute.DEFAULT_TYPE));
        TestUtil.AssertAttributeReflection(new PayloadAttributeImpl(), Collections.SingletonMap(typeof(PayloadAttribute).GetName() + "#payload", (object?)null));
        TestUtil.AssertAttributeReflection(new KeywordAttributeImpl(), Collections.SingletonMap(typeof(KeywordAttribute).GetName() + "#keyword", false));
        TestUtil.AssertAttributeReflection(new OffsetAttributeImpl(), new AnonymousDictionary());
    }

    private sealed class AnonymousDictionary : Dictionary<string, object>
    {
        internal AnonymousDictionary()
        {
            this.Put(typeof(OffsetAttribute).GetName() + "#startOffset", 0);
            this.Put(typeof(OffsetAttribute).GetName() + "#endOffset", 0);
        }
    }
}
