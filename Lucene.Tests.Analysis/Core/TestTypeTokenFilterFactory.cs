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

namespace Lucene.Analysis.Core;
public class TestTypeTokenFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestInform()
    {
        TypeTokenFilterFactory factory = (TypeTokenFilterFactory)(TokenFilterFactory("Type", "types", "stoptypes-1.txt"));
        HashSet<string> types = factory.GetStopTypes();
        AssertTrue("types is null and it shouldn't be", types != null);
        AssertTrue("types Size: " + types.Count + " is not: " + 2, types.Count == 2);
        factory = (TypeTokenFilterFactory)(TokenFilterFactory("Type", "types", "stoptypes-1.txt, stoptypes-2.txt", "useWhitelist", "true"));
        types = factory.GetStopTypes();
        AssertTrue("types is null and it shouldn't be", types != null);
        AssertTrue("types Size: " + types.Count + " is not: " + 4, types.Count == 4);
    }

    public virtual void TestCreationWithBlackList()
    {
        TokenFilterFactory factory = TokenFilterFactory("Type", "types", "stoptypes-1.txt, stoptypes-2.txt");
        CannedTokenStream input = new CannedTokenStream();
        factory.Create(input);
    }

    public virtual void TestCreationWithWhiteList()
    {
        TokenFilterFactory factory = TokenFilterFactory("Type", "types", "stoptypes-1.txt, stoptypes-2.txt", "useWhitelist", "true");
        CannedTokenStream input = new CannedTokenStream();
        factory.Create(input);
    }

    public virtual void TestMissingTypesParameter()
    {
        // not supplying 'types' parameter should cause an IllegalArgumentException
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Type");
        }));
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Type", "types", "stoptypes-1.txt", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}