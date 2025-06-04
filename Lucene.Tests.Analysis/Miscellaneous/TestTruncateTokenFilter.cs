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

namespace Lucene.Analysis.Miscellaneous;
public class TestTruncateTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestTruncating()
    {
        TokenStream stream = WhitespaceMockTokenizer("abcdefg 1234567 ABCDEFG abcde abc 12345 123");
        stream = new TruncateTokenFilter(stream, 5);
        AssertTokenStreamContents(stream, new string[] { "abcde", "12345", "ABCDE", "abcde", "abc", "12345", "123" });
    }

    [Test(expected: typeof(ArgumentException))]
    public virtual void TestNonPositiveLength()
    {
        new TruncateTokenFilter(WhitespaceMockTokenizer("length must be a positive number"), -48);
    }
}