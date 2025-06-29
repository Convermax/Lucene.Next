using Lucene.Analysis;
using Lucene.Analysis.Core;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestProtectedTermFilter : BaseTokenStreamTestCase
{
    public virtual void TestBasic()
    {
        CannedTokenStream cts = new CannedTokenStream(new Token("Alice", 1, 0, 5), new Token("Bob", 1, 6, 9), new Token("Clara", 1, 10, 15), new Token("David", 1, 16, 21));
        CharArraySet protectedTerms = new CharArraySet(5, true);
        protectedTerms.Add("bob");
        TokenStream ts = new ProtectedTermFilter(protectedTerms, cts, s => new LowerCaseFilter(s));
        AssertTokenStreamContents(ts, new string[] { "alice", "Bob", "clara", "david" });
    }
}