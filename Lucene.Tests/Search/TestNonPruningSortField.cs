using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Search;
public class TestNonPruningSortField : LuceneTestCase
{
    public virtual void TestEqualsHashCodeToString()
    {
        SortField plain = new SortField("f", SortField.Type.LONG, true);
        SortField wrapped = SortField.WithoutPruning(plain);
        AssertEquals(wrapped, SortField.WithoutPruning(new SortField("f", SortField.Type.LONG, true)));
        AssertEquals(wrapped.GetHashCode(), SortField.WithoutPruning(plain).GetHashCode());
        AssertNotEquals(wrapped, plain);
        AssertNotEquals(plain, wrapped);
        AssertSame(wrapped, SortField.WithoutPruning(wrapped));
        AssertTrue(wrapped.ToString().Contains("no pruning"));
        AssertEquals("f", wrapped.GetField());
        AssertEquals(SortField.Type.LONG, wrapped.GetType());
        AssertTrue(wrapped.GetReverse());
    }

    public virtual void TestCannotBeIndexSort()
    {
        SortField plain = new SortField("f", SortField.Type.LONG);
        SortField wrapped = SortField.WithoutPruning(plain);
        AssertNotNull(plain.GetIndexSorter());
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => wrapped.GetIndexSorter());
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => new Lucene.Index.IndexWriterConfig().SetIndexSort(new Sort(wrapped)));
    }

    public virtual void TestRewrite()
    {
        SortField plain = new SortField("f", SortField.Type.LONG);
        SortField wrapped = SortField.WithoutPruning(plain);
        AssertSame(wrapped, wrapped.Rewrite(null));
    }

    public virtual void TestSortsSameAsDelegate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, new Lucene.Index.IndexWriterConfig()))
        {
            for (int i = 0; i < 200; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NumericDocValuesField.IndexedField("f", Random().NextInt(50)));
                w.AddDocument(doc);
            }
        }

        using (DirectoryReader reader = DirectoryReader.Open(dir))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            SortField plain = new SortField("f", SortField.Type.LONG);
            TopDocs expected = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, new Sort(plain));
            TopDocs actual = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, new Sort(SortField.WithoutPruning(plain)));
            AssertEquals(expected.scoreDocs.Length, actual.scoreDocs.Length);
            for (int i = 0; i < expected.scoreDocs.Length; i++)
            {
                AssertEquals(expected.scoreDocs[i].doc, actual.scoreDocs[i].doc);
            }
            // merging per-shard results works with the wrapper
            TopFieldDocs shard = searcher.Search(MatchAllDocsQuery.INSTANCE, 10, new Sort(SortField.WithoutPruning(plain)));
            TopDocs merged = TopDocs.Merge(new Sort(SortField.WithoutPruning(plain)), 10, new TopFieldDocs[] { shard });
            AssertEquals(10, merged.scoreDocs.Length);
        }

        IOUtils.Dispose(dir);
    }
}
