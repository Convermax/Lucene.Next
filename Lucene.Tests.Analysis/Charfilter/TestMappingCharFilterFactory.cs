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

namespace Lucene.Analysis.Charfilter;
public class TestMappingCharFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestParseString()
    {
        MappingCharFilterFactory f = (MappingCharFilterFactory)(CharFilterFactory("Mapping"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.ParseString("\\");
        }));
        AssertEquals("unexpected escaped characters", "\\\"\n\t\r\b\f", f.ParseString("\\\\\\\"\\n\\t\\r\\b\\f"));
        AssertEquals("unexpected escaped characters", "A", f.ParseString("\\u0041"));
        AssertEquals("unexpected escaped characters", "AB", f.ParseString("\\u0041\\u0042"));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            f.ParseString("\\u000");
        }));
        // invalid hex number
        ExpectThrows<NumberFormatException>(typeof(NumberFormatException), (() =>
        {
            f.ParseString("\\u123x");
        }));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("Mapping", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}