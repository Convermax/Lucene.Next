using Lucene.Tests.Util;
using Org.Xml.Sax;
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

namespace Lucene.Analysis.Compound.Hyphenation;
public class TestPatternParser : LuceneTestCase
{
    public virtual void TestExternalEntityIsNotExpanded()
    {
        string externalRef = this.GetType().GetResource("../compoundDictionary.txt").ToExternalForm();
        string evil = String.Format(Locale.ROOT, "            <?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n            <!DOCTYPE hyphenation-info [\r\n              <!ENTITY xxe SYSTEM \"{0}\">\r\n            ]>\r\n            <hyphenation-info>\r\n              <classes>aA</classes>\r\n              <patterns>&xxe;</patterns>\r\n            </hyphenation-info>\r\n            ", externalRef);
        PatternParser parser = new PatternParser(new HyphenationTree());
        var e = ExpectThrows(typeof(System.IO.IOException), (() => parser.Parse(new InputSource(new System.IO.StringReader(evil)))));
        AssertTrue(e.GetCause() is SAXException);
        AssertTrue(e.GetMessage().Contains("External Entity resolving unsupported"));
        AssertTrue(e.GetMessage().Contains(externalRef));
    }
}