using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Cjk;
public class TestCJKBigramFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestDefaults()
    {
        System.IO.TextReader reader = new System.IO.StringReader("多くの学生が試験に落ちた。");
        TokenStream stream = TokenizerFactory("standard").Create();
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("CJKBigram").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "多く", "くの", "の学", "学生", "生が", "が試", "試験", "験に", "に落", "落ち", "ちた" });
    }

    public virtual void TestHanOnly()
    {
        System.IO.TextReader reader = new System.IO.StringReader("多くの学生が試験に落ちた。");
        TokenStream stream = TokenizerFactory("standard").Create();
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("CJKBigram", "hiragana", "false").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "多", "く", "の", "学生", "が", "試験", "に", "落", "ち", "た" });
    }

    public virtual void TestHanOnlyUnigrams()
    {
        System.IO.TextReader reader = new System.IO.StringReader("多くの学生が試験に落ちた。");
        TokenStream stream = TokenizerFactory("standard").Create();
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("CJKBigram", "hiragana", "false", "outputUnigrams", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "多", "く", "の", "学", "学生", "生", "が", "試", "試験", "験", "に", "落", "ち", "た" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("CJKBigram", "bogusArg", "bogusValue");
        }));
    }
}