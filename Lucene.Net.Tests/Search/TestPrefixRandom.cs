using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestPrefixRandom : LuceneTestCase
{
    private IndexSearcher searcher;
    private IndexReader reader;
    private Org.Apache.Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = NewStringField("field", "", Field.Store.NO);
        doc.Add(field);
        int num = AtLeast(1000);
        for (int i = 0; i < num; i++)
        {
            field.SetStringValue(TestUtil.RandomUnicodeString(Random(), 10));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// a stupid prefix query that just blasts thru the terms
    /// </summary>
    private class DumbPrefixQuery : MultiTermQuery
    {
        private readonly BytesRef prefix;
        internal DumbPrefixQuery(Term term) : base(term.Field(), CONSTANT_SCORE_BLENDED_REWRITE)
        {
            prefix = term.Bytes();
        }

        protected override Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
        {
            return new SimplePrefixTermsEnum(terms.GetEnumerator(), prefix);
        }

        private class SimplePrefixTermsEnum : FilteredTermsEnum
        {
            private readonly BytesRef prefix;
            private SimplePrefixTermsEnum(Org.Apache.Lucene.Index.TermsEnum tenum, BytesRef prefix) : base(tenum)
            {
                this.prefix = prefix;
                SetInitialSeekTerm(new BytesRef(""));
            }

            protected override AcceptStatus Accept(BytesRef term)
            {
                return StringHelper.StartsWith(term, prefix) ? AcceptStatus.YES : AcceptStatus.NO;
            }
        }

        public override string ToString(string field)
        {
            return field + ":" + prefix;
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(object obj)
        {
            if (base.Equals(obj) == false)
            {
                return false;
            }

            DumbPrefixQuery that = (DumbPrefixQuery)(obj);
            return prefix.Equals(that.prefix);
        }
    }

    /// <summary>
    /// test a bunch of random prefixes
    /// </summary>
    public virtual void TestPrefixes()
    {
        int num = AtLeast(100);
        for (int i = 0; i < num; i++)
            AssertSame(TestUtil.RandomUnicodeString(Random(), 5));
    }

    /// <summary>
    /// check that the # of hits is the same as from a very simple prefixquery implementation.
    /// </summary>
    private void AssertSame(string prefix)
    {
        PrefixQuery smart = new PrefixQuery(new Term("field", prefix));
        DumbPrefixQuery dumb = new DumbPrefixQuery(new Term("field", prefix));
        TopDocs smartDocs = searcher.Search(smart, 25);
        TopDocs dumbDocs = searcher.Search(dumb, 25);
        CheckHits.CheckEqual(smart, smartDocs.scoreDocs, dumbDocs.scoreDocs);
    }
}