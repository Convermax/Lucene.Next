using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Function.Valuesource;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Queries.Function;
[SkippableFact]
public abstract class FunctionTestSetup : LuceneTestCase
{
    /// <summary>
    /// Actual score computation order is slightly different than assumptios this allows for a small
    /// amount of variation
    /// </summary>
    protected static readonly float TEST_SCORE_TOLERANCE_DELTA = 0.001F;
    // select a primary number > 2
    protected static readonly int N_DOCS = 17;
    protected static readonly string ID_FIELD = "id";
    protected static readonly string TEXT_FIELD = "text";
    protected static readonly string INT_FIELD = "iii";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #INT_FIELD} when
    /// used with MIN selector
    /// </summary>
    protected static readonly string INT_FIELD_MV_MIN = "iii_min";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #INT_FIELD} when
    /// used with MAX selector
    /// </summary>
    protected static readonly string INT_FIELD_MV_MAX = "iii_max";
    protected static readonly string FLOAT_FIELD = "fff";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #FLOAT_FIELD} when
    /// used with MIN selector
    /// </summary>
    protected static readonly string FLOAT_FIELD_MV_MIN = "fff_min";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #FLOAT_FIELD} when
    /// used with MAX selector
    /// </summary>
    protected static readonly string FLOAT_FIELD_MV_MAX = "fff_max";
    protected ValueSource INT_VALUESOURCE = new IntFieldSource(INT_FIELD);
    protected ValueSource INT_MV_MIN_VALUESOURCE = new MultiValuedIntFieldSource(INT_FIELD_MV_MIN, SortedNumericSelector.Type.MIN);
    protected ValueSource INT_MV_MAX_VALUESOURCE = new MultiValuedIntFieldSource(INT_FIELD_MV_MAX, SortedNumericSelector.Type.MAX);
    protected ValueSource FLOAT_VALUESOURCE = new FloatFieldSource(FLOAT_FIELD);
    protected ValueSource FLOAT_MV_MIN_VALUESOURCE = new MultiValuedFloatFieldSource(FLOAT_FIELD_MV_MIN, SortedNumericSelector.Type.MIN);
    protected ValueSource FLOAT_MV_MAX_VALUESOURCE = new MultiValuedFloatFieldSource(FLOAT_FIELD_MV_MAX, SortedNumericSelector.Type.MAX);
    private static readonly string[] DOC_TEXT_LINES = new[]
    {
        "Well, this is just some plain text we use for creating the ",
        "test documents. It used to be a text from an online collection ",
        "devoted to first aid, but if there was there an (online) lawyers ",
        "first aid collection with legal advices, \"it\" might have quite ",
        "probably advised one not to include \"it\"'s text or the text of ",
        "any other online collection in one's code, unless one has money ",
        "that one don't need and one is happy to donate for lawyers ",
        "charity. Anyhow at some point, rechecking the usage of this text, ",
        "it became uncertain that this text is free to use, because ",
        "the web site in the disclaimer of he eBook containing that text ",
        "was not responding anymore, and at the same time, in projGut, ",
        "searching for first aid no longer found that eBook as well. ",
        "So here we are, with a perhaps much less interesting ",
        "text for the test, but oh much much safer. "
    };
    protected static Lucene.Store.Directory dir;
    protected static Analyzer anlzr;

    [AfterClass]
    public static void AfterClassFunctionTestSetup()
    {
        dir.Dispose();
        dir = null;
        anlzr.Dispose();
        anlzr = null;
    }

