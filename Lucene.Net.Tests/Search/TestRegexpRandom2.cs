using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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
public class TestRegexpRandom2 : LuceneTestCase
{
    protected IndexSearcher searcher1;
    protected IndexSearcher searcher2;
    protected IndexSearcher searcher3;
    private IndexReader reader;
    private Org.Apache.Lucene.Store.Directory dir;
    protected string fieldName;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        fieldName = Random().NextBoolean() ? "field" : ""; // sometimes use an empty string as field name
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = NewStringField(fieldName, "", Field.Store.NO);
        doc.Add(field);
        Org.Apache.Lucene.Document.Field dvField = new SortedDocValuesField(fieldName, NewBytesRef());
        doc.Add(dvField);
        IList<string> terms = new List();
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            field.SetStringValue(s);
            dvField.SetBytesValue(NewBytesRef(s));
            terms.Add(s);
            writer.AddDocument(doc);
        }

        if (VERBOSE)
        {
            // utf16 order
            Collections.Sort(terms);
            System.@out.Println("UTF16 order:");
            foreach (string s in terms)
            {
                System.@out.Println("  " + UnicodeUtil.ToHexString(s));
            }
        }

        reader = writer.GetReader();
        searcher1 = NewSearcher(reader);
        searcher2 = NewSearcher(reader);
        searcher3 = NewSearcher(reader);
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// a stupid regexp query that just blasts thru the terms
    /// </summary>
    private class DumbRegexpQuery : MultiTermQuery
    {
        private readonly Org.Apache.Lucene.Util.Automaton.Automaton automaton;
        internal DumbRegexpQuery(Term term, int flags) : base(term.Field(), MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE)
        {
            RegExp re = new RegExp(term.Text(), flags);
            automaton = Operations.Determinize(re.ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        }

        protected override Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(Terms terms, AttributeSource atts)
        {
            return new SimpleAutomatonTermsEnum(terms.GetEnumerator());
        }

        private class SimpleAutomatonTermsEnum : FilteredTermsEnum
        {
            internal CharacterRunAutomaton runAutomaton = new CharacterRunAutomaton(this.pclass.automaton);
            internal CharsRefBuilder utf16 = new CharsRefBuilder();
            private SimpleAutomatonTermsEnum(Org.Apache.Lucene.Index.TermsEnum tenum) : base(tenum)
            {
                SetInitialSeekTerm(NewBytesRef(""));
            }

            protected override AcceptStatus Accept(BytesRef term)
            {
                utf16.CopyUTF8Bytes(term.bytes, term.offset, term.length);
                return runAutomaton.Run(utf16.Chars(), 0, utf16.Length()) ? AcceptStatus.YES : AcceptStatus.NO;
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

        public override bool Equals(object obj)
        {
            if (base.Equals(obj) == false)
            {
                return false;
            }

            DumbRegexpQuery that = (DumbRegexpQuery)(obj);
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
            if (VERBOSE)
            {
                System.@out.Println("TEST: regexp='" + reg + "'");
            }

            AssertSame(reg);
        }
    }

    /// <summary>
    /// check that the # of hits is the same as from a very simple regexpquery implementation.
    /// </summary>
    protected virtual void AssertSame(string regexp)
    {
        RegexpQuery smart = new RegexpQuery(new Term(fieldName, regexp), RegExp.NONE);
        RegexpQuery nfaQuery = new RegexpQuery(new Term(fieldName, regexp), RegExp.NONE, 0, RegexpQuery.DEFAULT_PROVIDER, 0, MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE, false);
        DumbRegexpQuery dumb = new DumbRegexpQuery(new Term(fieldName, regexp), RegExp.NONE);
        TopDocs smartDocs = searcher1.Search(smart, 25);
        TopDocs dumbDocs = searcher2.Search(dumb, 25);
        TopDocs nfaDocs = searcher3.Search(nfaQuery, 25);
        CheckHits.CheckEqual(smart, smartDocs.scoreDocs, dumbDocs.scoreDocs);
        CheckHits.CheckEqual(nfaQuery, nfaDocs.scoreDocs, dumbDocs.scoreDocs);
    }
}