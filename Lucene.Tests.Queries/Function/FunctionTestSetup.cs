using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Queries.Function;

[SkippableFact]
public abstract class FunctionTestSetup : LuceneTestCase
{
    /// <summary>
    /// Actual score computation order is slightly different than assumptios this allows for a small
    /// amount of variation
    /// </summary>
    protected static readonly float TestScoreToleranceDelta = 0.001F;
    // select a primary number > 2
    protected static readonly int NDocs = 17;
    protected static readonly string IdField = "id";
    protected static readonly string TextFieldName = "text";
    protected static readonly string IntFieldName = "iii";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #IntFieldName} when
    /// used with MIN selector
    /// </summary>
    protected static readonly string IntFieldMvMin = "iii_min";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #IntFieldName} when
    /// used with MAX selector
    /// </summary>
    protected static readonly string IntFieldMvMax = "iii_max";
    protected static readonly string FloatFieldName = "fff";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #FloatFieldName} when
    /// used with MIN selector
    /// </summary>
    protected static readonly string FloatFieldMvMin = "fff_min";
    /// <summary>
    /// This field is multiValued and should give the exact same results as {@link #FloatFieldName} when
    /// used with MAX selector
    /// </summary>
    protected static readonly string FloatFieldMvMax = "fff_max";
    protected ValueSource IntValuesource = new IntFieldSource(IntFieldName);
    protected ValueSource IntMvMinValuesource = new MultiValuedIntFieldSource(IntFieldMvMin, SortedNumericSelector.Type.Min);
    protected ValueSource IntMvMaxValuesource = new MultiValuedIntFieldSource(IntFieldMvMax, SortedNumericSelector.Type.Max);
    protected ValueSource FloatValuesource = new FloatFieldSource(FloatFieldName);
    protected ValueSource FloatMvMinValuesource = new MultiValuedFloatFieldSource(FloatFieldMvMin, SortedNumericSelector.Type.Min);
    protected ValueSource FloatMvMaxValuesource = new MultiValuedFloatFieldSource(FloatFieldMvMax, SortedNumericSelector.Type.Max);
    private static readonly string[] DocTextLines = new[]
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
    protected static Directory dir;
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
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: setUp");
        }

        // prepare a small index with just a few documents.
        dir = NewDirectory();
        anlzr = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(anlzr);
        iwc.MergePolicy = NewLogMergePolicy();
        if (doMultiSegment)
        {
            iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 2, 7);
        }

        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        // add docs not exactly in natural ID order, to verify we do check the order of docs by scores
        int remaining = NDocs;
        bool[] done = new bool[NDocs];
        int i = 0;
        while (remaining > 0)
        {
            if (done[i])
            {
                throw new Exception("to set this test correctly N_DOCS=" + NDocs + " must be primary and greater than 2!");
            }

            AddDoc(iw, i);
            done[i] = true;
            i = (i + 4) % NDocs;
            remaining--;
        }

        if (!doMultiSegment)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: setUp full merge");
            }

            iw.ForceMerge(1);
        }

        iw.Dispose();
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: setUp done close");
        }
    }

    private static void AddDoc(RandomIndexWriter iw, int i)
    {
        Document d = new Document();
        Field f;
        int scoreAndID = i + 1;
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.IsTokenized = false;
        customType.OmitNorms = true;
        // for debug purposes
        f = NewField(IdField, Id2String(scoreAndID), customType);
        d.Add(f);
        d.Add(new SortedDocValuesField(IdField, new BytesRef(Id2String(scoreAndID))));
        FieldType customType2 = new FieldType(TextField.TypeNotStored);
        customType2.OmitNorms = true;
        f = NewField(TextFieldName, "text of doc" + scoreAndID + TextLine(i), customType2); // for regular search
        d.Add(f);
        // for function scoring
        f = new StoredField(IntFieldName, scoreAndID);
        d.Add(f);
        d.Add(new NumericDocValuesField(IntFieldName, scoreAndID));
        // for function scoring
        f = new StoredField(FloatFieldName, scoreAndID);
        d.Add(f);
        d.Add(new NumericDocValuesField(FloatFieldName, FloatUtils.FloatToRawIntBits(scoreAndID)));
        f = new StoredField(IntFieldMvMin, scoreAndID);
        d.Add(f);
        f = new StoredField(IntFieldMvMin, scoreAndID + 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(IntFieldMvMin, scoreAndID));
        d.Add(new SortedNumericDocValuesField(IntFieldMvMin, scoreAndID + 1));
        f = new StoredField(IntFieldMvMax, scoreAndID);
        d.Add(f);
        f = new StoredField(IntFieldMvMax, scoreAndID - 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(IntFieldMvMax, scoreAndID));
        d.Add(new SortedNumericDocValuesField(IntFieldMvMax, scoreAndID - 1));
        f = new StoredField(FloatFieldMvMin, scoreAndID);
        d.Add(f);
        f = new StoredField(FloatFieldMvMin, scoreAndID + 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(FloatFieldMvMin, NumericUtils.FloatToSortableInt(scoreAndID)));
        d.Add(new SortedNumericDocValuesField(FloatFieldMvMin, NumericUtils.FloatToSortableInt(scoreAndID + 1)));
        f = new StoredField(FloatFieldMvMax, scoreAndID);
        d.Add(f);
        f = new StoredField(FloatFieldMvMax, scoreAndID - 1);
        d.Add(f);
        d.Add(new SortedNumericDocValuesField(FloatFieldMvMax, NumericUtils.FloatToSortableInt(scoreAndID)));
        d.Add(new SortedNumericDocValuesField(FloatFieldMvMax, NumericUtils.FloatToSortableInt(scoreAndID - 1)));
        iw.AddDocument(d);
        Log("added: " + d);
    }

    // 17 --> ID00017
    protected static string Id2String(int scoreAndID)
    {
        string s = "000000000" + scoreAndID;
        int n = ("" + NDocs).Length + 3;
        int k = s.Length - n;
        return "ID" + s.Substring(k);
    }

    // some text line for regular search
    private static string TextLine(int docNum)
    {
        return DocTextLines[docNum % DocTextLines.Length];
    }

    // extract expected doc score from its ID Field: "ID7" --> 7.0
    protected static float ExpectedFieldScore(string docIDFieldVal)
    {
        return float.Parse(docIDFieldVal.Substring(2));
    }

    // debug messages (change DBG to true for anything to print)
    protected static void Log(object o)
    {
        if (Verbose)
        {
            JavaSystem.Out.Println(o.ToString());
        }
    }
}
