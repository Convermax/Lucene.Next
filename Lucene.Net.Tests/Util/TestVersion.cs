using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util;
public class TestVersion : LuceneTestCase
{
    public virtual void TestOnOrAfter()
    {
        foreach (Org.Apache.Lucene.Document.Field field in typeof(Org.Apache.Lucene.Util.Version).GetDeclaredFields())
        {
            if (Modifier.IsStatic(field.GetModifiers()) && field.GetType() == typeof(Org.Apache.Lucene.Util.Version))
            {
                Org.Apache.Lucene.Util.Version v = (Org.Apache.Lucene.Util.Version)(field[typeof(Org.Apache.Lucene.Util.Version)]);
                AssertTrue("LATEST must be always onOrAfter(" + v + ")", Version.LATEST.OnOrAfter(v));
            }
        }

        AssertTrue(Version.LUCENE_11_0_0.OnOrAfter(Version.FromBits(9, 0, 0)));
        AssertTrue(Version.LUCENE_11_0_0.OnOrAfter(Version.LUCENE_10_0_0));
        AssertTrue(Version.LUCENE_11_0_0.OnOrAfter(Version.LUCENE_10_1_0));
    }

    public virtual void TestToString()
    {
        AssertEquals("9.0.0", Version.FromBits(9, 0, 0).ToString());
        AssertEquals("10.0.0", Version.LUCENE_10_0_0.ToString());
        AssertEquals("10.1.0", Version.LUCENE_10_1_0.ToString());
        AssertEquals("11.0.0", Version.LUCENE_11_0_0.ToString());
    }

    public virtual void TestParseLeniently()
    {
        AssertEquals(Version.LUCENE_11_0_0, Version.ParseLeniently("11.0"));
        AssertEquals(Version.LUCENE_11_0_0, Version.ParseLeniently("11.0.0"));
        AssertEquals(Version.LUCENE_11_0_0, Version.ParseLeniently("LUCENE_11_0"));
        AssertEquals(Version.LUCENE_11_0_0, Version.ParseLeniently("LUCENE_11_0_0"));
        AssertEquals(Version.LUCENE_10_0_0, Version.ParseLeniently("10.0"));
        AssertEquals(Version.LUCENE_10_0_0, Version.ParseLeniently("10.0.0"));
        AssertEquals(Version.LUCENE_10_0_0, Version.ParseLeniently("LUCENE_10_0"));
        AssertEquals(Version.LUCENE_10_0_0, Version.ParseLeniently("LUCENE_10_0_0"));
        AssertEquals(Version.LATEST, Version.ParseLeniently("LATEST"));
        AssertEquals(Version.LATEST, Version.ParseLeniently("latest"));
        AssertEquals(Version.LATEST, Version.ParseLeniently("LUCENE_CURRENT"));
        AssertEquals(Version.LATEST, Version.ParseLeniently("lucene_current"));
    }

