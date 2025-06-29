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

namespace Lucene.Analysis.Miscellaneous;
public class TestKeepFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestInform()
    {
        ResourceLoader loader = new ClasspathResourceLoader(GetType());
        AssertTrue("loader is null and it shouldn't be", loader != null);
        KeepWordFilterFactory factory = (KeepWordFilterFactory)(TokenFilterFactory("KeepWord", "words", "keep-1.txt", "ignoreCase", "true"));
        CharArraySet words = factory.GetWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 2, words.Count() == 2);
        factory = (KeepWordFilterFactory)(TokenFilterFactory("KeepWord", "words", "keep-1.txt, keep-2.txt", "ignoreCase", "true"));
        words = factory.GetWords();
        AssertTrue("words is null and it shouldn't be", words != null);
        AssertTrue("words Size: " + words.Count() + " is not: " + 4, words.Count() == 4);
        factory = (KeepWordFilterFactory)(TokenFilterFactory("KeepWord", "words", "keep-snowball.txt", "format", "snowball", "ignoreCase", "true"));
        words = factory.GetWords();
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
        factory = (KeepWordFilterFactory)(TokenFilterFactory("KeepWord"));
        AssertTrue(factory.GetWords() == null);
        AssertEquals(false, factory.IsIgnoreCase());
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("KeepWord", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