    protected static void CreateIndex(bool doMultiSegment)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: setUp");
        }

        // prepare a small index with just a few documents.
        dir = NewDirectory();
        anlzr = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(anlzr).SetMergePolicy(NewLogMergePolicy());
        if (doMultiSegment)
        {
            iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 2, 7));
        }

        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        // add docs not exactly in natural ID order, to verify we do check the order of docs by scores
        int remaining = N_DOCS;
        bool[] done = new bool[N_DOCS];
        int i = 0;
        while (remaining > 0)
        {
            if (done[i])
            {
                throw new Exception("to set this test correctly N_DOCS=" + N_DOCS + " must be primary and greater than 2!");
            }

            AddDoc(iw, i);
            done[i] = true;
            i = (i + 4) % N_DOCS;
            remaining--;
        }

        if (!doMultiSegment)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: setUp full merge");
            }

            iw.ForceMerge(1);
        }

        iw.Dispose();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: setUp done close");
        }
    }

    private static void AddDoc(RandomIndexWriter iw, int i)
    {
        Lucene.Document.Document d = new Lucene.Document.Document();
        Lucene.Document.Field f;
        int scoreAndID = i + 1;
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetTokenized(false);
        customType.SetOmitNorms(true);
        // for debug purposes
        f = NewField(ID_FIELD, Id2String(scoreAndID), customType);
        d.Add(f);
        d.Add(new SortedDocValuesField(ID_FIELD, new BytesRef(Id2String(scoreAndID))));
        FieldType customType2 = new FieldType(TextField.TYPE_NOT_STORED);
        customType2.SetOmitNorms(true);
        f = NewField(TEXT_FIELD, "text of doc" + scoreAndID + TextLine(i), customType2); // for regular search
        d.Add(f);
        // for function scoring
        f = new StoredField(INT_FIELD, scoreAndID);
        d.Add(f);
        d.Add(new NumericDocValuesField(INT_FIELD, scoreAndID));
        // for function scoring
        f = new StoredField(FLOAT_FIELD, scoreAndID);
        d.Add(f);
        d.Add(new NumericDocValuesField(FLOAT_FIELD, FloatUtils.FloatToRawIntBits(scoreAndID)));
        f = new StoredField(INT_FIELD_MV_MIN, scoreAndID);
        d.Add(f);
        f = new StoredField(INT_FIELD_MV_MIN, scoreAndID + 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(INT_FIELD_MV_MIN, scoreAndID));
        d.Add(new SortedNumericDocValuesField(INT_FIELD_MV_MIN, scoreAndID + 1));
        f = new StoredField(INT_FIELD_MV_MAX, scoreAndID);
        d.Add(f);
        f = new StoredField(INT_FIELD_MV_MAX, scoreAndID - 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(INT_FIELD_MV_MAX, scoreAndID));
        d.Add(new SortedNumericDocValuesField(INT_FIELD_MV_MAX, scoreAndID - 1));
        f = new StoredField(FLOAT_FIELD_MV_MIN, scoreAndID);
        d.Add(f);
        f = new StoredField(FLOAT_FIELD_MV_MIN, scoreAndID + 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(FLOAT_FIELD_MV_MIN, NumericUtils.FloatToSortableInt(scoreAndID)));
        d.Add(new SortedNumericDocValuesField(FLOAT_FIELD_MV_MIN, NumericUtils.FloatToSortableInt(scoreAndID + 1)));
        f = new StoredField(FLOAT_FIELD_MV_MAX, scoreAndID);
        d.Add(f);
        f = new StoredField(FLOAT_FIELD_MV_MAX, scoreAndID - 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(FLOAT_FIELD_MV_MAX, NumericUtils.FloatToSortableInt(scoreAndID)));
        d.Add(new SortedNumericDocValuesField(FLOAT_FIELD_MV_MAX, NumericUtils.FloatToSortableInt(scoreAndID - 1)));
        iw.AddDocument(d);
        Log("added: " + d);
    }

    // 17 --> ID00017
    protected static string Id2String(int scoreAndID)
    {
        string s = "000000000" + scoreAndID;
        int n = ("" + N_DOCS).Length + 3;
        int k = s.Length - n;
        return "ID" + s.Substring(k);
    }

    // some text line for regular search
    private static string TextLine(int docNum)
    {
        return DOC_TEXT_LINES[docNum % DOC_TEXT_LINES.Length];
    }

    // extract expected doc score from its ID Field: "ID7" --> 7.0
    protected static float ExpectedFieldScore(string docIDFieldVal)
    {
        return float.Parse(docIDFieldVal.Substring(2));
    }

    // debug messages (change DBG to true for anything to print)
    protected static void Log(object o)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println(o.ToString());
        }
    }
}