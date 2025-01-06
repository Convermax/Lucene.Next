using Lucene.Analysis;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Analysis.Tokenattributes;
public class TestPackedTokenAttributeImpl : LuceneTestCase
{
    public virtual void TestClone()
    {
        PackedTokenAttributeImpl t = new PackedTokenAttributeImpl();
        t.SetOffset(0, 5);
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, 5);
        char[] buf = t.Buffer();
        PackedTokenAttributeImpl copy = TestCharTermAttributeImpl.AssertCloneIsEqual(t);
        AssertEquals(t.ToString(), copy.ToString());
        AssertNotSame(buf, copy.Buffer());
    }

    public virtual void TestCopyTo()
    {
        PackedTokenAttributeImpl t = new PackedTokenAttributeImpl();
        PackedTokenAttributeImpl copy = TestCharTermAttributeImpl.AssertCopyIsEqual(t);
        AssertEquals("", t.ToString());
        AssertEquals("", copy.ToString());
        t = new PackedTokenAttributeImpl();
        t.SetOffset(0, 5);
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, 5);
        char[] buf = t.Buffer();
        copy = TestCharTermAttributeImpl.AssertCopyIsEqual(t);
        AssertEquals(t.ToString(), copy.ToString());
        AssertNotSame(buf, copy.Buffer());
    }

    public virtual void TestPackedTokenAttributeFactory()
    {
        TokenStream ts = new MockTokenizer(TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY, MockTokenizer.WHITESPACE, false, MockTokenizer.DEFAULT_MAX_TOKEN_LENGTH);
        ((Tokenizer)(ts)).SetReader(new System.IO.StringReader("foo bar"));
        AssertTrue("CharTermAttribute is not implemented by Token", ts.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute)) is PackedTokenAttributeImpl);
        AssertTrue("OffsetAttribute is not implemented by Token", ts.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute)) is PackedTokenAttributeImpl);
        AssertTrue("PositionIncrementAttribute is not implemented by Token", ts.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute)) is PackedTokenAttributeImpl);
        AssertTrue("TypeAttribute is not implemented by Token", ts.AddAttribute<TypeAttribute>(typeof(TypeAttribute)) is PackedTokenAttributeImpl);
        AssertTrue("FlagsAttribute is not implemented by FlagsAttributeImpl", ts.AddAttribute<Lucene.Analysis.Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute)) is FlagsAttributeImpl);
    }

    public virtual void TestAttributeReflection()
    {
        PackedTokenAttributeImpl t = new PackedTokenAttributeImpl();
        t.Append("foobar");
        t.SetOffset(6, 22);
        t.SetPositionIncrement(3);
        t.SetPositionLength(11);
        t.SetType("foobar");
        t.SetTermFrequency(42);
        TestUtil.AssertAttributeReflection(t, new AnonymousDictionary());
    }

    private sealed class AnonymousDictionary : Dictionary<string, object>
    {
        internal AnonymousDictionary()
        {
            this.Put(typeof(CharTermAttribute).GetName() + "#term", "foobar");
            this.Put(typeof(TermToBytesRefAttribute).GetName() + "#bytes", new BytesRef("foobar"));
            this.Put(typeof(OffsetAttribute).GetName() + "#startOffset", 6);
            this.Put(typeof(OffsetAttribute).GetName() + "#endOffset", 22);
            this.Put(typeof(PositionIncrementAttribute).GetName() + "#positionIncrement", 3);
            this.Put(typeof(PositionLengthAttribute).GetName() + "#positionLength", 11);
            this.Put(typeof(TypeAttribute).GetName() + "#type", "foobar");
            this.Put(typeof(TermFrequencyAttribute).GetName() + "#termFrequency", 42);
        }
    }
}