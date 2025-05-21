using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
public class TestAutomatonQueryUnicode : LuceneTestCase
{
    private IndexReader reader;
    private IndexSearcher searcher;
    private Org.Apache.Lucene.Store.Directory directory;
    private static readonly string FN = "field";
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field titleField = NewTextField("title", "some title", Field.Store.NO);
        Org.Apache.Lucene.Document.Field field = NewTextField(FN, "", Field.Store.NO);
        Org.Apache.Lucene.Document.Field footerField = NewTextField("footer", "a footer", Field.Store.NO);
        doc.Add(titleField);
        doc.Add(field);
        doc.Add(footerField);
        field.SetStringValue("𩬅abcdef");
        writer.AddDocument(doc);
        field.SetStringValue("𩬆ghijkl");
        writer.AddDocument(doc);
        // this sorts before the previous two in UTF-8/UTF-32, but after in UTF-16!!!
        field.SetStringValue("ﮔmnopqr");
        writer.AddDocument(doc);
        // this one too.
        field.SetStringValue("ﮕstuvwx");
        writer.AddDocument(doc);
        field.SetStringValue("a￼bc");
        writer.AddDocument(doc);
        field.SetStringValue("a�bc");
        writer.AddDocument(doc);
        field.SetStringValue("a\ufffebc");
        writer.AddDocument(doc);
        field.SetStringValue("aﮔbc");
        writer.AddDocument(doc);
        field.SetStringValue("bacadaba");
        writer.AddDocument(doc);
        field.SetStringValue("�");
        writer.AddDocument(doc);
        field.SetStringValue("�𩬅");
        writer.AddDocument(doc);
        field.SetStringValue("��");
        writer.AddDocument(doc);
        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    private Term NewTerm(string value)
    {
        return new Term(FN, value);
    }

    private long AutomatonQueryNrHits(AutomatonQuery query)
    {
        return searcher.Search(query, 5).totalHits.Value();
    }

    private void AssertAutomatonHits(int expected, Org.Apache.Lucene.Util.Automaton.Automaton automaton)
    {
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.SCORING_BOOLEAN_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE)));
    }

    /// <summary>
    /// Test that AutomatonQuery interacts with lucene's sort order correctly.
    /// 
    /// <p>This expression matches something either starting with the arabic presentation forms block,
    /// or a supplementary character.
    /// </summary>
    public virtual void TestSortOrder()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = new RegExp("((𩬅)|ﮔ).*").ToAutomaton();
        AssertAutomatonHits(2, a);
    }
}