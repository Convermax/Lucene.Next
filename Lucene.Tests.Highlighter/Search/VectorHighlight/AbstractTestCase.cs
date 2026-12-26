using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.VectorHighlight;

public abstract class AbstractTestCase : LuceneTestCase
{
    protected static readonly string F = "f";
    protected static readonly string F1 = "f1";
    protected static readonly string F2 = "f2";
    protected Directory dir;
    protected Analyzer analyzerW;
    protected Analyzer analyzerB;
    protected Analyzer analyzerK;
    protected IndexReader reader;
    protected IndexSearcher searcher;

    protected static readonly string[] shortMVValues = new string[] { "", "", "a b c", "", /* empty data in multi valued field */ "d e" };

    protected static readonly string[] longMVValues = new string[] { "Followings are the examples of customizable parameters and actual examples of customization:", "The most search engines use only one of these methods. Even the search engines that says they can use the both methods basically" };

    // test data for LUCENE-1448 bug
    protected static readonly string[] biMVValues = new string[] { "\nLucene/Solr does not require such additional hardware.", "\nWhen you talk about processing speed, the" };

    protected static readonly string[] strMVValues = new string[] { "abc", "defg", "hijkl" };

    public override void SetUp()
    {
        base.SetUp();
        analyzerW = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        analyzerB = new BigramAnalyzer();
        analyzerK = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        dir = NewDirectory();
    }

    public override void TearDown()
    {
        if (reader != null)
        {
            reader.Dispose();
            reader = null;
        }

        dir.Dispose();
        base.TearDown();
    }

    protected virtual Query Tq(string text)
    {
        return Tq(1F, text);
    }

    protected virtual Query Tq(float boost, string text)
    {
        return Tq(boost, F, text);
    }

    protected virtual Query Tq(string field, string text)
    {
        return Tq(1F, field, text);
    }

    protected virtual Query Tq(float boost, string field, string text)
    {
        Query query = new TermQuery(new Term(field, text));
        if (boost != 1F)
        {
            query = new BoostQuery(query, boost);
        }

        return query;
    }

    protected virtual Query PqF(params string[] texts)
    {
        return PqF(1F, texts);
    }

    protected virtual Query PqF(float boost, params string[] texts)
    {
        return PqF(boost, 0, texts);
    }

    protected virtual Query PqF(float boost, int slop, params string[] texts)
    {
        return Pq(boost, slop, F, texts);
    }

    protected virtual Query Pq(string field, params string[] texts)
    {
        return Pq(1F, 0, field, texts);
    }

    protected virtual Query Pq(float boost, string field, params string[] texts)
    {
        return Pq(boost, 0, field, texts);
    }

    protected virtual Query Pq(float boost, int slop, string field, params string[] texts)
    {
        Query query = new PhraseQuery(slop, field, texts);
        if (boost != 1F)
        {
            query = new BoostQuery(query, boost);
        }

        return query;
    }

    protected virtual Query Dmq(params Query[] queries)
    {
        return Dmq(0.0F, queries);
    }

    protected virtual Query Dmq(float tieBreakerMultiplier, params Query[] queries)
    {
        return new DisjunctionMaxQuery(Arrays.AsList(queries), tieBreakerMultiplier);
    }

    protected virtual void AssertCollectionQueries(ICollection<Query> actual, params Query[] expected)
    {
        AssertEquals(expected.Length, actual.Count);
        foreach (Query query in expected)
        {
            AssertTrue(actual.Contains(query));
        }
    }

    protected virtual IList<BytesRef> Analyze(string text, string field, Analyzer analyzer)
    {
        IList<BytesRef> bytesRefs = new List<BytesRef>();

        using (TokenStream tokenStream = analyzer.GetTokenStream(field, text))
        {
            ITermToBytesRefAttribute termAttribute = tokenStream.GetAttribute<ITermToBytesRefAttribute>();

            tokenStream.Reset();

            while (tokenStream.IncrementToken())
            {
                bytesRefs.Add(BytesRef.DeepCopyOf(termAttribute.BytesRef));
            }

            tokenStream.End();
        }

        return bytesRefs;
    }

