using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util;
public class TestAttributeSource : LuceneTestCase
{
    public virtual void TestCaptureState()
    {
        // init a first instance
        AttributeSource src = new AttributeSource();
        CharTermAttribute termAtt = src.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        TypeAttribute typeAtt = src.AddAttribute<TypeAttribute>(typeof(TypeAttribute));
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
        copy.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        copy.AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        copy.RestoreState(state);
        AssertEquals("Both AttributeSources should have same hashCode after restore", src.GetHashCode(), copy.GetHashCode());
        AssertEquals("Both AttributeSources should be equal after restore", src, copy);
        // init a second instance (with attributes in different order and one additional attribute)
        AttributeSource src2 = new AttributeSource();
        typeAtt = src2.AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt = src2.AddAttribute<Lucene.Analysis.Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        termAtt = src2.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        flagsAtt.SetFlags(12345);
        src2.RestoreState(state);
        AssertEquals("TestTerm", termAtt.ToString());
        AssertEquals("TestType", typeAtt.Type());
        AssertEquals("FlagsAttribute should not be touched", 12345, flagsAtt.GetFlags());
        // init a third instance missing one Attribute
        AttributeSource src3 = new AttributeSource();
        termAtt = src3.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        // The third instance is missing the TypeAttribute, so restoreState() should throw
        // IllegalArgumentException
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            src3.RestoreState(state);
        }));
    }

    public virtual void TestCloneAttributes()
    {
        AttributeSource src = new AttributeSource();
        Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt = src.AddAttribute<Lucene.Analysis.Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        TypeAttribute typeAtt = src.AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        flagsAtt.SetFlags(1234);
        typeAtt.SetType("TestType");
        AttributeSource clone = src.CloneAttributes();
        IEnumerator<Type> it = clone.GetAttributeClassesIterator();
        AssertEquals("FlagsAttribute must be the first attribute", typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute), it.Next());
        AssertEquals("TypeAttribute must be the second attribute", typeof(TypeAttribute), it.Next());
        AssertFalse("No more attributes", it.MoveNext());
        Lucene.Analysis.Tokenattributes.FlagsAttribute flagsAtt2 = clone.GetAttribute<Analysis.Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        AssertNotNull(flagsAtt2);
        TypeAttribute typeAtt2 = clone.GetAttribute<TypeAttribute>(typeof(TypeAttribute));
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
        AssertTrue("CharTermAttribute is not implemented by CharTermAttributeImpl", src.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute)) is CharTermAttributeImpl);
        AssertTrue("OffsetAttribute is not implemented by OffsetAttributeImpl", src.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute)) is OffsetAttributeImpl);
        AssertTrue("FlagsAttribute is not implemented by FlagsAttributeImpl", src.AddAttribute<Lucene.Analysis.Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute)) is FlagsAttributeImpl);
        AssertTrue("PayloadAttribute is not implemented by PayloadAttributeImpl", src.AddAttribute<PayloadAttribute>(typeof(PayloadAttribute)) is PayloadAttributeImpl);
        AssertTrue("PositionIncrementAttribute is not implemented by PositionIncrementAttributeImpl", src.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute)) is PositionIncrementAttributeImpl);
        AssertTrue("TypeAttribute is not implemented by TypeAttributeImpl", src.AddAttribute<TypeAttribute>(typeof(TypeAttribute)) is TypeAttributeImpl);
    }

    public virtual void TestInvalidArguments()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AttributeSource src = new AttributeSource();
            src.AddAttribute<Token>(typeof(Token));
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AttributeSource src = new AttributeSource(Token.TOKEN_ATTRIBUTE_FACTORY);
            src.AddAttribute<Token>(typeof(Token));
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            AttributeSource src = new AttributeSource();
            // break this by unsafe cast
            src.AddAttribute<Token>((Type)(typeof(IEnumerator<Token>)));
        }));
    }

    public virtual void TestLUCENE_3042()
    {
        AttributeSource src1 = new AttributeSource();
        src1.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute)).Append("foo");
        // this triggers a cached state
        int hash1 = src1.GetHashCode();
        AttributeSource src2 = new AttributeSource(src1);
        src2.AddAttribute<TypeAttribute>(typeof(TypeAttribute)).SetType("bar");
        AssertTrue("The hashCode is identical, so the captured state was preserved.", hash1 != src1.GetHashCode());
        AssertEquals(src2.GetHashCode(), src1.GetHashCode());
    }

    public virtual void TestClonePayloadAttribute()
    {
        // LUCENE-6055: verify that PayloadAttribute.clone() does deep cloning.
        PayloadAttributeImpl src = new PayloadAttributeImpl(new BytesRef(new byte[] { 1, 2, 3 }));
        // test clone()
        PayloadAttributeImpl clone = src.Clone();
        // modify one byte, srcBytes shouldn't change
        clone.GetPayload().bytes[0] = 10;
        AssertEquals("clone() wasn't deep", 1, src.GetPayload().bytes[0]);
        // test copyTo()
        clone = new PayloadAttributeImpl();
        src.CopyTo(clone);
        // modify one byte, srcBytes shouldn't change
        clone.GetPayload().bytes[0] = 10;
        AssertEquals("clone() wasn't deep", 1, src.GetPayload().bytes[0]);
    }

    public virtual void TestRemoveAllAttributes()
    {
        IList<Type> attrClasses = new List<Type>();
        attrClasses.Add(typeof(CharTermAttribute));
        attrClasses.Add(typeof(OffsetAttribute));
        attrClasses.Add(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        attrClasses.Add(typeof(PayloadAttribute));
        attrClasses.Add(typeof(PositionIncrementAttribute));
        attrClasses.Add(typeof(TypeAttribute));
        // Add attributes with the default factory, then try to remove all of them
        AttributeSource defaultFactoryAttributeSource = new AttributeSource();
        AssertFalse(defaultFactoryAttributeSource.HasAttributes());
        foreach (Type attrClass in attrClasses)
        {
            defaultFactoryAttributeSource.AddAttribute<Util.Attribute>(attrClass);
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
            packedImplsAttributeSource.AddAttribute<Util.Attribute>(attrClass);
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