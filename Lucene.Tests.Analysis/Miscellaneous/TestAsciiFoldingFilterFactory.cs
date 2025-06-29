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
public class TestAsciiFoldingFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestMultiTermAnalysis()
    {
        TokenFilterFactory factory = new ASCIIFoldingFilterFactory(Collections.EmptyMap<string, string>().ToDictionary());
        TokenStream stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete" });
        stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Normalize(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete" });
        factory = new ASCIIFoldingFilterFactory(new Dictionary<string, string>(Collections.SingletonMap("preserveOriginal", "true")));
        stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete", "Été" });
        stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Normalize(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete" });
    }
}