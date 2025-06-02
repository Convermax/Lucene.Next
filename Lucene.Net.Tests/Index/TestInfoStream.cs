using Lucene.Document;
using Lucene.Store;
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
public class TestInfoStream : LuceneTestCase
{
    /// <summary>
    /// we shouldn't have test points unless we ask
    /// </summary>
    public virtual void TestTestPointsOff()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(null);
        iwc.SetInfoStream(new AnonymousInfoStream());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc);
        iw.AddDocument(new Lucene.Document.Document());
        iw.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousInfoStream : InfoStream
    {
        public override void Dispose()
        {
        }

        public override void Message(string component, string message)
        {
            AssertFalse("TP".Equals(component));
        }

        public override bool IsEnabled(string component)
        {
            AssertFalse("TP".Equals(component));
            return true;
        }
    }

    /// <summary>
    /// but they should work when we need
    /// </summary>
    public virtual void TestTestPointsOn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(null);
        AtomicBoolean seenTestPoint = new AtomicBoolean();
        iwc.SetInfoStream(new AnonymousInfoStream1());
        Lucene.Index.IndexWriter iw = new AnonymousLuceneIndexIndexWriter(dir, iwc);
        iw.AddDocument(new Lucene.Document.Document());
        iw.Dispose();
        dir.Dispose();
        AssertTrue(seenTestPoint.Get());
    }

    private sealed class AnonymousInfoStream1 : InfoStream
    {
        public override void Dispose()
        {
        }

        public override void Message(string component, string message)
        {
            if ("TP".Equals(component))
            {
                seenTestPoint.Set(true);
            }
        }

        public override bool IsEnabled(string component)
        {
            return true;
        }
    }

    private sealed class AnonymousLuceneIndexIndexWriter : Lucene.Index.IndexWriter
    {
        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }
}