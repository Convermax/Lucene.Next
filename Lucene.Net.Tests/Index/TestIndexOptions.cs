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
public class TestIndexOptions : LuceneTestCase
{
    public virtual void TestChangeIndexOptionsViaAddDocument()
    {
        foreach (IndexOptions from in IndexOptions.Values())
        {
            foreach (IndexOptions to in IndexOptions.Values())
            {
                DoTestChangeIndexOptionsViaAddDocument(from, to);
            }
        }
    }

    private void DoTestChangeIndexOptionsViaAddDocument(IndexOptions from, IndexOptions to)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType ft1 = new FieldType(TextField.TYPE_STORED);
        ft1.SetIndexOptions(from);
        w.AddDocument(Collections.Singleton(new Org.Apache.Lucene.Document.Field("foo", "bar", ft1)));
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(to);
        if (from == to)
        {
            // no exception
            w.AddDocument(Collections.Singleton(new Org.Apache.Lucene.Document.Field("foo", "bar", ft2)));
        }
        else
        {
            ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(Collections.Singleton(new Org.Apache.Lucene.Document.Field("foo", "bar", ft2)))));
            AssertEquals("Inconsistency of field data structures across documents for field [foo] of doc [1]." + " index options: expected '" + from + "', but it has '" + to + "'.", e.GetMessage());
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestChangeIndexOptionsViaAddIndexesCodecReader()
    {
        foreach (IndexOptions from in IndexOptions.Values())
        {
            foreach (IndexOptions to in IndexOptions.Values())
            {
                DoTestChangeIndexOptionsAddIndexesCodecReader(from, to);
            }
        }
    }

    private void DoTestChangeIndexOptionsAddIndexesCodecReader(IndexOptions from, IndexOptions to)
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        FieldType ft1 = new FieldType(TextField.TYPE_STORED);
        ft1.SetIndexOptions(from);
        w1.AddDocument(Collections.Singleton(new Org.Apache.Lucene.Document.Field("foo", "bar", ft1)));
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig());
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(to);
        w2.AddDocument(Collections.Singleton(new Org.Apache.Lucene.Document.Field("foo", "bar", ft2)));
        using (CodecReader cr = (CodecReader)(GetOnlyLeafReader(DirectoryReader.Open(w2))))
        {
            if (from == to)
            {
                // no exception
                w1.AddIndexes(cr);
                w1.ForceMerge(1);
                using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w1)))
                {
                    IndexOptions expected = from == IndexOptions.NONE ? to : from;
                    AssertEquals(expected, r.GetFieldInfos().FieldInfo("foo").GetIndexOptions());
                }
            }
            else
            {
                ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => w1.AddIndexes(cr)));
                AssertEquals("cannot change field \"foo\" from index options=" + from + " to inconsistent index options=" + to, e.GetMessage());
            }
        }

        IOUtils.Dispose(w1, w2, dir1, dir2);
    }

    public virtual void TestChangeIndexOptionsViaAddIndexesDirectory()
    {
        foreach (IndexOptions from in IndexOptions.Values())
        {
            foreach (IndexOptions to in IndexOptions.Values())
            {
                DoTestChangeIndexOptionsAddIndexesDirectory(from, to);
            }
        }
    }

    private void DoTestChangeIndexOptionsAddIndexesDirectory(IndexOptions from, IndexOptions to)
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        FieldType ft1 = new FieldType(TextField.TYPE_STORED);
        ft1.SetIndexOptions(from);
        w1.AddDocument(Collections.Singleton(new Org.Apache.Lucene.Document.Field("foo", "bar", ft1)));
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig());
        FieldType ft2 = new FieldType(TextField.TYPE_STORED);
        ft2.SetIndexOptions(to);
        w2.AddDocument(Collections.Singleton(new Org.Apache.Lucene.Document.Field("foo", "bar", ft2)));
        w2.Dispose();
        if (from == to)
        {
            // no exception
            w1.AddIndexes(dir2);
            w1.ForceMerge(1);
            using (LeafReader r = GetOnlyLeafReader(DirectoryReader.Open(w1)))
            {
                IndexOptions expected = from == IndexOptions.NONE ? to : from;
                AssertEquals(expected, r.GetFieldInfos().FieldInfo("foo").GetIndexOptions());
            }
        }
        else
        {
            ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => w1.AddIndexes(dir2)));
            AssertEquals("cannot change field \"foo\" from index options=" + from + " to inconsistent index options=" + to, e.GetMessage());
        }

        IOUtils.Dispose(w1, dir1, dir2);
    }
}