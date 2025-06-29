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

namespace Lucene.Analysis.Tr;
public class TestApostropheFilter : BaseTokenStreamTestCase
{
    public virtual void DoTestApostropheFilter()
    {
        TokenStream stream = WhitespaceMockTokenizer("Türkiye'de 2003'te Van Gölü'nü gördüm");
        stream = new TurkishLowerCaseFilter(stream);
        stream = new ApostropheFilter(stream);
        AssertTokenStreamContents(stream, new string[] { "türkiye", "2003", "van", "gölü", "gördüm" });
    }
}