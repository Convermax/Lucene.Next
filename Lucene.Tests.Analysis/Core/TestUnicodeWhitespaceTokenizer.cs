using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Core;
public class TestUnicodeWhitespaceTokenizer : BaseTokenStreamTestCase
{
    // clone of test from WhitespaceTokenizer
    public virtual void TestSimple()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer 𐐜test");
        UnicodeWhitespaceTokenizer tokenizer = new UnicodeWhitespaceTokenizer();
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer", "𐐜test" });
    }

    public virtual void TestNBSP()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer test");
        UnicodeWhitespaceTokenizer tokenizer = new UnicodeWhitespaceTokenizer();
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer", "test" });
    }

    public virtual void TestFactory()
    {
        Dictionary<string, string> args = new Dictionary<string, string>();
        args.Put("rule", "unicode");
        WhitespaceTokenizerFactory factory = new WhitespaceTokenizerFactory(args);
        AttributeFactory attributeFactory = NewAttributeFactory();
        Tokenizer tokenizer = factory.Create(attributeFactory);
        AssertEquals(typeof(UnicodeWhitespaceTokenizer), tokenizer.GetType());
    }

    private Dictionary<string, string> MakeArgs(params string[] args)
    {
        Dictionary<string, string> ret = new Dictionary<string, string>();
        for (int idx = 0; idx < args.Length; idx += 2)
        {
            ret.Put(args[idx], args[idx + 1]);
        }

        return ret;
    }

    public virtual void TestParamsFactory()
    {
        // negative maxTokenLen
        ArgumentException iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new WhitespaceTokenizerFactory(MakeArgs("rule", "unicode", "maxTokenLen", "-1"))));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: -1", iae.GetMessage());
        // zero maxTokenLen
        iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new WhitespaceTokenizerFactory(MakeArgs("rule", "unicode", "maxTokenLen", "0"))));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 0", iae.GetMessage());
        // Added random param, should throw illegal error
        iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new WhitespaceTokenizerFactory(MakeArgs("rule", "unicode", "maxTokenLen", "255", "randomParam", "rValue"))));
        AssertEquals("Unknown parameters: {randomParam=rValue}", iae.GetMessage());
        // tokeniser will split at 5, Token | izer, no matter what happens
        WhitespaceTokenizerFactory factory = new WhitespaceTokenizerFactory(MakeArgs("rule", "unicode", "maxTokenLen", "5"));
        AttributeFactory attributeFactory = NewAttributeFactory();
        Tokenizer tokenizer = factory.Create(attributeFactory);
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer 𐐜test");
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Token", "izer", "𐐜tes", "t" });
        // tokeniser will split at 2, To | ke | ni | ze | r, no matter what happens
        factory = new WhitespaceTokenizerFactory(MakeArgs("rule", "unicode", "maxTokenLen", "2"));
        attributeFactory = NewAttributeFactory();
        tokenizer = factory.Create(attributeFactory);
        reader = new System.IO.StringReader("Tokenizer test");
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "To", "ke", "ni", "ze", "r", "te", "st" });
        // tokeniser will split at 10, no matter what happens,
        // but tokens' length are less than that
        factory = new WhitespaceTokenizerFactory(MakeArgs("rule", "unicode", "maxTokenLen", "10"));
        attributeFactory = NewAttributeFactory();
        tokenizer = factory.Create(attributeFactory);
        reader = new System.IO.StringReader("Tokenizer test");
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer", "test" });
    }
}