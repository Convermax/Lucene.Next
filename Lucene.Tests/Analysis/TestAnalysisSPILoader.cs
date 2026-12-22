using Lucene.Analysis.Standard;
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

namespace Lucene.Analysis;
public class TestAnalysisSPILoader : LuceneTestCase
{
    private Dictionary<string, string> VersionArgOnly()
    {
        return new AnonymousDictionary();
    }

    private sealed class AnonymousDictionary : Dictionary<string, string>
    {
        internal AnonymousDictionary()
        {
            this.Put("luceneMatchVersion", Util.Version.LATEST.ToString());
        }
    }

    public virtual void TestLookupTokenizer()
    {
        AssertSame(typeof(StandardTokenizerFactory), TokenizerFactory.ForName("Standard", VersionArgOnly()).GetType());
        AssertSame(typeof(StandardTokenizerFactory), TokenizerFactory.ForName("STANDARD", VersionArgOnly()).GetType());
        AssertSame(typeof(StandardTokenizerFactory), TokenizerFactory.ForName("standard", VersionArgOnly()).GetType());
    }

    public virtual void TestBogusLookupTokenizer()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory.ForName("sdfsdfsdfdsfsdfsdf", new Dictionary<string, string>());
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory.ForName("!(**#$U*#$*", new Dictionary<string, string>());
        }));
    }

    public virtual void TestLookupTokenizerClass()
    {
        AssertSame(typeof(StandardTokenizerFactory), TokenizerFactory.LookupClass("Standard"));
        AssertSame(typeof(StandardTokenizerFactory), TokenizerFactory.LookupClass("STANDARD"));
        AssertSame(typeof(StandardTokenizerFactory), TokenizerFactory.LookupClass("standard"));
    }

    public virtual void TestBogusLookupTokenizerClass()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory.LookupClass("sdfsdfsdfdsfsdfsdf");
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory.LookupClass("!(**#$U*#$*");
        }));
    }

    public virtual void TestAvailableTokenizers()
    {
        AssertTrue(TokenizerFactory.AvailableTokenizers().Contains("standard"));
    }

    public virtual void TestLookupTokenFilter()
    {
        AssertSame(typeof(FakeTokenFilterFactory), TokenFilterFactory.ForName("Fake", VersionArgOnly()).GetType());
        AssertSame(typeof(FakeTokenFilterFactory), TokenFilterFactory.ForName("FAKE", VersionArgOnly()).GetType());
        AssertSame(typeof(FakeTokenFilterFactory), TokenFilterFactory.ForName("fake", VersionArgOnly()).GetType());
    }

    public virtual void TestBogusLookupTokenFilter()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory.ForName("sdfsdfsdfdsfsdfsdf", new Dictionary<string, string>());
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory.ForName("!(**#$U*#$*", new Dictionary<string, string>());
        }));
    }

    public virtual void TestLookupTokenFilterClass()
    {
        AssertSame(typeof(FakeTokenFilterFactory), TokenFilterFactory.LookupClass("Fake"));
        AssertSame(typeof(FakeTokenFilterFactory), TokenFilterFactory.LookupClass("FAKE"));
        AssertSame(typeof(FakeTokenFilterFactory), TokenFilterFactory.LookupClass("fake"));
    }

    public virtual void TestBogusLookupTokenFilterClass()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory.LookupClass("sdfsdfsdfdsfsdfsdf");
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory.LookupClass("!(**#$U*#$*");
        }));
    }

    public virtual void TestAvailableTokenFilters()
    {
        AssertTrue(TokenFilterFactory.AvailableTokenFilters().Contains("fake"));
    }

    public virtual void TestLookupCharFilter()
    {
        AssertSame(typeof(FakeCharFilterFactory), CharFilterFactory.ForName("Fake", VersionArgOnly()).GetType());
        AssertSame(typeof(FakeCharFilterFactory), CharFilterFactory.ForName("FAKE", VersionArgOnly()).GetType());
        AssertSame(typeof(FakeCharFilterFactory), CharFilterFactory.ForName("fake", VersionArgOnly()).GetType());
    }

    public virtual void TestBogusLookupCharFilter()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory.ForName("sdfsdfsdfdsfsdfsdf", new Dictionary<string, string>());
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory.ForName("!(**#$U*#$*", new Dictionary<string, string>());
        }));
    }

    public virtual void TestLookupCharFilterClass()
    {
        AssertSame(typeof(FakeCharFilterFactory), CharFilterFactory.LookupClass("Fake"));
        AssertSame(typeof(FakeCharFilterFactory), CharFilterFactory.LookupClass("FAKE"));
        AssertSame(typeof(FakeCharFilterFactory), CharFilterFactory.LookupClass("fake"));
    }

    public virtual void TestBogusLookupCharFilterClass()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory.LookupClass("sdfsdfsdfdsfsdfsdf");
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory.LookupClass("!(**#$U*#$*");
        }));
    }

    public virtual void TestAvailableCharFilters()
    {
        AssertTrue(CharFilterFactory.AvailableCharFilters().Contains("fake"));
    }
}