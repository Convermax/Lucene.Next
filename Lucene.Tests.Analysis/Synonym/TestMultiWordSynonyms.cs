using Lucene.Analysis;
using Lucene.Tests.Analysis;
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
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Synonym;
public class TestMultiWordSynonyms : BaseTokenStreamFactoryTestCase
{
    public virtual void DoTestMultiWordSynonyms()
    {
        System.IO.TextReader reader = new System.IO.StringReader("a e");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Synonym", Version.LATEST, new StringMockResourceLoader("a b c,d"), "synonyms", "synonyms.txt").Create(stream);
        // This fails because ["e","e"] is the value of the token stream
        AssertTokenStreamContents(stream, new string[] { "a", "e" });
    }
}