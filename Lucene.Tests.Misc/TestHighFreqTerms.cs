using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Misc;
public class TestHighFreqTerms : LuceneTestCase
{
    private static Lucene.Index.IndexWriter writer = null;
    private static Lucene.Store.Directory dir = null;
    private static IndexReader reader = null;
    public TestHighFreqTerms()
    {
        dir = NewDirectory();
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(Random(), new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMaxBufferedDocs(2));
        IndexDocs(writer);
        reader = DirectoryReader.Open(dir);
        TestUtil.CheckIndex(dir);
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        dir = null;
        reader = null;
        writer = null;
        base.Dispose();
    }

    /// <summary>
    /// ***************** Tests for getHighFreqTerms *********************************
    /// </summary>
     // test without specifying field (i.e. if we pass in field=null it should examine all fields)
    // the term "diff" in the field "different_field" occurs 20 times and is the highest df term
    public virtual void TestFirstTermHighestDocFreqAllFields()
    {
        int numTerms = 12;
        string field = null;
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.DocFreqComparator());
        AssertEquals("Term with highest docfreq is first", 20, terms[0].docFreq);
    }

    public virtual void TestFirstTermHighestDocFreq()
    {
        int numTerms = 12;
        string field = "FIELD_1";
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.DocFreqComparator());
        AssertEquals("Term with highest docfreq is first", 10, terms[0].docFreq);
    }

    public virtual void TestOrderedByDocFreqDescending()
    {
        int numTerms = 12;
        string field = "FIELD_1";
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.DocFreqComparator());
        for (int i = 0; i < terms.Length; i++)
        {
            if (i > 0)
            {
                AssertTrue("out of order " + terms[i - 1].docFreq + " should be >= " + terms[i].docFreq, terms[i - 1].docFreq >= terms[i].docFreq);
            }
        }
    }

    public virtual void TestNumTerms()
    {
        int numTerms = 12;
        string field = null;
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.DocFreqComparator());
        AssertEquals("length of terms array equals numTerms :" + numTerms, numTerms, terms.Length);
    }

    public virtual void TestGetHighFreqTerms()
    {
        int numTerms = 12;
        string field = "FIELD_1";
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.DocFreqComparator());
        for (int i = 0; i < terms.Length; i++)
        {
            string termtext = terms[i].termtext.Utf8ToString();
            // hardcoded highTF or highTFmedDF
            if (termtext.Contains("highTF"))
            {
                if (termtext.Contains("medDF"))
                {
                    AssertEquals("doc freq is not as expected", 5, terms[i].docFreq);
                }
                else
                {
                    AssertEquals("doc freq is not as expected", 1, terms[i].docFreq);
                }
            }
            else
            {
                int n = int.Parse(termtext);
                AssertEquals("doc freq is not as expected", GetExpectedDocFreq(n), terms[i].docFreq);
            }
        }
    }

    public virtual void TestFirstTermHighestTotalTermFreq()
    {
        int numTerms = 20;
        string field = null;
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.TotalTermFreqComparator());
        AssertEquals("Term with highest totalTermFreq is first", 200, terms[0].totalTermFreq);
    }

    public virtual void TestFirstTermHighestTotalTermFreqDifferentField()
    {
        int numTerms = 20;
        string field = "different_field";
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.TotalTermFreqComparator());
        AssertEquals("Term with highest totalTermFreq is first" + terms[0].GetTermText(), 150, terms[0].totalTermFreq);
    }

    public virtual void TestOrderedByTermFreqDescending()
    {
        int numTerms = 12;
        string field = "FIELD_1";
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.TotalTermFreqComparator());
        for (int i = 0; i < terms.Length; i++)
        {
            // check that they are sorted by descending termfreq
            // order
            if (i > 0)
            {
                AssertTrue("out of order " + terms[i - 1] + " > " + terms[i], terms[i - 1].totalTermFreq >= terms[i].totalTermFreq);
            }
        }
    }

    public virtual void TestGetTermFreqOrdered()
    {
        int numTerms = 12;
        string field = "FIELD_1";
        TermStats[] terms = HighFreqTerms.GetHighFreqTerms(reader, numTerms, field, new HighFreqTerms.TotalTermFreqComparator());
        for (int i = 0; i < terms.Length; i++)
        {
            string text = terms[i].termtext.Utf8ToString();
            if (text.Contains("highTF"))
            {
                if (text.Contains("medDF"))
                {
                    AssertEquals("total term freq is expected", 125, terms[i].totalTermFreq);
                }
                else
                {
                    AssertEquals("total term freq is expected", 200, terms[i].totalTermFreq);
                }
            }
            else
            {
                int n = int.Parse(text);
                AssertEquals("doc freq is expected", GetExpectedDocFreq(n), terms[i].docFreq);
                AssertEquals("total term freq is expected", GetExpectedTotalTermFreq(n), terms[i].totalTermFreq);
            }
        }
    }

    private static void IndexDocs(Lucene.Index.IndexWriter writer)
    {
        Random rnd = Random();
        /*
         * Generate 10 documents where term n has a docFreq of n and a totalTermFreq of n*2 (squared).
         */
        for (int i = 1; i <= 10; i++)
        {
            Lucene.Document.Document subdoc = new Lucene.Document.Document();
            string subcontent = GetContent(i);
            subdoc.Add(NewTextField(rnd, "FIELD_1", subcontent, Field.Store.YES));
            // add a different field
            subdoc.Add(NewTextField(rnd, "different_field", "diff", Field.Store.YES));
            writer.AddDocument(subdoc);
        }

        // add 10 more docs with the term "diff" this will make it have the highest docFreq if we don't
        // ask for the
        // highest freq terms for a specific field.
        for (int i = 1; i <= 10; i++)
        {
            Lucene.Document.Document subdoc = new Lucene.Document.Document();
            subdoc.Add(NewTextField(rnd, "different_field", "diff", Field.Store.YES));
            writer.AddDocument(subdoc);
        }

        // add some docs where tf < df so we can see if sorting works
        // highTF low df
        int highTF = 200;
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string content = "";
        for (int i = 0; i < highTF; i++)
        {
            content += "highTF ";
        }

        doc.Add(NewTextField(rnd, "FIELD_1", content, Field.Store.YES));
        writer.AddDocument(doc);
        // highTF medium df =5
        int medium_df = 5;
        for (int i = 0; i < medium_df; i++)
        {
            int tf = 25;
            Lucene.Document.Document newdoc = new Lucene.Document.Document();
            string newcontent = "";
            for (int j = 0; j < tf; j++)
            {
                newcontent += "highTFmedDF ";
            }

            newdoc.Add(NewTextField(rnd, "FIELD_1", newcontent, Field.Store.YES));
            writer.AddDocument(newdoc);
        }

        // add a doc with high tf in field different_field
        int targetTF = 150;
        doc = new Lucene.Document.Document();
        content = "";
        for (int i = 0; i < targetTF; i++)
        {
            content += "TF150 ";
        }

        doc.Add(NewTextField(rnd, "different_field", content, Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
    }

    /// <summary>
    /// getContent return string containing numbers 1 to i with each number n occurring n times. i.e.
    /// for input of 3 return string "3 3 3 2 2 1"
    /// </summary>
    private static string GetContent(int i)
    {
        string s = "";
        for (int j = 10; j >= i; j--)
        {
            for (int k = 0; k < j; k++)
            {
                // if j is 3 we return "3 3 3"
                s += Convert.ToString(j) + " ";
            }
        }

        return s;
    }

    private static int GetExpectedTotalTermFreq(int i)
    {
        return GetExpectedDocFreq(i) * i;
    }

    private static int GetExpectedDocFreq(int i)
    {
        return i;
    }
}