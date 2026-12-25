using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public class TestToken : LuceneTestCase
{
    public virtual void TestCtor()
    {
        Token t = new Token("hello", 0, 0);
        AssertEquals(0, t.StartOffset());
        AssertEquals(0, t.EndOffset());
        AssertEquals(1, t.GetPositionIncrement());
        AssertEquals(1, t.GetPositionLength());
        AssertEquals("hello", t.ToString());
        AssertEquals("word", t.Type());
        AssertEquals(0, t.GetFlags());
        AssertNull(t.GetPayload());
    }

    public virtual void TestClone()
    {
        Token t = new Token();
        t.SetOffset(0, 5);
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, 5);
        char[] buf = t.Buffer;
        Token copy = AssertCloneIsEqual(t);
        AssertEquals(t.ToString(), copy.ToString());
        AssertNotSame(buf, copy.Buffer);
        BytesRef pl = new BytesRef(new byte[] { 1, 2, 3, 4 });
        t.SetPayload(pl);
        copy = AssertCloneIsEqual(t);
        AssertEquals(pl, copy.GetPayload());
        AssertNotSame(pl, copy.GetPayload());
    }

    public virtual void TestCopyTo()
    {
        Token t = new Token();
        Token copy = AssertCopyIsEqual(t);
        AssertEquals("", t.ToString());
        AssertEquals("", copy.ToString());
        t = new Token();
        t.SetOffset(0, 5);
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, 5);
        char[] buf = t.Buffer;
        copy = AssertCopyIsEqual(t);
        AssertEquals(t.ToString(), copy.ToString());
        AssertNotSame(buf, copy.Buffer);
        BytesRef pl = new BytesRef(new byte[] { 1, 2, 3, 4 });
        t.SetPayload(pl);
        copy = AssertCopyIsEqual(t);
        AssertEquals(pl, copy.GetPayload());
        AssertNotSame(pl, copy.GetPayload());
    }

    public interface ISenselessAttribute : Lucene.Util.IAttribute
    {
    }

    public sealed class SenselessAttribute : AttributeImpl, ISenselessAttribute
    {
        public override void CopyTo(AttributeImpl target)
        {
        }

        public override void Clear()
        {
        }

        public override bool Equals(object o)
        {
            return (o is SenselessAttribute);
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override void ReflectWith(AttributeReflector reflector)
        {
        }
    }

    public virtual void TestTokenAttributeFactory()
    {
        TokenStream ts = new MockTokenizer(Token.TOKEN_ATTRIBUTE_FACTORY, MockTokenizer.WHITESPACE, false, MockTokenizer.DEFAULT_MAX_TOKEN_LENGTH);
        ((Tokenizer)ts).SetReader(new StringReader("foo bar"));
        AssertTrue("SenselessAttribute is not implemented by SenselessAttributeImpl", ts.AddAttribute<ISenselessAttribute>(typeof(ISenselessAttribute)) is SenselessAttribute);
        AssertTrue("CharTermAttribute is not implemented by Token", ts.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute)) is Token);
        AssertTrue("OffsetAttribute is not implemented by Token", ts.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute)) is Token);
        AssertTrue("FlagsAttribute is not implemented by Token", ts.AddAttribute<Lucene.Analysis.TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute)) is Token);
        AssertTrue("PayloadAttribute is not implemented by Token", ts.AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute)) is Token);
        AssertTrue("PositionIncrementAttribute is not implemented by Token", ts.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute)) is Token);
        AssertTrue("TypeAttribute is not implemented by Token", ts.AddAttribute<ITypeAttribute>(typeof(ITypeAttribute)) is Token);
    }

    public virtual void TestAttributeReflection()
    {
        Token t = new Token("foobar", 6, 22);
        t.SetFlags(8);
        t.SetPositionIncrement(3);
        t.SetPositionLength(11);
        t.SetTermFrequency(42);
        TestUtil.AssertAttributeReflection(t, new AnonymousDictionary());
    }

    private sealed class AnonymousDictionary : Dictionary<string, object>
    {
        public AnonymousDictionary()
        {
            this.Put(typeof(ICharTermAttribute).GetName() + "#term", "foobar");
            this.Put(typeof(ITermToBytesRefAttribute).GetName() + "#bytes", new BytesRef("foobar"));
            this.Put(typeof(IOffsetAttribute).GetName() + "#startOffset", 6);
            this.Put(typeof(IOffsetAttribute).GetName() + "#endOffset", 22);
            this.Put(typeof(IPositionIncrementAttribute).GetName() + "#positionIncrement", 3);
            this.Put(typeof(IPositionLengthAttribute).GetName() + "#positionLength", 11);
            this.Put(typeof(IPayloadAttribute).GetName() + "#payload", null);
            this.Put(typeof(ITypeAttribute).GetName() + "#type", ITypeAttribute.DEFAULT_TYPE);
            this.Put(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute).GetName() + "#flags", 8);
            this.Put(typeof(ITermFrequencyAttribute).GetName() + "#termFrequency", 42);
        }
    }

    public static T AssertCloneIsEqual<T>(T att)
        where T : AttributeImpl
    {
        T clone = (T)att.Clone();
        AssertEquals("Clone must be equal", att, clone);
        AssertEquals("Clone's hashcode must be equal", att.GetHashCode(), clone.GetHashCode());
        return clone;
    }

    public static T AssertCopyIsEqual<T>(T att)
        where T : AttributeImpl
    {
        T copy = (T)att.GetType().GetConstructor().NewInstance<T>();
        att.CopyTo(copy);
        AssertEquals("Copied instance must be equal", att, copy);
        AssertEquals("Copied instance's hashcode must be equal", att.GetHashCode(), copy.GetHashCode());
        return copy;
    }
}
