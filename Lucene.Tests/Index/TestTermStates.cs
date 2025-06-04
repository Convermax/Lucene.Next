using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Index;
public class TestTermStates : LuceneTestCase
{
    public virtual void TestToStringOnNullTermState()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        IndexReader r = w.GetReader();
        IndexSearcher s = new IndexSearcher(r);
        TermStates states = TermStates.Build(s, new Term("foo", "bar"), Random().NextBoolean());
        AssertEquals("TermStates\n  state=null\n", states.ToString());
        IOUtils.Dispose(r, w, dir);
    }
}