    public virtual void TestParseLenientlyExceptions()
    {
        ParseException expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.ParseLeniently("LUCENE");
        }));
        AssertTrue(expected.GetMessage().Contains("LUCENE"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.ParseLeniently("LUCENE_610");
        }));
        AssertTrue(expected.GetMessage().Contains("LUCENE_610"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.ParseLeniently("LUCENE61");
        }));
        AssertTrue(expected.GetMessage().Contains("LUCENE61"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.ParseLeniently("LUCENE_7.0.0");
        }));
        AssertTrue(expected.GetMessage().Contains("LUCENE_7.0.0"));
    }

    public virtual void TestParseLenientlyOnAllConstants()
    {
        bool atLeastOne = false;
        foreach (Org.Apache.Lucene.Document.Field field in typeof(Org.Apache.Lucene.Util.Version).GetDeclaredFields())
        {
            if (Modifier.IsStatic(field.GetModifiers()) && field.GetType() == typeof(Org.Apache.Lucene.Util.Version))
            {
                atLeastOne = true;
                Org.Apache.Lucene.Util.Version v = (Org.Apache.Lucene.Util.Version)(field[typeof(Org.Apache.Lucene.Util.Version)]);
                AssertEquals(v, Version.ParseLeniently(v.ToString()));
                AssertEquals(v, Version.ParseLeniently(field.GetName()));
                AssertEquals(v, Version.ParseLeniently(field.GetName().ToLowerCase(Locale.ROOT)));
            }
        }

        AssertTrue(atLeastOne);
    }

    public virtual void TestParse()
    {
        AssertEquals(Version.LUCENE_10_0_0, Version.Parse("10.0.0"));
        AssertEquals(Version.LUCENE_11_0_0, Version.Parse("11.0.0"));
        // Version does not pass judgement on the major version:
        AssertEquals(1, Version.Parse("1.0").major);
        AssertEquals(7, Version.Parse("7.0.0").major);
    }

    public virtual void TestForwardsCompatibility()
    {
        AssertTrue(Version.Parse("11.10.20").OnOrAfter(Version.LUCENE_11_0_0));
        AssertTrue(Version.Parse("10.10.20").OnOrAfter(Version.LUCENE_10_0_0));
        AssertTrue(Version.Parse("9.10.20").OnOrAfter(Version.FromBits(9, 0, 0)));
    }

    public virtual void TestParseExceptions()
    {
        ParseException expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("LUCENE_7_0_0");
        }));
        AssertTrue(expected.GetMessage().Contains("LUCENE_7_0_0"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.256");
        }));
        AssertTrue(expected.GetMessage().Contains("7.256"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.-1");
        }));
        AssertTrue(expected.GetMessage().Contains("7.-1"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.1.256");
        }));
        AssertTrue(expected.GetMessage().Contains("7.1.256"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.1.-1");
        }));
        AssertTrue(expected.GetMessage().Contains("7.1.-1"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.1.1.3");
        }));
        AssertTrue(expected.GetMessage().Contains("7.1.1.3"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.1.1.-1");
        }));
        AssertTrue(expected.GetMessage().Contains("7.1.1.-1"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.1.1.1");
        }));
        AssertTrue(expected.GetMessage().Contains("7.1.1.1"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.1.1.2");
        }));
        AssertTrue(expected.GetMessage().Contains("7.1.1.2"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.0.0.0");
        }));
        AssertTrue(expected.GetMessage().Contains("7.0.0.0"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7.0.0.1.42");
        }));
        AssertTrue(expected.GetMessage().Contains("7.0.0.1.42"));
        expected = ExpectThrows(typeof(ParseException), (() =>
        {
            Version.Parse("7..0.1");
        }));
        AssertTrue(expected.GetMessage().Contains("7..0.1"));
    }

    public virtual void TestDeprecations()
    {
        // all but the latest version should be deprecated
        bool atLeastOne = false;
        foreach (Org.Apache.Lucene.Document.Field field in typeof(Org.Apache.Lucene.Util.Version).GetDeclaredFields())
        {
            if (Modifier.IsStatic(field.GetModifiers()) && field.GetType() == typeof(Org.Apache.Lucene.Util.Version))
            {
                atLeastOne = true;
                Org.Apache.Lucene.Util.Version v = (Org.Apache.Lucene.Util.Version)(field[typeof(Org.Apache.Lucene.Util.Version)]);
                bool dep = field.IsAnnotationPresent(typeof(Deprecated));
                if (v.Equals(Version.LATEST) && field.GetName().Equals("LUCENE_CURRENT") == false)
                {
                    AssertFalse(field.GetName() + " should not be deprecated", dep);
                }
                else
                {
                    AssertTrue(field.GetName() + " should be deprecated", dep);
                }
            }
        }

        AssertTrue(atLeastOne);
    }

    public virtual void TestNonFloatingPointCompliantVersionNumbers()
    {
        Org.Apache.Lucene.Util.Version version800 = Version.Parse("8.0.0");
        AssertTrue(Version.Parse("8.10.0").OnOrAfter(version800));
        AssertTrue(Version.Parse("8.10.0").OnOrAfter(Version.Parse("8.9.255")));
        AssertTrue(Version.Parse("8.128.0").OnOrAfter(version800));
        AssertTrue(Version.Parse("8.255.0").OnOrAfter(version800));
        Org.Apache.Lucene.Util.Version version400 = Version.Parse("4.0.0");
        AssertTrue(version800.OnOrAfter(version400));
        AssertTrue(Version.Parse("8.128.0").OnOrAfter(version400));
        AssertFalse(version400.OnOrAfter(version800));
    }

    public virtual void TestLatestVersionCommonBuild()
    {
        // common-build.xml sets 'tests.LUCENE_VERSION', if not, we skip this test!
        string commonBuildVersion = System.GetProperty("tests.LUCENE_VERSION");
        AssumeTrue("Null 'tests.LUCENE_VERSION' test property. You should run the tests with the official Lucene build file", commonBuildVersion != null);
        AssertEquals("Version.LATEST does not match the one given in tests.LUCENE_VERSION property", Version.LATEST.ToString(), commonBuildVersion);
    }

    public virtual void TestEqualsHashCode()
    {
        Random random = Random();
        string version = "" + (4 + random.NextInt(1)) + "." + random.NextInt(10) + "." + random.NextInt(10);
        Org.Apache.Lucene.Util.Version v1 = Version.ParseLeniently(version);
        Org.Apache.Lucene.Util.Version v2 = Version.ParseLeniently(version);
        AssertEquals(v1.GetHashCode(), v2.GetHashCode());
        AssertEquals(v1, v2);
        int iters = 10 + random.NextInt(20);
        for (int i = 0; i < iters; i++)
        {
            string v = "" + (4 + random.NextInt(1)) + "." + random.NextInt(10) + "." + random.NextInt(10);
            if (v.Equals(version))
            {
                AssertEquals(Version.ParseLeniently(v).GetHashCode(), v1.GetHashCode());
                AssertEquals(Version.ParseLeniently(v), v1);
            }
            else
            {
                AssertFalse(Version.ParseLeniently(v).Equals(v1));
            }
        }
    }
}