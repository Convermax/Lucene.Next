using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

public class TestRegexpRandom2 : LuceneTestCase
{
    protected IndexSearcher searcher1;
    protected IndexSearcher searcher2;
    protected IndexSearcher searcher3;
    private IndexReader reader;
    private Directory dir;
    protected string fieldName;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        fieldName = Random().NextBoolean() ? "field" : ""; // sometimes use an empty string as field name
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false));
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 50, 1000);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        Field field = NewStringField(fieldName, "", Field.Store.No);
        doc.Add(field);
        Field dvField = new SortedDocValuesField(fieldName, NewBytesRef());
        doc.Add(dvField);
        IList<string> terms = new List<string>();
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            field.SetStringValue(s);
            dvField.SetBytesValue(NewBytesRef(s));
            terms.Add(s);
            writer.AddDocument(doc);
        }

        if (Verbose)
        {
            // utf16 order
            Collections.Sort(terms);
            JavaSystem.Out.Println("UTF16 order:");
            foreach (string s in terms)
            {
                JavaSystem.Out.Println("  " + UnicodeUtil.ToHexString(s));
            }
        }

        reader = writer.GetReader();
        searcher1 = NewSearcher(reader);
        searcher2 = NewSearcher(reader);
        searcher3 = NewSearcher(reader);
        writer.Dispose();
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// a stupid regexp query that just blasts thru the terms
    /// </summary>
    private class DumbRegexpQuery : MultiTermQuery
    {
        private readonly Automaton automaton;
        internal DumbRegexpQuery(Term term, int flags) : base(term.Field, MultiTermQuery.ConstantScoreBlendedRewrite)
        {
            RegExp re = new RegExp(term.Text, flags);
            automaton = Operations.Determinize(re.ToAutomaton(), Operations.DefaultDeterminizeWorkLimit);
        }

        protected internal override TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
        {
            return new SimpleAutomatonTermsEnum(this, terms.GetIterator());
        }

        private class SimpleAutomatonTermsEnum : FilteredTermsEnum
        {
            internal CharacterRunAutomaton runAutomaton;
            internal CharsRefBuilder utf16 = new CharsRefBuilder();
            public SimpleAutomatonTermsEnum(DumbRegexpQuery pclass, TermsEnum tenum) : base(tenum)
            {
                this.pclass = pclass;
                SetInitialSeekTerm(NewBytesRef(""));
                runAutomaton = new CharacterRunAutomaton(this.pclass.automaton);
            }

            protected override AcceptStatus Accept(BytesRef term)
            {
                utf16.CopyUTF8Bytes(term.Bytes, term.Offset, term.Length);
                return runAutomaton.Run(utf16.Chars, 0, utf16.Length) ? AcceptStatus.Yes : AcceptStatus.No;
            }

            private readonly DumbRegexpQuery pclass;
        }

        public override string ToString(string field)
        {
            return field + automaton;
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

            DumbRegexpQuery that = (DumbRegexpQuery)obj;
            return automaton.Equals(that.automaton);
        }
    }

    /// <summary>
    /// test a bunch of random regular expressions
    /// </summary>
    public virtual void TestRegexps()
    {
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            string reg = AutomatonTestUtil.RandomRegexp(Random());
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: regexp='" + reg + "'");
            }

            AssertSame(reg);
        }
    }

    /// <summary>
    /// check that the # of hits is the same as from a very simple regexpquery implementation.
    /// </summary>
    protected virtual void AssertSame(string regexp)
    {
        RegexpQuery smart = new RegexpQuery(new Term(fieldName, regexp), RegExp.None);
        RegexpQuery nfaQuery = new RegexpQuery(new Term(fieldName, regexp), RegExp.None, 0, RegexpQuery.DefaultProvider, MultiTermQuery.ConstantScoreBooleanRewrite);
        DumbRegexpQuery dumb = new DumbRegexpQuery(new Term(fieldName, regexp), RegExp.None);
        TopDocs smartDocs = searcher1.Search(smart, 25);
        TopDocs dumbDocs = searcher2.Search(dumb, 25);
        TopDocs nfaDocs = searcher3.Search(nfaQuery, 25);
        CheckHits.CheckEqual(smart, smartDocs.ScoreDocs, dumbDocs.ScoreDocs);
        CheckHits.CheckEqual(nfaQuery, nfaDocs.ScoreDocs, dumbDocs.ScoreDocs);
    }
}
