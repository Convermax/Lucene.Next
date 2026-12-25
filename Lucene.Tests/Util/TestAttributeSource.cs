using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestAttributeSource : LuceneTestCase
{
    public virtual void TestCaptureState()
    {
        // init a first instance
        AttributeSource src = new AttributeSource();
        ICharTermAttribute termAtt = src.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        ITypeAttribute typeAtt = src.AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        termAtt.Append("TestTerm");
        typeAtt.SetType("TestType");
        int hashCode = src.GetHashCode();
        AttributeSource.State state = src.CaptureState();
        // modify the attributes
        termAtt.SetEmpty().Append("AnotherTestTerm");
        typeAtt.SetType("AnotherTestType");
        AssertTrue("Hash code should be different", hashCode != src.GetHashCode());
        src.RestoreState(state);
        AssertEquals("TestTerm", termAtt.ToString());
        AssertEquals("TestType", typeAtt.Type());
        AssertEquals("Hash code should be equal after restore", hashCode, src.GetHashCode());
        // restore into an exact configured copy
        AttributeSource copy = new AttributeSource();
        copy.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        copy.AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        copy.RestoreState(state);
        AssertEquals("Both AttributeSources should have same hashCode after restore", src.GetHashCode(), copy.GetHashCode());
        AssertEquals("Both AttributeSources should be equal after restore", src, copy);
        // init a second instance (with attributes in different order and one additional attribute)
        AttributeSource src2 = new AttributeSource();
        typeAtt = src2.AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt = src2.AddAttribute<Lucene.Analysis.TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        termAtt = src2.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        flagsAtt.SetFlags(12345);
        src2.RestoreState(state);
        AssertEquals("TestTerm", termAtt.ToString());
        AssertEquals("TestType", typeAtt.Type());
        AssertEquals("FlagsAttribute should not be touched", 12345, flagsAtt.GetFlags());
        // init a third instance missing one Attribute
        AttributeSource src3 = new AttributeSource();
        termAtt = src3.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        // The third instance is missing the TypeAttribute, so restoreState() should throw
        // IllegalArgumentException
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            src3.RestoreState(state);
        });
    }

    public virtual void TestCloneAttributes()
    {
        AttributeSource src = new AttributeSource();
        Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt = src.AddAttribute<Lucene.Analysis.TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        ITypeAttribute typeAtt = src.AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        flagsAtt.SetFlags(1234);
        typeAtt.SetType("TestType");
        AttributeSource clone = src.CloneAttributes();
        IEnumerator<Type> it = clone.GetAttributeClassesIterator();
        AssertEquals("FlagsAttribute must be the first attribute", typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute), it.Next());
        AssertEquals("TypeAttribute must be the second attribute", typeof(ITypeAttribute), it.Next());
        AssertFalse("No more attributes", it.MoveNext());
        Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt2 = clone.GetAttribute<Analysis.TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        AssertNotNull(flagsAtt2);
        ITypeAttribute typeAtt2 = clone.GetAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        AssertNotNull(typeAtt2);
        AssertNotSame("FlagsAttribute of original and clone must be different instances", flagsAtt2, flagsAtt);
        AssertNotSame("TypeAttribute of original and clone must be different instances", typeAtt2, typeAtt);
        AssertEquals("FlagsAttribute of original and clone must be equal", flagsAtt2, flagsAtt);
        AssertEquals("TypeAttribute of original and clone must be equal", typeAtt2, typeAtt);
        // test copy back
        flagsAtt2.SetFlags(4711);
        typeAtt2.SetType("OtherType");
        clone.CopyTo(src);
        AssertEquals("FlagsAttribute of original must now contain updated term", 4711, flagsAtt.GetFlags());
        AssertEquals("TypeAttribute of original must now contain updated type", "OtherType", typeAtt.Type());
        // verify again:
        AssertNotSame("FlagsAttribute of original and clone must be different instances", flagsAtt2, flagsAtt);
        AssertNotSame("TypeAttribute of original and clone must be different instances", typeAtt2, typeAtt);
        AssertEquals("FlagsAttribute of original and clone must be equal", flagsAtt2, flagsAtt);
        AssertEquals("TypeAttribute of original and clone must be equal", typeAtt2, typeAtt);
    }

    public virtual void TestDefaultAttributeFactory()
    {
        AttributeSource src = new AttributeSource();
        AssertTrue("CharTermAttribute is not implemented by CharTermAttributeImpl", src.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute)) is CharTermAttribute);
        AssertTrue("OffsetAttribute is not implemented by OffsetAttributeImpl", src.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute)) is OffsetAttribute);
        AssertTrue("FlagsAttribute is not implemented by FlagsAttributeImpl", src.AddAttribute<Lucene.Analysis.TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute)) is Lucene.Analysis.TokenAttributes.FlagsAttribute);
        AssertTrue("PayloadAttribute is not implemented by PayloadAttributeImpl", src.AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute)) is PayloadAttribute);
        AssertTrue("PositionIncrementAttribute is not implemented by PositionIncrementAttributeImpl", src.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute)) is PositionIncrementAttribute);
        AssertTrue("TypeAttribute is not implemented by TypeAttributeImpl", src.AddAttribute<ITypeAttribute>(typeof(ITypeAttribute)) is TypeAttribute);
    }

    public virtual void TestInvalidArguments()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            AttributeSource src = new AttributeSource();
            src.AddAttribute<Token>(typeof(Token));
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            AttributeSource src = new AttributeSource(Token.TOKEN_ATTRIBUTE_FACTORY);
            src.AddAttribute<Token>(typeof(Token));
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            AttributeSource src = new AttributeSource();
            // break this by unsafe cast
            src.AddAttribute<Token>((Type)typeof(IEnumerator<Token>));
        });
    }

    public virtual void TestLUCENE_3042()
    {
        AttributeSource src1 = new AttributeSource();
        src1.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute)).Append("foo");
        // this triggers a cached state
        int hash1 = src1.GetHashCode();
        AttributeSource src2 = new AttributeSource(src1);
        src2.AddAttribute<ITypeAttribute>(typeof(ITypeAttribute)).SetType("bar");
        AssertTrue("The hashCode is identical, so the captured state was preserved.", hash1 != src1.GetHashCode());
        AssertEquals(src2.GetHashCode(), src1.GetHashCode());
    }

    public virtual void TestClonePayloadAttribute()
    {
        // LUCENE-6055: verify that PayloadAttribute.clone() does deep cloning.
        PayloadAttribute src = new PayloadAttribute(new BytesRef(new byte[] { 1, 2, 3 }));
        // test clone()
        PayloadAttribute clone = src.Clone();
        // modify one byte, srcBytes shouldn't change
        clone.GetPayload().bytes[0] = 10;
        AssertEquals("clone() wasn't deep", 1, src.GetPayload().bytes[0]);
        // test copyTo()
        clone = new PayloadAttribute();
        src.CopyTo(clone);
        // modify one byte, srcBytes shouldn't change
        clone.GetPayload().bytes[0] = 10;
        AssertEquals("clone() wasn't deep", 1, src.GetPayload().bytes[0]);
    }

    public virtual void TestRemoveAllAttributes()
    {
        IList<Type> attrClasses = new List<Type>();
        attrClasses.Add(typeof(ICharTermAttribute));
        attrClasses.Add(typeof(IOffsetAttribute));
        attrClasses.Add(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));
        attrClasses.Add(typeof(IPayloadAttribute));
        attrClasses.Add(typeof(IPositionIncrementAttribute));
        attrClasses.Add(typeof(ITypeAttribute));
        // Add attributes with the default factory, then try to remove all of them
        AttributeSource defaultFactoryAttributeSource = new AttributeSource();
        AssertFalse(defaultFactoryAttributeSource.HasAttributes());
        foreach (Type attrClass in attrClasses)
        {
            defaultFactoryAttributeSource.AddAttribute<IAttribute>(attrClass);
            AssertTrue("Missing added attribute " + attrClass.GetSimpleName(), defaultFactoryAttributeSource.HasAttribute(attrClass));
        }

        defaultFactoryAttributeSource.RemoveAllAttributes();
        foreach (Type attrClass in attrClasses)
        {
            AssertFalse("Didn't remove attribute " + attrClass.GetSimpleName(), defaultFactoryAttributeSource.HasAttribute(attrClass));
        }

        AssertFalse(defaultFactoryAttributeSource.HasAttributes());
        // Add attributes with the packed implementations factory, then try to remove all of them
        AttributeSource packedImplsAttributeSource = new AttributeSource(TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY);
        AssertFalse(packedImplsAttributeSource.HasAttributes());
        foreach (Type attrClass in attrClasses)
        {
            packedImplsAttributeSource.AddAttribute<IAttribute>(attrClass);
            AssertTrue("Missing added attribute " + attrClass.GetSimpleName(), packedImplsAttributeSource.HasAttribute(attrClass));
        }

        packedImplsAttributeSource.RemoveAllAttributes();
        foreach (Type attrClass in attrClasses)
        {
            AssertFalse("Didn't remove attribute " + attrClass.GetSimpleName(), packedImplsAttributeSource.HasAttribute(attrClass));
        }

        AssertFalse(packedImplsAttributeSource.HasAttributes());
    }
}