    protected virtual PhraseQuery ToPhraseQuery(IList<BytesRef> bytesRefs, string field)
    {
        return new PhraseQuery(field, bytesRefs.ToArray());
    }

    internal sealed class BigramAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new BasicNGramTokenizer());
        }
    }

    internal sealed class BasicNGramTokenizer : Tokenizer
    {
        public static readonly int DefaultNSize = 2;
        public static readonly string DefaultDelimiters = " \t\n.,";
        private readonly int n;
        private readonly string delimiters;
        private int startTerm;
        private int lenTerm;
        private int startOffset;
        private int nextStartOffset;
        private int ch;
        private string snippet;
        private StringBuilder snippetBuffer;
        private static readonly int bufferSize = 4096;
        private char[] charBuffer;
        private int charBufferIndex;
        private int charBufferLen;

        public BasicNGramTokenizer() : this(DefaultNSize)
        {
        }

        public BasicNGramTokenizer(int n) : this(n, DefaultDelimiters)
        {
        }

        public BasicNGramTokenizer(string delimiters) : this(DefaultNSize, delimiters)
        {
        }

        public BasicNGramTokenizer(int n, string delimiters)
        {
            this.n = n;
            this.delimiters = delimiters;
            startTerm = 0;
            nextStartOffset = 0;
            snippet = null;
            snippetBuffer = new StringBuilder();
            charBuffer = new char[bufferSize];
            charBufferIndex = bufferSize;
            charBufferLen = 0;
            ch = 0;
            termAtt = AddAttribute<ICharTermAttribute>();
            offsetAtt = AddAttribute<IOffsetAttribute>();
        }

        internal ICharTermAttribute termAtt;
        internal IOffsetAttribute offsetAtt;

        public override bool IncrementToken()
        {
            if (!NextPartialSnippet)
                return false;
            ClearAttributes();
            termAtt.SetEmpty().Append(snippet.AsSpan(startTerm, lenTerm));
            offsetAtt.SetOffset(CorrectOffset(startOffset), CorrectOffset(startOffset + lenTerm));
            return true;
        }

        private int FinalOffset => nextStartOffset;

        public sealed override void End()
        {
            base.End();
            offsetAtt.SetOffset(FinalOffset, FinalOffset);
        }

        internal bool NextPartialSnippet
        {
            get
            {
                if (snippet != null && snippet.Length >= startTerm + 1 + n)
                {
                    startTerm++;
                    startOffset++;
                    lenTerm = n;
                    return true;
                }

                return NextSnippet;
            }
        }

        internal bool NextSnippet
        {
            get
            {
                startTerm = 0;
                startOffset = nextStartOffset;
                snippetBuffer.Delete(0, snippetBuffer.Length);
                while (true)
                {
                    if (ch != -1)
                        ch = ReadCharFromBuffer();
                    if (ch == -1)
                        break;
                    else if (!IsDelimiter(ch))
                        snippetBuffer.Append((char)ch);
                    else if (snippetBuffer.Length > 0)
                        break;
                    else
                        startOffset++;
                }

                if (snippetBuffer.Length == 0)
                    return false;
                snippet = snippetBuffer.ToString();
                lenTerm = snippet.Length >= n ? n : snippet.Length;
                return true;
            }
        }

        internal int ReadCharFromBuffer()
        {
            if (charBufferIndex >= charBufferLen)
            {
                charBufferLen = input.Read(charBuffer);
                if (charBufferLen <= 0)
                {
                    return -1;
                }

                charBufferIndex = 0;
            }

            int c = charBuffer[charBufferIndex++];
            nextStartOffset++;
            return c;
        }

        internal bool IsDelimiter(int c)
        {
            return delimiters.IndexOf(c) >= 0;
        }

        public override void Reset()
        {
            base.Reset();
            startTerm = 0;
            nextStartOffset = 0;
            snippet = null;
            snippetBuffer.SetLength(0);
            charBufferIndex = bufferSize;
            charBufferLen = 0;
            ch = 0;
        }
    }

    protected virtual void Make1d1fIndex(string value)
    {
        Make1dmfIndex(value);
    }

    protected virtual void Make1d1fIndexB(string value)
    {
        Make1dmfIndexB(value);
    }

    protected virtual void Make1dmfIndex(params string[] values)
    {
        Make1dmfIndex(analyzerW, values);
    }

    protected virtual void Make1dmfIndexB(params string[] values)
    {
        Make1dmfIndex(analyzerB, values);
    }

    // make 1 doc with multi valued field
    protected virtual void Make1dmfIndex(Analyzer analyzer, params string[] values)
    {
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(analyzer) { OpenMode = OpenMode.Create });
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorOffsets = true;
        customType.StoreTermVectorPositions = true;
        foreach (string value in values)
        {
            doc.Add(new Field(F, value, customType));
        }

        writer.AddDocument(doc);
        writer.Dispose();
        if (reader != null)
            reader.Dispose();
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
    }

    // make 1 doc with multi valued & not analyzed field
    protected virtual void Make1dmfIndexNA(params string[] values)
    {
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(analyzerK) { OpenMode = OpenMode.Create });
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorOffsets = true;
        customType.StoreTermVectorPositions = true;
        foreach (string value in values)
        {
            doc.Add(new Field(F, value, customType));
            // doc.add( new Field( F, value, Store.YES, Index.NOT_ANALYZED,
            // TermVector.WITH_POSITIONS_OFFSETS ) );
        }

        writer.AddDocument(doc);
        writer.Dispose();
        if (reader != null)
            reader.Dispose();
        reader = DirectoryReader.Open(dir);
        searcher = NewSearcher(reader);
    }

    protected virtual void MakeIndexShortMV()
    {
        //  0
        // ""
        //  1
        // ""

        //  234567
        // "a b c"
        //  0 1 2

        //  8
        // ""

        //   111
        //  9012
        // "d e"
        //  3 4
        Make1dmfIndex(shortMVValues);
    }

    protected virtual void MakeIndexLongMV()
    {
        //           11111111112222222222333333333344444444445555555555666666666677777777778888888888999
        // 012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012
        // Followings are the examples of customizable parameters and actual examples of customization:
        // 0          1   2   3        4  5            6          7   8      9        10 11

        // _______1___________________________________________________________________________________________________2
        // 999999900000000001111111111222222222233333333334444444444555555555566666666667777777777888888888899999999990000000000111111111122
        // 345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901
        // The_most_search_engines_use_only_one_of_these_methods._Even_the_search_engines_that_says_they_can_use_the_both_methods_basically
        // 12__13__(14)___(15)_____16__17___18__19_20____21_______22___23_(24)___(25)_____26___27___28___29__30__31__32___33______34
        Make1dmfIndex(longMVValues);
    }

    protected virtual void MakeIndexLongMVB()
    {
        // "*" ... LF

        //           1111111111222222222233333333334444444444555555
        // 01234567890123456789012345678901234567890123456789012345
        // *Lucene/Solr does not require such additional hardware.
        //  Lu 0        do 10    re 15   su 21       na 31
        //   uc 1        oe 11    eq 16   uc 22       al 32
        //    ce 2        es 12    qu 17   ch 23         ha 33
        //     en 3          no 13  ui 18     ad 24       ar 34
        //      ne 4          ot 14  ir 19     dd 25       rd 35
        //       e/ 5                 re 20     di 26       dw 36
        //        /S 6                           it 27       wa 37
        //         So 7                           ti 28       ar 38
        //          ol 8                           io 29       re 39
        //           lr 9                           on 30

        // 5555666666666677777777778888888888999999999
        // 6789012345678901234567890123456789012345678
        // *When you talk about processing speed, the
        //  Wh 40         ab 48     es 56         th 65
        //   he 41         bo 49     ss 57         he 66
        //    en 42         ou 50     si 58
        //       yo 43       ut 51     in 59
        //        ou 44         pr 52   ng 60
        //           ta 45       ro 53     sp 61
        //            al 46       oc 54     pe 62
        //             lk 47       ce 55     ee 63
        //                                    ed 64
        Make1dmfIndexB(biMVValues);
    }

    protected virtual void MakeIndexStrMV()
    {
        //  0123
        // "abc"

        //  34567
        // "defg"

        //     111
        //  789012
        // "hijkl"
        Make1dmfIndexNA(strMVValues);
    }
}
