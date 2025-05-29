using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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
public class TestFilterLeafReader : LuceneTestCase
{
    private class TestReader : FilterLeafReader
    {
        private class TestTerms : Org.Apache.Lucene.Index.FilterLeafReader.FilterTerms
        {
            internal TestTerms(Terms @in) : base(@in)
            {
            }

            public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
            {
                return new TestTermsEnum(base.GetEnumerator());
            }
        }

        private class TestTermsEnum : Org.Apache.Lucene.Index.FilterLeafReader.FilterTermsEnum
        {
            public TestTermsEnum(Org.Apache.Lucene.Index.TermsEnum @in) : base(@in)
            {
            }

            /// <summary>
            /// Scan for terms containing the letter 'e'.
            /// </summary>
            public override BytesRef Next()
            {
                BytesRef text;
                while ((text = @in.Next()) != null)
                {
                    if (text.Utf8ToString().IndexOf('e') != -1)
                        return text;
                }

                return null;
            }

            public override PostingsEnum Postings(PostingsEnum reuse, int flags)
            {
                return new TestPositions(base.Postings(reuse == null ? null : ((FilterPostingsEnum)(reuse)).@in, flags));
            }
        }

        /// <summary>
        /// Filter that only returns odd numbered documents.
        /// </summary>
        private class TestPositions : FilterPostingsEnum
        {
            public TestPositions(PostingsEnum @in) : base(@in)
            {
            }

            /// <summary>
            /// Scan for odd numbered documents.
            /// </summary>
            public override int NextDoc()
            {
                int doc;
                while ((doc = @in.NextDoc()) != NO_MORE_DOCS)
                {
                    if ((doc % 2) == 1)
                        return doc;
                }

                return NO_MORE_DOCS;
            }
        }

        public TestReader(LeafReader reader) : base(reader)
        {
        }

        public override Terms Terms(string field)
        {
            Terms terms = base.Terms(field);
            return terms == null ? null : new TestTerms(terms);
        }

        public override NumericDocValues GetNormValues(string field)
        {
            NumericDocValues ndv = base.GetNormValues(field);
            if (ndv == null)
            {
                return null;
            }

            FixedBitSet docsWithTerms = new FixedBitSet(MaxDoc());
            Org.Apache.Lucene.Index.TermsEnum termsEnum = Terms(field).GetEnumerator();
            PostingsEnum postings = null;
            while (termsEnum.Next() != null)
            {
                postings = termsEnum.Postings(postings, PostingsEnum.NONE);
                docsWithTerms.Or(postings);
            }

            return new AnonymousFilterNumericDocValues(ndv, docsWithTerms);
        }

        private sealed class AnonymousFilterNumericDocValues : FilterNumericDocValues
        {
            public override long LongValue()
            {
                return docsWithTerms[DocID()] ? base.LongValue() : 0L;
            }

            private readonly Org.Apache.Lucene.Index.NumericDocValues ndv;
            private readonly FixedBitSet docsWithTerms;
            public AnonymousFilterNumericDocValues(Org.Apache.Lucene.Index.NumericDocValues ndv, FixedBitSet docsWithTerms) : base(ndv)
            {
                this.ndv = ndv;
                this.docsWithTerms = docsWithTerms;
            }
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    /// <summary>
    /// Tests the IndexReader.getFieldNames implementation
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestFilterIndexReader()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("default", "one two", Field.Store.YES));
        writer.AddDocument(d1);
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("default", "one three", Field.Store.YES));
        writer.AddDocument(d2);
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("default", "two four", Field.Store.YES));
        writer.AddDocument(d3);
        writer.ForceMerge(1);
        writer.Dispose();
        Org.Apache.Lucene.Store.Directory target = NewDirectory();
        // We mess with the postings so this can fail:
        ((BaseDirectoryWrapper)(target)).SetCrossCheckTermVectorsOnClose(false);
        writer = new Org.Apache.Lucene.Index.IndexWriter(target, NewIndexWriterConfig(new MockAnalyzer(Random())));
        using (LeafReader reader = new TestReader(GetOnlyLeafReader(DirectoryReader.Open(directory))))
        {
            writer.AddIndexes(SlowCodecReaderWrapper.Wrap(reader));
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(target);
        Org.Apache.Lucene.Index.TermsEnum terms = MultiTerms.GetTerms(reader, "default").GetEnumerator();
        while (terms.Next() != null)
        {
            AssertTrue(terms.Term().Utf8ToString().IndexOf('e') != -1);
        }

        AssertEquals(TermsEnum.SeekStatus.FOUND, terms.SeekCeil(new BytesRef("one")));
        PostingsEnum positions = terms.Postings(null, PostingsEnum.ALL);
        while (positions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertTrue((positions.DocID() % 2) == 1);
        }

        reader.Dispose();
        directory.Dispose();
        target.Dispose();
    }

    private static void CheckOverrideMethods(Type clazz)
    {
        Type superClazz = clazz.GetSuperclass();
        foreach (Method m in superClazz.GetMethods())
        {
            int mods = m.GetModifiers();
            if (Modifier.IsStatic(mods) || Modifier.IsAbstract(mods) || Modifier.IsFinal(mods) || m.IsSynthetic() || m.GetName().Equals("attributes") || m.GetName().Equals("getStats"))
            {
                continue;
            }

            // The point of these checks is to ensure that methods that have a default
            // impl through other methods are not overridden. This makes the number of
            // methods to override to have a working impl minimal and prevents from some
            // traps: for example, think about having getCoreCacheKey delegate to the
            // filtered impl by default
            Method subM = clazz.GetMethod(m.GetName(), m.GetParameterTypes());
            if (subM.GetDeclaringClass() == clazz && m.GetDeclaringClass() != typeof(object) && m.GetDeclaringClass() != subM.GetDeclaringClass())
            {
                Fail(clazz + " overrides " + m + " although it has a default impl");
            }
        }
    }

    public virtual void TestOverrideMethods()
    {
        CheckOverrideMethods(typeof(FilterLeafReader));
        CheckOverrideMethods(typeof(FilterLeafReader.FilterFields));
        CheckOverrideMethods(typeof(FilterLeafReader.FilterTerms));
        CheckOverrideMethods(typeof(FilterLeafReader.FilterTermsEnum));
        CheckOverrideMethods(typeof(FilterLeafReader.FilterPostingsEnum));
    }

    public virtual void TestUnwrap()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader dr = w.GetReader();
        LeafReader r = dr.Leaves()[0].Reader();
        FilterLeafReader r2 = new AnonymousFilterLeafReader(r);
        AssertEquals(r, r2.GetDelegate());
        AssertEquals(r, FilterLeafReader.Unwrap(r2));
        w.Dispose();
        dr.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFilterLeafReader : FilterLeafReader
    {
        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }
}