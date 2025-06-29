using Lucene.Analysis;
using Lucene.Analysis.En;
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
public class TestStopFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestInform()
    {
        ResourceLoader loader = new ClasspathResourceLoader(GetType());
        AssertTrue("loader is null and it shouldn't be", loader != null);
        StopFilterFactory factory = (StopFilterFactory)(TokenFilterFactory("Stop", "words", "stop-1.txt", "ignoreCase", "true"));
        CharArraySet words = factory.GetStopWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 2, words.Count() == 2);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        factory = (StopFilterFactory)(TokenFilterFactory("Stop", "words", "stop-1.txt, stop-2.txt", "ignoreCase", "true"));
        words = factory.GetStopWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 4, words.Count() == 4);
        AssertTrue(factory.IsIgnoreCase() + " does not equal: " + true, factory.IsIgnoreCase() == true);
        factory = (StopFilterFactory)(TokenFilterFactory("Stop", "words", "stop-snowball.txt", "format", "snowball", "ignoreCase", "true"));
        words = factory.GetStopWords();
        AssertEquals(8, words.Count);
        AssertTrue(words.Contains("he"));
        AssertTrue(words.Contains("him"));
        AssertTrue(words.Contains("his"));
        AssertTrue(words.Contains("himself"));
        AssertTrue(words.Contains("she"));
        AssertTrue(words.Contains("her"));
        AssertTrue(words.Contains("hers"));
        AssertTrue(words.Contains("herself"));
        // defaults
        factory = (StopFilterFactory)(TokenFilterFactory("Stop"));
        AssertEquals(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET, factory.GetStopWords());
        AssertEquals(false, factory.IsIgnoreCase());
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Stop", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusFormats()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Stop", "words", "stop-snowball.txt", "format", "bogus");
        }));
        string msg = expected.GetMessage();
        AssertTrue(msg, msg.Contains("Unknown"));
        AssertTrue(msg, msg.Contains("format"));
        AssertTrue(msg, msg.Contains("bogus"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Stop", "format", "bogus");
        }));
        msg = expected.GetMessage();
        AssertTrue(msg, msg.Contains("can not be specified"));
        AssertTrue(msg, msg.Contains("format"));
        AssertTrue(msg, msg.Contains("bogus"));
    }
}
