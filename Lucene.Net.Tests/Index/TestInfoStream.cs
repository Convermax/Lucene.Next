using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestInfoStream : LuceneTestCase
{
    /// <summary>
    /// we shouldn't have test points unless we ask
    /// </summary>
    public virtual void TestTestPointsOff()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        iwc.SetInfoStream(new AnonymousInfoStream());
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        AtomicBoolean seenTestPoint = new AtomicBoolean();
        iwc.SetInfoStream(new AnonymousInfoStream1());
        Org.Apache.Lucene.Index.IndexWriter iw = new AnonymousOrgApacheLuceneIndexIndexWriter(dir, iwc);
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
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

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }
}