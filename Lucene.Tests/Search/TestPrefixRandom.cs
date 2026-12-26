using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestPrefixRandom : LuceneTestCase
{
    private IndexSearcher searcher;
    private IndexReader reader;
    private Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false));
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 50, 1000);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        Field field = NewStringField("field", "", Field.Store.No);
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

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// a stupid prefix query that just blasts thru the terms
    /// </summary>
    private class DumbPrefixQuery : MultiTermQuery
    {
        private readonly BytesRef prefix;
        internal DumbPrefixQuery(Term term) : base(term.Field, ConstantScoreBlendedRewrite)
        {
            prefix = term.Bytes;
        }

        protected internal override TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
        {
            return new SimplePrefixTermsEnum(terms.GetIterator(), prefix);
        }

        private class SimplePrefixTermsEnum : FilteredTermsEnum
        {
            private readonly BytesRef prefix;
            public SimplePrefixTermsEnum(TermsEnum tenum, BytesRef prefix) : base(tenum)
            {
                this.prefix = prefix;
                SetInitialSeekTerm(new BytesRef(""));
            }

            protected override AcceptStatus Accept(BytesRef term)
            {
                return StringHelper.StartsWith(term, prefix) ? AcceptStatus.Yes : AcceptStatus.No;
            }
        }

        public override string ToString(string field)
        {
            return field + ":" + prefix;
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query obj)
        {
            if (base.Equals(obj) == false)
            {
                return false;
            }

            DumbPrefixQuery that = (DumbPrefixQuery)obj;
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
        CheckHits.CheckEqual(smart, smartDocs.ScoreDocs, dumbDocs.ScoreDocs);
    }
}
