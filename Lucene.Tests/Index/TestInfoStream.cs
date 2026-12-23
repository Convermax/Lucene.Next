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
using Lucene.Index;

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
        iwc.SetInfoStream(new AnonymousInfoStream1(seenTestPoint));
        Lucene.Index.IndexWriter iw = new AnonymousLuceneIndexIndexWriter(dir, iwc);
        iw.AddDocument(new Lucene.Document.Document());
        iw.Dispose();
        dir.Dispose();
        AssertTrue(seenTestPoint.Get());
    }

    private sealed class AnonymousInfoStream1 : InfoStream
    {
        private AtomicBoolean seenTestPoint;

        public AnonymousInfoStream1(AtomicBoolean seenTestPoint)
        {
            this.seenTestPoint = seenTestPoint;
        }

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
        public AnonymousLuceneIndexIndexWriter(Store.Directory d, IndexWriterConfig conf) : base(d, conf)
        {
        }

        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }

    public virtual void TestMergeSmallIndex()
    {
        // examine info stream output from IW, MP, MS
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(null);
        HashSet<string> components = Set.Of("IW", "MP", "MS", "BD", "BU");
        IList<string> infoStream = Collections.SynchronizedList(new List<string>());
        iwc.SetInfoStream(new AnonymousInfoStream2(components, infoStream));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            iw.AddDocument(new Lucene.Document.Document());
            iw.Commit();
            iw.AddDocument(new Lucene.Document.Document());
            iw.AddDocument(new Lucene.Document.Document());
            using (IndexReader reader = DirectoryReader.Open(iw))
            {
                AssertTrue(iw.TryDeleteDocument(reader, 2) > 0);
            }

            iw.Commit();
            iw.ForceMerge(1);
        }

        bool foundInit = false;
        int flushedCount = 0;
        int mergedCount = 0;
        lock (infoStream)
        {
            foreach (string message in infoStream)
            {
                // we don't want to be printing full diagnostics every time a segment is mentioned in the
                // log, only when it is first flushed
                if (message.Contains("diagnostics"))
                {
                    if (message.StartsWith("[IW] publishFlushedSegment"))
                    {
                        flushedCount++;
                    }
                    else if (message.StartsWith("[IW] merged new segment"))
                    {
                        mergedCount++;
                    }
                    else
                    {
                        Fail("message contains diagnostics: " + message);
                    }
                }

                if (message.Contains("init segments"))
                {
                    AssertEquals("[IW] init segments: \n", message);
                    foundInit = true;
                } // System.out.print(message);
            }

            AssertTrue("init message not found", foundInit);
            AssertEquals(2, flushedCount);
            AssertEquals(1, mergedCount);
        }
    }

    private sealed class AnonymousInfoStream2 : InfoStream
    {
        private readonly HashSet<string> components;
        private readonly IList<string> infoStream;

        public AnonymousInfoStream2(HashSet<string> components, IList<string> infoStream)
        {
            this.components = components;
            this.infoStream = infoStream;
        }

        public override void Dispose()
        {
        }

        public override void Message(string component, string message)
        {
            if (components.Contains(component))
            {
                infoStream.Add(String.Format(Locale.ROOT, "[{0}] {1}\n", component, message));
            }
        }

        public override bool IsEnabled(string component)
        {
            return components.Contains(component);
        }
    }
}