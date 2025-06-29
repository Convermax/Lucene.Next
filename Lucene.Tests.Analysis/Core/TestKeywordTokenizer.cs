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
public class TestKeywordTokenizer : BaseTokenStreamTestCase
{
    public virtual void TestSimple()
    {
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizer 𐐜test");
        KeywordTokenizer tokenizer = new KeywordTokenizer();
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer 𐐜test" });
    }

    public virtual void TestFactory()
    {
        Dictionary<string, string> args = new Dictionary<string, string>();
        KeywordTokenizerFactory factory = new KeywordTokenizerFactory(args);
        AttributeFactory attributeFactory = NewAttributeFactory();
        Tokenizer tokenizer = factory.Create(attributeFactory);
        AssertEquals(typeof(KeywordTokenizer), tokenizer.GetType());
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
        ArgumentException iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KeywordTokenizerFactory(MakeArgs("maxTokenLen", "-1"))));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: -1", iae.GetMessage());
        // zero maxTokenLen
        iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KeywordTokenizerFactory(MakeArgs("maxTokenLen", "0"))));
        AssertEquals("maxTokenLen must be greater than 0 and less than 1048576 passed: 0", iae.GetMessage());
        // Added random param, should throw illegal error
        iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new KeywordTokenizerFactory(MakeArgs("maxTokenLen", "255", "randomParam", "rValue"))));
        AssertEquals("Unknown parameters: {randomParam=rValue}", iae.GetMessage());
        KeywordTokenizerFactory factory = new KeywordTokenizerFactory(MakeArgs("maxTokenLen", "5"));
        AttributeFactory attributeFactory = NewAttributeFactory();
        Tokenizer tokenizer = factory.Create(attributeFactory);
        System.IO.StringReader reader = new System.IO.StringReader("Tokenizertest");
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizertest" });
        // tokeniser will never split, no matter what is passed,
        // but the buffer will not be more than length of the token
        factory = new KeywordTokenizerFactory(MakeArgs("maxTokenLen", "2"));
        attributeFactory = NewAttributeFactory();
        tokenizer = factory.Create(attributeFactory);
        reader = new System.IO.StringReader("Tokenizer test");
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "Tokenizer test" });
    }
}