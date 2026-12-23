using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Index;
[SuppressCodecs("SimpleText", "Direct")]
public class TestTermsEnum : LuceneTestCase
{
    public virtual void Test()
    {
        Random random = new Random(Random().NextInt());
        LineFileDocs docs = new LineFileDocs(random);
        Lucene.Store.Directory d = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        RandomIndexWriter w = new RandomIndexWriter(Random(), d, analyzer);
        int numDocs = AtLeast(10);
        for (int docCount = 0; docCount < numDocs; docCount++)
        {
            w.AddDocument(docs.NextDoc());
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        List<BytesRef> terms = new List<BytesRef>();
        Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "body").GetEnumerator();
        BytesRef term;
        while ((term = termsEnum.Next()) != null)
        {
            terms.Add(BytesRef.DeepCopyOf(term));
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: " + terms.Count + " terms");
        }

        int upto = -1;
        int iters = AtLeast(200);
        for (int iter = 0; iter < iters; iter++)
        {
            bool isEnd;
            if (upto != -1 && Random().NextBoolean())
            {
                // next
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: iter next");
                }

                isEnd = termsEnum.Next() == null;
                upto++;
                if (isEnd)
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  end");
                    }

                    AssertEquals(upto, terms.Count);
                    upto = -1;
                }
                else
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  got term=" + termsEnum.Term().Utf8ToString() + " expected=" + terms[upto].Utf8ToString());
                    }

                    AssertTrue(upto < terms.Count);
                    AssertEquals(terms[upto], termsEnum.Term());
                }
            }
            else
            {
                BytesRef target;
                string exists;
                if (Random().NextBoolean())
                {
                    // likely fake term
                    if (Random().NextBoolean())
                    {
                        target = NewBytesRef(TestUtil.RandomSimpleString(Random()));
                    }
                    else
                    {
                        target = NewBytesRef(TestUtil.RandomRealisticUnicodeString(Random()));
                    }

                    exists = "likely not";
                }
                else
                {
                    // real term
                    target = terms[Random().NextInt(terms.Count)];
                    exists = "yes";
                }

                upto = Collections.BinarySearch(terms, target);
                if (Random().NextBoolean())
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: iter seekCeil target=" + target.Utf8ToString() + " exists=" + exists);
                    }

                    // seekCeil
                    TermsEnum.SeekStatus status = termsEnum.SeekCeil(target);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  got " + status);
                    }

                    if (upto < 0)
                    {
                        upto = -(upto + 1);
                        if (upto >= terms.Count)
                        {
                            AssertEquals(TermsEnum.SeekStatus.END, status);
                            upto = -1;
                        }
                        else
                        {
                            AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, status);
                            AssertEquals(terms[upto], termsEnum.Term());
                        }
                    }
                    else
                    {
                        AssertEquals(TermsEnum.SeekStatus.FOUND, status);
                        AssertEquals(terms[upto], termsEnum.Term());
                    }
                }
                else
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: iter seekExact target=" + target.Utf8ToString() + " exists=" + exists);
                    }

                    // seekExact
                    bool result = termsEnum.SeekExact(target);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  got " + result);
                    }

                    if (upto < 0)
                    {
                        AssertFalse(result);
                        upto = -1;
                    }
                    else
                    {
                        AssertTrue(result);
                        AssertEquals(target, termsEnum.Term());
                    }
                }
            }
        }

        r.Dispose();
        d.Dispose();
        docs.Dispose();
    }

    private void AddDoc(RandomIndexWriter w, ICollection<string> terms, Dictionary<BytesRef, int> termToID, int id)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("id", id));
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: addDoc id:" + id + " terms=" + terms);
        }

        foreach (string s2 in terms)
        {
            doc.Add(NewStringField("f", s2, Field.Store.NO));
            termToID.Put(NewBytesRef(s2), id);
        }

        w.AddDocument(doc);
        terms.Clear();
    }

    private bool Accepts(CompiledAutomaton c, BytesRef b)
    {
        int state = 0;
        for (int idx = 0; idx < b.length; idx++)
        {
            AssertTrue(state != -1);
            state = c.runAutomaton.Step(state, b.bytes[b.offset + idx] & 0xff);
        }

        return c.runAutomaton.IsAccept(state);
    }

    // Tests Terms.intersect
    public virtual void TestIntersectRandom()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numTerms = AtLeast(300);
        HashSet<string> terms = new HashSet<string>();
        ICollection<string> pendingTerms = new List<string>();
        Dictionary<BytesRef, int> termToID = new Dictionary<BytesRef, int>();
        int id = 0;
        while (terms.Count != numTerms)
        {
            string s = GetRandomString();
            if (!terms.Contains(s))
            {
                terms.Add(s);
                pendingTerms.Add(s);
                if (Random().NextInt(20) == 7)
                {
                    AddDoc(w, pendingTerms, termToID, id++);
                }
            }
        }

        AddDoc(w, pendingTerms, termToID, id++);
        BytesRef[] termsArray = new BytesRef[terms.Count];
        HashSet<BytesRef> termsSet = new HashSet<BytesRef>();
        {
            int upto = 0;
            foreach (string s in terms)
            {
                BytesRef b = NewBytesRef(s);
                termsArray[upto++] = b;
                termsSet.Add(b);
            }

            DummyArrays.Sort(termsArray);
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: indexed terms (unicode order):");
            foreach (BytesRef t in termsArray)
            {
                DummySystem.@out.Println("  " + t.Utf8ToString() + " -> id:" + termToID[t]);
            }
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        int[] docIDToID = new int[r.MaxDoc()];
        NumericDocValues values = MultiDocValues.GetNumericValues(r, "id");
        for (int i = 0; i < r.MaxDoc(); i++)
        {
            AssertEquals(i, values.NextDoc());
            docIDToID[i] = (int)(values.LongValue());
        }

        int numIterations = AtLeast(3);
        for (int iter = 0; iter < numIterations; iter++)
        {
            // TODO: can we also test infinite As here...?
            // From the random terms, pick some ratio and compile an
            // automaton:
            HashSet<string> acceptTerms = new HashSet<string>();
            TreeSet<BytesRef> sortedAcceptTerms = new TreeSet<BytesRef>();
            double keepPct = Random().NextDouble();
            Lucene.Util.Automaton.Automaton a;
            if (iter == 0)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: empty automaton");
                }

                a = Automata.MakeEmpty();
            }
            else
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: keepPct=" + keepPct);
                }

                foreach (string s in terms)
                {
                    string s2;
                    if (Random().NextDouble() <= keepPct)
                    {
                        s2 = s;
                    }
                    else
                    {
                        s2 = GetRandomString();
                    }

                    acceptTerms.Add(s2);
                    sortedAcceptTerms.Add(NewBytesRef(s2));
                }

                a = Automata.MakeStringUnion(sortedAcceptTerms);
            }

            CompiledAutomaton c = new CompiledAutomaton(a, true, false, false);
            BytesRef[] acceptTermsArray = new BytesRef[acceptTerms.Count];
            HashSet<BytesRef> acceptTermsSet = new HashSet<BytesRef>();
            int upto = 0;
            foreach (string s in acceptTerms)
            {
                BytesRef b = NewBytesRef(s);
                acceptTermsArray[upto++] = b;
                acceptTermsSet.Add(b);
                AssertTrue(Accepts(c, b));
            }

            DummyArrays.Sort(acceptTermsArray);
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: accept terms (unicode order):");
                foreach (BytesRef t in acceptTermsArray)
                {
                    DummySystem.@out.Println("  " + t.Utf8ToString() + (termsSet.Contains(t) ? " (exists)" : ""));
                }

                DummySystem.@out.Println(a.ToDot());
            }

            for (int iter2 = 0; iter2 < 100; iter2++)
            {
                BytesRef startTerm = acceptTermsArray.Length == 0 || Random().NextBoolean() ? null : acceptTermsArray[Random().NextInt(acceptTermsArray.Length)];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: iter2=" + iter2 + " startTerm=" + (startTerm == null ? "<null>" : startTerm.Utf8ToString()));
                    if (startTerm != null)
                    {
                        int state = 0;
                        for (int idx = 0; idx < startTerm.length; idx++)
                        {
                            int label = startTerm.bytes[startTerm.offset + idx] & 0xff;
                            DummySystem.@out.Println("  state=" + state + " label=" + label);
                            state = c.runAutomaton.Step(state, label);
                            AssertTrue(state != -1);
                        }

                        DummySystem.@out.Println("  state=" + state);
                    }
                }

                Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "f").Intersect(c, startTerm);
                int loc;
                if (startTerm == null)
                {
                    loc = 0;
                }
                else
                {
                    loc = DummyArrays.BinarySearch(termsArray, BytesRef.DeepCopyOf(startTerm));
                    if (loc < 0)
                    {
                        loc = -(loc + 1);
                    }
                    else
                    {
                        // startTerm exists in index
                        loc++;
                    }
                }

                while (loc < termsArray.Length && !acceptTermsSet.Contains(termsArray[loc]))
                {
                    loc++;
                }

                PostingsEnum postingsEnum = null;
                while (loc < termsArray.Length)
                {
                    BytesRef expected = termsArray[loc];
                    BytesRef actual = te.Next();
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST:   next() expected=" + expected.Utf8ToString() + " actual=" + (actual == null ? "null" : actual.Utf8ToString()));
                    }

                    AssertEquals(expected, actual);
                    AssertEquals(1, te.DocFreq());
                    postingsEnum = TestUtil.Docs(Random(), te, postingsEnum, PostingsEnum.NONE);
                    int docID = postingsEnum.NextDoc();
                    AssertTrue(docID != DocIdSetIterator.NO_MORE_DOCS);
                    AssertEquals(docIDToID[docID], termToID[expected]);
                    do
                    {
                        loc++;
                    }
                    while (loc < termsArray.Length && !acceptTermsSet.Contains(termsArray[loc]));
                }

                AssertNull(te.Next());
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    private Lucene.Store.Directory d;
    private IndexReader r;
    private readonly string FIELD = "field";
    private IndexReader MakeIndex(params string[] terms)
    {
        d = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc);
        foreach (string term in terms)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field f = NewStringField(FIELD, term, Field.Store.NO);
            doc.Add(f);
            w.AddDocument(doc);
        }

        if (r != null)
        {
            Close();
        }

        r = w.GetReader();
        w.Dispose();
        return r;
    }

    private void Close()
    {
        r.Dispose();
        d.Dispose();
    }

    private int DocFreq(IndexReader r, string term)
    {
        return r.DocFreq(new Term(FIELD, term));
    }

    public virtual void TestEasy()
    {
        // No floor arcs:
        r = MakeIndex("aa0", "aa1", "aa2", "aa3", "bb0", "bb1", "bb2", "bb3", "aa");
        // First term in block:
        AssertEquals(1, DocFreq(r, "aa0"));
        // Scan forward to another term in same block
        AssertEquals(1, DocFreq(r, "aa2"));
        AssertEquals(1, DocFreq(r, "aa"));
        // Reset same block then scan forwards
        AssertEquals(1, DocFreq(r, "aa1"));
        // Not found, in same block
        AssertEquals(0, DocFreq(r, "aa5"));
        // Found, in same block
        AssertEquals(1, DocFreq(r, "aa2"));
        // Not found in index:
        AssertEquals(0, DocFreq(r, "b0"));
        // Found:
        AssertEquals(1, DocFreq(r, "aa2"));
        // Found, rewind:
        AssertEquals(1, DocFreq(r, "aa0"));
        // First term in block:
        AssertEquals(1, DocFreq(r, "bb0"));
        // Scan forward to another term in same block
        AssertEquals(1, DocFreq(r, "bb2"));
        // Reset same block then scan forwards
        AssertEquals(1, DocFreq(r, "bb1"));
        // Not found, in same block
        AssertEquals(0, DocFreq(r, "bb5"));
        // Found, in same block
        AssertEquals(1, DocFreq(r, "bb2"));
        // Not found in index:
        AssertEquals(0, DocFreq(r, "b0"));
        // Found:
        AssertEquals(1, DocFreq(r, "bb2"));
        // Found, rewind:
        AssertEquals(1, DocFreq(r, "bb0"));
        Close();
    }

    public virtual void TestFloorBlocks()
    {
        string[] terms = new string[]
        {
            "aa0",
            "aa1",
            "aa2",
            "aa3",
            "aa4",
            "aa5",
            "aa6",
            "aa7",
            "aa8",
            "aa9",
            "aa",
            "xx"
        };
        r = MakeIndex(terms);
        // r = makeIndex("aa0", "aa1", "aa2", "aa3", "aa4", "aa5", "aa6", "aa7", "aa8", "aa9");
        // First term in first block:
        AssertEquals(1, DocFreq(r, "aa0"));
        AssertEquals(1, DocFreq(r, "aa4"));
        // No block
        AssertEquals(0, DocFreq(r, "bb0"));
        // Second block
        AssertEquals(1, DocFreq(r, "aa4"));
        // Backwards to prior floor block:
        AssertEquals(1, DocFreq(r, "aa0"));
        // Forwards to last floor block:
        AssertEquals(1, DocFreq(r, "aa9"));
        AssertEquals(0, DocFreq(r, "a"));
        AssertEquals(1, DocFreq(r, "aa"));
        AssertEquals(0, DocFreq(r, "a"));
        AssertEquals(1, DocFreq(r, "aa"));
        // Forwards to last floor block:
        AssertEquals(1, DocFreq(r, "xx"));
        AssertEquals(1, DocFreq(r, "aa1"));
        AssertEquals(0, DocFreq(r, "yy"));
        AssertEquals(1, DocFreq(r, "xx"));
        AssertEquals(1, DocFreq(r, "aa9"));
        AssertEquals(1, DocFreq(r, "xx"));
        AssertEquals(1, DocFreq(r, "aa4"));
        Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, FIELD).GetEnumerator();
        while (te.Next() != null)
        {
        }

        AssertTrue(SeekExact(te, "aa1"));
        AssertEquals("aa2", Next(te));
        AssertTrue(SeekExact(te, "aa8"));
        AssertEquals("aa9", Next(te));
        AssertEquals("xx", Next(te));
        TestRandomSeeks(r, terms);
        Close();
    }

    public virtual void TestZeroTerms()
    {
        d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "one two three", Field.Store.NO));
        doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field2", "one two three", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.DeleteDocuments(new Term("field", "one"));
        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        w.Dispose();
        AssertEquals(1, r.NumDocs());
        AssertEquals(1, r.MaxDoc());
        Terms terms = MultiTerms.GetTerms(r, "field");
        if (terms != null)
        {
            AssertNull(terms.GetEnumerator().Next());
        }

        r.Dispose();
        d.Dispose();
    }

    private string GetRandomString()
    {
        // return _TestUtil.randomSimpleString(random());
        return TestUtil.RandomRealisticUnicodeString(Random());
    }

    public virtual void TestRandomTerms()
    {
        string[] terms = new string[TestUtil.NextInt(Random(), 1, AtLeast(1000))];
        HashSet<string> seen = new HashSet<string>();
        bool allowEmptyString = Random().NextBoolean();
        if (Random().NextInt(10) == 7 && terms.Length > 2)
        {
            // Sometimes add a bunch of terms sharing a longish common prefix:
            int numTermsSamePrefix = Random().NextInt(terms.Length / 2);
            if (numTermsSamePrefix > 0)
            {
                string prefix;
                while (true)
                {
                    prefix = GetRandomString();
                    if (prefix.Length < 5)
                    {
                        continue;
                    }
                    else
                    {
                        break;
                    }
                }

                while (seen.Count < numTermsSamePrefix)
                {
                    string t = prefix + GetRandomString();
                    if (!seen.Contains(t))
                    {
                        terms[seen.Count] = t;
                        seen.Add(t);
                    }
                }
            }
        }

        while (seen.Count < terms.Length)
        {
            string t = GetRandomString();
            if (!seen.Contains(t) && (allowEmptyString || t.Length != 0))
            {
                terms[seen.Count] = t;
                seen.Add(t);
            }
        }

        r = MakeIndex(terms);
        TestRandomSeeks(r, terms);
        Close();
    }

    // sugar
    private bool SeekExact(Lucene.Index.TermsEnum te, string term)
    {
        return te.SeekExact(NewBytesRef(term));
    }

    // sugar
    private string Next(Lucene.Index.TermsEnum te)
    {
        BytesRef br = te.Next();
        if (br == null)
        {
            return null;
        }
        else
        {
            return br.Utf8ToString();
        }
    }

    private BytesRef GetNonExistTerm(BytesRef[] terms)
    {
        BytesRef t = null;
        while (true)
        {
            string ts = GetRandomString();
            t = NewBytesRef(ts);
            if (DummyArrays.BinarySearch(terms, t) < 0)
            {
                return t;
            }
        }
    }

    private record TermAndState(BytesRef term, TermState state)
    {
    }

    private void TestRandomSeeks(IndexReader r, params string[] validTermStrings)
    {
        BytesRef[] validTerms = new BytesRef[validTermStrings.Length];
        for (int termIDX = 0; termIDX < validTermStrings.Length; termIDX++)
        {
            validTerms[termIDX] = NewBytesRef(validTermStrings[termIDX]);
        }

        DummyArrays.Sort(validTerms);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: " + validTerms.Length + " terms:");
            foreach (BytesRef t in validTerms)
            {
                DummySystem.@out.Println("  " + t.Utf8ToString() + " " + t);
            }
        }

        Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, FIELD).GetEnumerator();
        int END_LOC = -validTerms.Length - 1;
        IList<TermAndState> termStates = new List<TermAndState>();
        for (int iter = 0; iter < 100 * RANDOM_MULTIPLIER; iter++)
        {
            BytesRef t;
            int loc;
            TermState termState;
            if (Random().NextInt(6) == 4)
            {
                // pick term that doesn't exist:
                t = GetNonExistTerm(validTerms);
                termState = null;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: invalid term=" + t.Utf8ToString());
                }

                loc = DummyArrays.BinarySearch(validTerms, t);
            }
            else if (termStates.Count != 0 && Random().NextInt(4) == 1)
            {
                TermAndState ts = termStates[Random().NextInt(termStates.Count)];
                t = ts.term;
                loc = DummyArrays.BinarySearch(validTerms, t);
                AssertTrue(loc >= 0);
                termState = ts.state;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: valid termState term=" + t.Utf8ToString());
                }
            }
            else
            {
                // pick valid term
                loc = Random().NextInt(validTerms.Length);
                t = BytesRef.DeepCopyOf(validTerms[loc]);
                termState = null;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: valid term=" + t.Utf8ToString());
                }
            }

            // seekCeil or seekExact:
            bool doSeekExact = Random().NextBoolean();
            if (termState != null)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  seekExact termState");
                }

                te.SeekExact(t, termState);
            }
            else if (doSeekExact)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  seekExact");
                }

                AssertEquals(loc >= 0, te.SeekExact(t));
            }
            else
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  seekCeil");
                }

                TermsEnum.SeekStatus result = te.SeekCeil(t);
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  got " + result);
                }

                if (loc >= 0)
                {
                    AssertEquals(TermsEnum.SeekStatus.FOUND, result);
                }
                else if (loc == END_LOC)
                {
                    AssertEquals(TermsEnum.SeekStatus.END, result);
                }
                else
                {
                    if (Asserts.Enabled && !(loc >= -validTerms.Length))
                        throw new InvalidOperationException("loc>=-validTerms.length");
                    AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, result);
                }
            }

            if (loc >= 0)
            {
                AssertEquals(t, te.Term());
            }
            else if (doSeekExact)
            {
                // TermsEnum is unpositioned if seekExact returns false
                continue;
            }
            else if (loc == END_LOC)
            {
                continue;
            }
            else
            {
                loc = -loc - 1;
                AssertEquals(validTerms[loc], te.Term());
            }

            // Do a bunch of next's after the seek
            int numNext = Random().NextInt(validTerms.Length);
            for (int nextCount = 0; nextCount < numNext; nextCount++)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: next loc=" + loc + " of " + validTerms.Length);
                }

                BytesRef t2 = te.Next();
                loc++;
                if (loc == validTerms.Length)
                {
                    AssertNull(t2);
                    break;
                }
                else
                {
                    AssertEquals(validTerms[loc], t2);
                    if (Random().NextInt(40) == 17 && termStates.Count < 100)
                    {
                        termStates.Add(new TermAndState(validTerms[loc], te.TermState()));
                    }
                }
            }
        }
    }

    public virtual void TestIntersectBasic()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(new LogDocMergePolicy());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "aaa", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "bbb", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "ccc", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = w.GetReader();
        w.Dispose();
        LeafReader sub = GetOnlyLeafReader(r);
        Terms terms = sub.Terms("field");
        Lucene.Util.Automaton.Automaton automaton = new RegExp(".*", RegExp.NONE).ToAutomaton();
        CompiledAutomaton ca = new CompiledAutomaton(automaton, false, false);
        Lucene.Index.TermsEnum te = terms.Intersect(ca, null);
        AssertEquals("aaa", te.Next().Utf8ToString());
        AssertEquals(0, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertEquals("bbb", te.Next().Utf8ToString());
        AssertEquals(1, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertEquals("ccc", te.Next().Utf8ToString());
        AssertEquals(2, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertNull(te.Next());
        te = terms.Intersect(ca, NewBytesRef("abc"));
        AssertEquals("bbb", te.Next().Utf8ToString());
        AssertEquals(1, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertEquals("ccc", te.Next().Utf8ToString());
        AssertEquals(2, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertNull(te.Next());
        te = terms.Intersect(ca, NewBytesRef("aaa"));
        AssertEquals("bbb", te.Next().Utf8ToString());
        AssertEquals(1, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertEquals("ccc", te.Next().Utf8ToString());
        AssertEquals(2, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertNull(te.Next());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestIntersectStartTerm()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(new LogDocMergePolicy());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "abc", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "abd", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "acd", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "bcd", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = w.GetReader();
        w.Dispose();
        LeafReader sub = GetOnlyLeafReader(r);
        Terms terms = sub.Terms("field");
        Lucene.Util.Automaton.Automaton automaton = new RegExp(".*d", RegExp.NONE).ToAutomaton();
        automaton = Operations.Determinize(automaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        CompiledAutomaton ca = new CompiledAutomaton(automaton, false, false);
        Lucene.Index.TermsEnum te;
        // should seek to startTerm
        te = terms.Intersect(ca, NewBytesRef("aad"));
        AssertEquals("abd", te.Next().Utf8ToString());
        AssertEquals(1, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertEquals("acd", te.Next().Utf8ToString());
        AssertEquals(2, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertEquals("bcd", te.Next().Utf8ToString());
        AssertEquals(3, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertNull(te.Next());
        // should fail to find ceil label on second arc, rewind
        te = terms.Intersect(ca, NewBytesRef("add"));
        AssertEquals("bcd", te.Next().Utf8ToString());
        AssertEquals(3, te.Postings(null, PostingsEnum.NONE).NextDoc());
        AssertNull(te.Next());
        // should reach end
        te = terms.Intersect(ca, NewBytesRef("bcd"));
        AssertNull(te.Next());
        te = terms.Intersect(ca, NewBytesRef("ddd"));
        AssertNull(te.Next());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestIntersectEmptyString()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(new LogDocMergePolicy());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "", Field.Store.NO));
        doc.Add(NewStringField("field", "abc", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        // add empty string to both documents, so that singletonDocID == -1.
        // For a FST-based term dict, we'll expect to see the first arc is
        // flagged with HAS_FINAL_OUTPUT
        doc.Add(NewStringField("field", "abc", Field.Store.NO));
        doc.Add(NewStringField("field", "", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = w.GetReader();
        w.Dispose();
        LeafReader sub = GetOnlyLeafReader(r);
        Terms terms = sub.Terms("field");
        // accept ALL
        Lucene.Util.Automaton.Automaton automaton = new RegExp(".*", RegExp.NONE).ToAutomaton();
        CompiledAutomaton ca = new CompiledAutomaton(automaton, false, false);
        Lucene.Index.TermsEnum te = terms.Intersect(ca, null);
        PostingsEnum de;
        AssertEquals("", te.Next().Utf8ToString());
        de = te.Postings(null, PostingsEnum.NONE);
        AssertEquals(0, de.NextDoc());
        AssertEquals(1, de.NextDoc());
        AssertEquals("abc", te.Next().Utf8ToString());
        de = te.Postings(null, PostingsEnum.NONE);
        AssertEquals(0, de.NextDoc());
        AssertEquals(1, de.NextDoc());
        AssertNull(te.Next());
        // pass empty string
        te = terms.Intersect(ca, NewBytesRef(""));
        AssertEquals("abc", te.Next().Utf8ToString());
        de = te.Postings(null, PostingsEnum.NONE);
        AssertEquals(0, de.NextDoc());
        AssertEquals(1, de.NextDoc());
        AssertNull(te.Next());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-5667
    public virtual void TestCommonPrefixTerms()
    {
        Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        HashSet<string> terms = new HashSet<string>();
        // String prefix = TestUtil.randomSimpleString(random(), 1, 20);
        string prefix = TestUtil.RandomRealisticUnicodeString(Random(), 1, 20);
        int numTerms = AtLeast(100);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: " + numTerms + " terms; prefix=" + prefix);
        }

        while (terms.Count < numTerms)
        {
            // terms.add(prefix + TestUtil.randomSimpleString(random(), 1, 20));
            terms.Add(prefix + TestUtil.RandomRealisticUnicodeString(Random(), 1, 20));
        }

        foreach (string term in terms)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", term, Field.Store.YES));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: reader=" + r);
        }

        Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "id").GetEnumerator();
        PostingsEnum postingsEnum = null;
        PerThreadPKLookup pkLookup = new PerThreadPKLookup(r, "id");
        StoredFields storedFields = r.StoredFields();
        int iters = AtLeast(numTerms * 3);
        IList<string> termsList = new List<string>(terms);
        for (int iter = 0; iter < iters; iter++)
        {
            string term;
            bool shouldExist;
            if (Random().NextBoolean())
            {
                term = termsList[Random().NextInt(terms.Count)];
                shouldExist = true;
            }
            else
            {
                term = prefix + TestUtil.RandomSimpleString(Random(), 1, 20);
                shouldExist = terms.Contains(term);
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: try term=" + term);
                DummySystem.@out.Println("  shouldExist?=" + shouldExist);
            }

            BytesRef termBytesRef = NewBytesRef(term);
            bool actualResult = termsEnum.SeekExact(termBytesRef);
            AssertEquals(shouldExist, actualResult);
            if (shouldExist)
            {
                postingsEnum = termsEnum.Postings(postingsEnum, 0);
                int docID = postingsEnum.NextDoc();
                AssertTrue(docID != PostingsEnum.NO_MORE_DOCS);
                AssertEquals(docID, pkLookup.Lookup(termBytesRef));
                Lucene.Document.Document doc = storedFields.Document(docID);
                AssertEquals(term, doc["id"]);
                if (Random().NextInt(7) == 1)
                {
                    termsEnum.Next();
                }
            }
            else
            {
                AssertEquals(-1, pkLookup.Lookup(termBytesRef));
            }

            if (Random().NextInt(7) == 1)
            {
                TermsEnum.SeekStatus status = termsEnum.SeekCeil(termBytesRef);
                if (shouldExist)
                {
                    AssertEquals(TermsEnum.SeekStatus.FOUND, status);
                }
                else
                {
                    AssertNotSame(TermsEnum.SeekStatus.FOUND, status);
                }
            }
        }

        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    // Stresses out many-terms-in-root-block case:
    [Nightly]
    public virtual void TestVaryingTermsPerSegment()
    {
        Lucene.Store.Directory dir = NewDirectory();
        HashSet<BytesRef> terms = new HashSet<BytesRef>();
        int MAX_TERMS = AtLeast(1000);
        while (terms.Count < MAX_TERMS)
        {
            terms.Add(NewBytesRef(TestUtil.RandomSimpleString(Random(), 1, 40)));
        }

        IList<BytesRef> termsList = new List<BytesRef>(terms);
        StringBuilder sb = new StringBuilder();
        for (int termCount = 0; termCount < MAX_TERMS; termCount++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: termCount=" + termCount + " add term=" + termsList[termCount].Utf8ToString());
            }

            sb.Append(' ');
            sb.Append(termsList[termCount].Utf8ToString());
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("field", sb.ToString(), Field.Store.NO));
            w.AddDocument(doc);
            IndexReader r = w.GetReader();
            AssertEquals(1, r.Leaves().Count);
            Lucene.Index.TermsEnum te = r.Leaves()[0].Reader().Terms("field").GetEnumerator();
            for (int i = 0; i <= termCount; i++)
            {
                AssertTrue("term '" + termsList[i].Utf8ToString() + "' should exist but doesn't", te.SeekExact(termsList[i]));
            }

            for (int i = termCount + 1; i < termsList.Count; i++)
            {
                AssertFalse("term '" + termsList[i] + "' shouldn't exist but does", te.SeekExact(termsList[i]));
            }

            r.Dispose();
            w.Dispose();
        }

        dir.Dispose();
    }

    // LUCENE-7576
    public virtual void TestIntersectRegexp()
    {
        Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "foobar", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        Terms terms = MultiTerms.GetTerms(r, "field");
        CompiledAutomaton automaton = new CompiledAutomaton(new RegExp("do_not_match_anything").ToAutomaton());
        string message = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            terms.Intersect(automaton, null);
        })).GetMessage();
        AssertEquals("please use CompiledAutomaton.getTermsEnum instead", message);
        r.Dispose();
        w.Dispose();
        d.Dispose();
    }

    // LUCENE-7576
    public virtual void TestInvalidAutomatonTermsEnum()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AutomatonTermsEnum(TermsEnum.EMPTY, new CompiledAutomaton(Automata.MakeString("foo")));
        }));
    }
}