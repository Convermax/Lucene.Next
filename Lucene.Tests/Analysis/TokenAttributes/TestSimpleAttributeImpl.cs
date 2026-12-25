using Lucene.Tests.Util;

namespace Lucene.Analysis.TokenAttributes;

public class TestSimpleAttributeImpl : LuceneTestCase
{
    // this checks using reflection API if the defaults are correct
    public virtual void TestAttributes()
    {
        TestUtil.AssertAttributeReflection(new PositionIncrementAttribute(), Collections.SingletonMap(typeof(IPositionIncrementAttribute).GetName() + "#positionIncrement", 1));
        TestUtil.AssertAttributeReflection(new PositionLengthAttribute(), Collections.SingletonMap(typeof(IPositionLengthAttribute).GetName() + "#positionLength", 1));
        TestUtil.AssertAttributeReflection(new FlagsAttribute(), Collections.SingletonMap(typeof(IFlagsAttribute).GetName() + "#flags", 0));
        TestUtil.AssertAttributeReflection(new TypeAttribute(), Collections.SingletonMap(typeof(ITypeAttribute).GetName() + "#type", ITypeAttribute.DEFAULT_TYPE));
        TestUtil.AssertAttributeReflection(new PayloadAttribute(), Collections.SingletonMap(typeof(IPayloadAttribute).GetName() + "#payload", (object?)null));
        TestUtil.AssertAttributeReflection(new KeywordAttribute(), Collections.SingletonMap(typeof(IKeywordAttribute).GetName() + "#keyword", false));
        TestUtil.AssertAttributeReflection(new OffsetAttribute(), new AnonymousDictionary());
    }

    private sealed class AnonymousDictionary : Dictionary<string, object>
    {
        internal AnonymousDictionary()
        {
            this.Put(typeof(IOffsetAttribute).GetName() + "#startOffset", 0);
            this.Put(typeof(IOffsetAttribute).GetName() + "#endOffset", 0);
        }
    }
}
