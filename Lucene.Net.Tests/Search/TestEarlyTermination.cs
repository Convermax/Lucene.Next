using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestEarlyTermination : LuceneTestCase
{
    internal Org.Apache.Lucene.Store.Directory dir;
    internal RandomIndexWriter writer;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        writer = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            writer.AddDocument(new Org.Apache.Lucene.Document.Document());
            if (Rarely())
            {
                writer.Commit();
            }
        }
    }

    public override void TearDown()
    {
        base.TearDown();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestEarlyTermination()
    {
        int iters = AtLeast(5);
        IndexReader reader = writer.GetReader();
        for (int i = 0; i < iters; ++i)
        {
            IndexSearcher searcher = NewSearcher(reader);
            searcher.Search(new MatchAllDocsQuery(), new AnonymousCollectorManager());
        }

        reader.Dispose();
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        internal bool collectionTerminated = true;
        public override void Collect(int doc)
        {
            AssertFalse(collectionTerminated);
            if (Rarely())
            {
                collectionTerminated = true;
                throw new CollectionTerminatedException();
            }
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            if (Random().NextBoolean())
            {
                collectionTerminated = true;
                throw new CollectionTerminatedException();
            }
            else
            {
                collectionTerminated = false;
            }
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector();
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
        {
            return null;
        }
    }
}