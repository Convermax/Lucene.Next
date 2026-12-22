using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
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

namespace Lucene.Misc.Search;
public class TestDiversifiedTopDocsCollector : LuceneTestCase
{
    public virtual void TestNonDiversifiedResults()
    {
        int numberOfTracksOnCompilation = 10;
        int expectedMinNumOfBeatlesHits = 5;
        TopDocs res = searcher.Search(GetTestQuery(), numberOfTracksOnCompilation);
        AssertEquals(numberOfTracksOnCompilation, res.scoreDocs.Length);
        // due to randomization of segment merging in tests the exact number of Beatles hits
        // selected varies between 5 and 6 but we prove the point they are over-represented
        // in our result set using a standard search.
        AssertTrue(GetMaxNumRecordsPerArtist(res.scoreDocs) >= expectedMinNumOfBeatlesHits);
    }

    public virtual void TestFirstPageDiversifiedResults()
    {
        // Using a diversified collector we can limit the results from
        // any one artist.
        int requiredMaxHitsPerArtist = 2;
        int numberOfTracksOnCompilation = 10;
        TopDocs results = DoDiversifiedSearch(numberOfTracksOnCompilation, requiredMaxHitsPerArtist);
        ScoreDoc[] sd = results.scoreDocs;
        AssertEquals(numberOfTracksOnCompilation, sd.Length);
        AssertTrue(GetMaxNumRecordsPerArtist(sd) <= requiredMaxHitsPerArtist);
    }

    public virtual void TestSecondPageResults()
    {
        int numberOfTracksPerCompilation = 10;
        int numberOfCompilations = 2;
        int requiredMaxHitsPerArtist = 1;
        // Volume 2 of our hits compilation - start at position 10
        TopDocs td = DoDiversifiedSearch(numberOfTracksPerCompilation * numberOfCompilations, requiredMaxHitsPerArtist);
        ScoreDoc[] volume2 = ArrayUtil.CopyOfSubArray(td.scoreDocs, numberOfTracksPerCompilation, numberOfTracksPerCompilation * numberOfCompilations);
        AssertEquals(numberOfTracksPerCompilation, volume2.Length);
        AssertTrue(GetMaxNumRecordsPerArtist(volume2) <= requiredMaxHitsPerArtist);
    }

    public virtual void TestInvalidArguments()
    {
        int numResults = 5;
        // Create an empty collector to exercise topDocs() argument validation
        DiversifiedTopDocsCollector tdc = new HashedDocValuesDiversifiedCollector(numResults, 15, "artist");
        // start < 0 throws
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => tdc.TopDocs(-1)));
        AssertEquals("Expected value of starting position is between 0 and 0, got -1", expected.GetMessage());
        // start > pq.size() (pq is empty; any positive start is out of range)
        AssertEquals(0, tdc.TopDocs(numResults + 1).scoreDocs.Length);
        // start == pq.size() == 0
        AssertEquals(0, tdc.TopDocs(0).scoreDocs.Length);
        // howMany < 0
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => tdc.TopDocs(0, -1)));
        AssertEquals("Number of hits requested must be greater than 0 but value was -1", expected.GetMessage());
        // howMany == 0
        AssertEquals(0, tdc.TopDocs(0, 0).scoreDocs.Length);
        // Verify start == pq.size() returns empty with a non-empty collector
        HashedDocValuesDiversifiedCollector populated = new HashedDocValuesDiversifiedCollector(numResults, 15, "artist");
        Weight w = searcher.CreateWeight(searcher.Rewrite(GetTestQuery()), ScoreMode.COMPLETE, 1F);
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            LeafCollector lc = populated.GetLeafCollector(ctx);
            BulkScorer bs = w.BulkScorer(ctx);
            if (bs != null)
            {
                bs.Score(lc, ctx.Reader().GetLiveDocs(), 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        int collectedCount = populated.TopDocs().scoreDocs.Length;
        AssertTrue(collectedCount > 0);
        AssertEquals(0, populated.TopDocs(collectedCount).scoreDocs.Length);
    }

    // Diversifying collector that looks up de-dup keys using SortedDocValues
    // from a top-level Reader
    private sealed class DocValuesDiversifiedCollector : DiversifiedTopDocsCollector
    {
        private SortedDocValues sdv;
        public DocValuesDiversifiedCollector(int size, int maxHitsPerKey) : base(size, maxHitsPerKey)
        {
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            if (sdv == null)
            {
                sdv = MultiDocValues.GetSortedValues(ReaderUtil.GetTopLevelContext(context).Reader(), "artist");
            }

            return base.GetLeafCollector(context);
        }

        protected override NumericDocValues GetKeys(LeafReaderContext context)
        {
            return new AnonymousNumericDocValues(this, context);
        }

        private sealed class AnonymousNumericDocValues : NumericDocValues
        {
            public override int DocID()
            {
                return this.pclass.sdv.DocID() - context.docBase;
            }

            public override int NextDoc()
            {
                return this.pclass.sdv.NextDoc() - context.docBase;
            }

            public override int Advance(int target)
            {
                return this.pclass.sdv.Advance(target + context.docBase);
            }

            public override bool AdvanceExact(int target)
            {
                return this.pclass.sdv.AdvanceExact(target + context.docBase);
            }

            public override long Cost()
            {
                return 0;
            }

            public override long LongValue()
            {
                // Keys are always expressed as a long so we obtain the
                // ordinal for our String-based artist name here
                return this.pclass.sdv.OrdValue();
            }

            private readonly DocValuesDiversifiedCollector pclass;
            private readonly LeafReaderContext context;
            public AnonymousNumericDocValues(DocValuesDiversifiedCollector pclass, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.context = context;
            }
        }
    }

    // Alternative, faster implementation for converting String keys to longs
    // but with the potential for hash collisions
    private sealed class HashedDocValuesDiversifiedCollector : DiversifiedTopDocsCollector
    {
        private readonly string field;
        private SortedDocValues vals;
        public HashedDocValuesDiversifiedCollector(int size, int maxHitsPerKey, string field) : base(size, maxHitsPerKey)
        {
            this.field = field;
        }

        protected override NumericDocValues GetKeys(LeafReaderContext context)
        {
            return new AnonymousNumericDocValues1(this);
        }

        private sealed class AnonymousNumericDocValues1 : NumericDocValues
        {
            public override int DocID()
            {
                return this.pclass.vals.DocID();
            }

            public override int NextDoc()
            {
                return this.pclass.vals.NextDoc();
            }

            public override int Advance(int target)
            {
                return this.pclass.vals.Advance(target);
            }

            public override bool AdvanceExact(int target)
            {
                return this.pclass.vals.AdvanceExact(target);
            }

            public override long Cost()
            {
                return this.pclass.vals.Cost();
            }

            public override long LongValue()
            {
                return this.pclass.vals == null ? -1 : this.pclass.vals.LookupOrd(this.pclass.vals.OrdValue()).GetHashCode();
            }

            private readonly HashedDocValuesDiversifiedCollector pclass;
            public AnonymousNumericDocValues1(HashedDocValuesDiversifiedCollector pclass)
            {
                this.pclass = pclass;
            }
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            this.vals = DocValues.GetSorted(context.Reader(), field);
            return base.GetLeafCollector(context);
        }
    }

    // Test data - format is artist, song, weeks at top of charts
    private static readonly string[] hitsOfThe60s = new[]
    {
        "1966\tSPENCER DAVIS GROUP\tKEEP ON RUNNING\t1",
        "1966\tOVERLANDERS\tMICHELLE\t3",
        "1966\tNANCY SINATRA\tTHESE BOOTS ARE MADE FOR WALKIN'\t4",
        "1966\tWALKER BROTHERS\tTHE SUN AIN'T GONNA SHINE ANYMORE\t4",
        "1966\tSPENCER DAVIS GROUP\tSOMEBODY HELP ME\t2",
        "1966\tDUSTY SPRINGFIELD\tYOU DON'T HAVE TO SAY YOU LOVE ME\t1",
        "1966\tMANFRED MANN\tPRETTY FLAMINGO\t3",
        "1966\tROLLING STONES\tPAINT IT, BLACK\t1",
        "1966\tFRANK SINATRA\tSTRANGERS IN THE NIGHT\t3",
        "1966\tBEATLES\tPAPERBACK WRITER\t5",
        "1966\tKINKS\tSUNNY AFTERNOON\t2",
        "1966\tGEORGIE FAME AND THE BLUE FLAMES\tGETAWAY\t1",
        "1966\tCHRIS FARLOWE\tOUT OF TIME\t1",
        "1966\tTROGGS\tWITH A GIRL LIKE YOU\t2",
        "1966\tBEATLES\tYELLOW SUBMARINE/ELEANOR RIGBY\t4",
        "1966\tSMALL FACES\tALL OR NOTHING\t1",
        "1966\tJIM REEVES\tDISTANT DRUMS\t5",
        "1966\tFOUR TOPS\tREACH OUT I'LL BE THERE\t3",
        "1966\tBEACH BOYS\tGOOD VIBRATIONS\t2",
        "1966\tTOM JONES\tGREEN GREEN GRASS OF HOME\t4",
        "1967\tMONKEES\tI'M A BELIEVER\t4",
        "1967\tPETULA CLARK\tTHIS IS MY SONG\t2",
        "1967\tENGELBERT HUMPERDINCK\tRELEASE ME\t4",
        "1967\tNANCY SINATRA AND FRANK SINATRA\tSOMETHIN' STUPID\t2",
        "1967\tSANDIE SHAW\tPUPPET ON A STRING\t3",
        "1967\tTREMELOES\tSILENCE IS GOLDEN\t3",
        "1967\tPROCOL HARUM\tA WHITER SHADE OF PALE\t4",
        "1967\tBEATLES\tALL YOU NEED IS LOVE\t7",
        "1967\tSCOTT MCKENZIE\tSAN FRANCISCO (BE SURE TO WEAR SOME FLOWERS INYOUR HAIR)\t4",
        "1967\tENGELBERT HUMPERDINCK\tTHE LAST WALTZ\t5",
        "1967\tBEE GEES\tMASSACHUSETTS (THE LIGHTS WENT OUT IN)\t4",
        "1967\tFOUNDATIONS\tBABY NOW THAT I'VE FOUND YOU\t2",
        "1967\tLONG JOHN BALDRY\tLET THE HEARTACHES BEGIN\t2",
        "1967\tBEATLES\tHELLO GOODBYE\t5",
        "1968\tGEORGIE FAME\tTHE BALLAD OF BONNIE AND CLYDE\t1",
        "1968\tLOVE AFFAIR\tEVERLASTING LOVE\t2",
        "1968\tMANFRED MANN\tMIGHTY QUINN\t2",
        "1968\tESTHER AND ABI OFARIM\tCINDERELLA ROCKEFELLA\t3",
        "1968\tDAVE DEE, DOZY, BEAKY, MICK AND TICH\tTHE LEGEND OF XANADU\t1",
        "1968\tBEATLES\tLADY MADONNA\t2",
        "1968\tCLIFF RICHARD\tCONGRATULATIONS\t2",
        "1968\tLOUIS ARMSTRONG\tWHAT A WONDERFUL WORLD/CABARET\t4",
        "1968\tGARRY PUCKETT AND THE UNION GAP\tYOUNG GIRL\t4",
        "1968\tROLLING STONES\tJUMPING JACK FLASH\t2",
        "1968\tEQUALS\tBABY COME BACK\t3",
        "1968\tDES O'CONNOR\tI PRETEND\t1",
        "1968\tTOMMY JAMES AND THE SHONDELLS\tMONY MONY\t2",
        "1968\tCRAZY WORLD OF ARTHUR BROWN\tFIRE!\t1",
        "1968\tTOMMY JAMES AND THE SHONDELLS\tMONY MONY\t1",
        "1968\tBEACH BOYS\tDO IT AGAIN\t1",
        "1968\tBEE GEES\tI'VE GOTTA GET A MESSAGE TO YOU\t1",
        "1968\tBEATLES\tHEY JUDE\t8",
        "1968\tMARY HOPKIN\tTHOSE WERE THE DAYS\t6",
        "1968\tJOE COCKER\tWITH A LITTLE HELP FROM MY FRIENDS\t1",
        "1968\tHUGO MONTENEGRO\tTHE GOOD THE BAD AND THE UGLY\t4",
        "1968\tSCAFFOLD\tLILY THE PINK\t3",
        "1969\tMARMALADE\tOB-LA-DI, OB-LA-DA\t1",
        "1969\tSCAFFOLD\tLILY THE PINK\t1",
        "1969\tMARMALADE\tOB-LA-DI, OB-LA-DA\t2",
        "1969\tFLEETWOOD MAC\tALBATROSS\t1",
        "1969\tMOVE\tBLACKBERRY WAY\t1",
        "1969\tAMEN CORNER\t(IF PARADISE IS) HALF AS NICE\t2",
        "1969\tPETER SARSTEDT\tWHERE DO YOU GO TO (MY LOVELY)\t4",
        "1969\tMARVIN GAYE\tI HEARD IT THROUGH THE GRAPEVINE\t3",
        "1969\tDESMOND DEKKER AND THE ACES\tTHE ISRAELITES\t1",
        "1969\tBEATLES\tGET BACK\t6",
        "1969\tTOMMY ROE\tDIZZY\t1",
        "1969\tBEATLES\tTHE BALLAD OF JOHN AND YOKO\t3",
        "1969\tTHUNDERCLAP NEWMAN\tSOMETHING IN THE AIR\t3",
        "1969\tROLLING STONES\tHONKY TONK WOMEN\t5",
        "1969\tZAGER AND EVANS\tIN THE YEAR 2525 (EXORDIUM AND TERMINUS)\t3",
        "1969\tCREEDENCE CLEARWATER REVIVAL\tBAD MOON RISING\t3",
        "1969\tJANE BIRKIN AND SERGE GAINSBOURG\tJE T'AIME... MOI NON PLUS\t1",
        "1969\tBOBBIE GENTRY\tI'LL NEVER FALL IN LOVE AGAIN\t1",
        "1969\tARCHIES\tSUGAR, SUGAR\t4"
    };
    private static readonly Dictionary<string, Record> parsedRecords = new Dictionary<string, Record>();
    private Lucene.Store.Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    internal class Record
    {
        internal string year;
        internal string artist;
        internal string song;
        internal float weeks;
        internal string id;
        public Record(string id, string year, string artist, string song, float weeks) : base()
        {
            this.id = id;
            this.year = year;
            this.artist = artist;
            this.song = song;
            this.weeks = weeks;
        }

        public override string ToString()
        {
            return "Record [id=" + id + ", artist=" + artist + ", weeks=" + weeks + ", year=" + year + ", song=" + song + "]";
        }
    }

    private TopDocs DoDiversifiedSearch(int numResults, int maxResultsPerArtist)
    {
        // Alternate between implementations used for key lookups
        if (Random().NextBoolean())
        {
            // Faster key lookup but with potential for collisions on larger datasets
            return DoFuzzyDiversifiedSearch(numResults, maxResultsPerArtist);
        }
        else
        {
            // Slower key lookup but 100% accurate
            return DoAccurateDiversifiedSearch(numResults, maxResultsPerArtist);
        }
    }

    private TopDocs DoFuzzyDiversifiedSearch(int numResults, int maxResultsPerArtist)
    {
        return searcher.Search(GetTestQuery(), new AnonymousDiversifiedTopDocsCollectorManager(numResults, maxResultsPerArtist));
    }

    private sealed class AnonymousDiversifiedTopDocsCollectorManager : DiversifiedTopDocsCollectorManager<HashedDocValuesDiversifiedCollector>
    {
        private readonly int numResults;
        private readonly int maxResultsPerArtist;
        public AnonymousDiversifiedTopDocsCollectorManager(int numResults, int maxResultsPerArtist) : base(numResults, maxResultsPerArtist)
        {
            this.numResults = numResults;
            this.maxResultsPerArtist = maxResultsPerArtist;
        }

        public override HashedDocValuesDiversifiedCollector NewCollector()
        {
            return new HashedDocValuesDiversifiedCollector(numResults, maxResultsPerArtist, "artist");
        }
    }

    private TopDocs DoAccurateDiversifiedSearch(int numResults, int maxResultsPerArtist)
    {
        return searcher.Search(GetTestQuery(), new AnonymousDiversifiedTopDocsCollectorManager1(numResults, maxResultsPerArtist));
    }

    private sealed class AnonymousDiversifiedTopDocsCollectorManager1 : DiversifiedTopDocsCollectorManager<DocValuesDiversifiedCollector>
    {
        private readonly int numResults;
        private readonly int maxResultsPerArtist;
        public AnonymousDiversifiedTopDocsCollectorManager1(int numResults, int maxResultsPerArtist) : base(numResults, maxResultsPerArtist)
        {
            this.numResults = numResults;
            this.maxResultsPerArtist = maxResultsPerArtist;
        }

        public override DocValuesDiversifiedCollector NewCollector()
        {
            return new DocValuesDiversifiedCollector(numResults, maxResultsPerArtist);
        }
    }

    private Query GetTestQuery()
    {
        BooleanQuery.Builder testQuery = new BooleanQuery.Builder();
        testQuery.Add(new BooleanClause(new TermQuery(new Term("year", "1966")), Occur.SHOULD));
        testQuery.Add(new BooleanClause(new TermQuery(new Term("year", "1967")), Occur.SHOULD));
        testQuery.Add(new BooleanClause(new TermQuery(new Term("year", "1968")), Occur.SHOULD));
        testQuery.Add(new BooleanClause(new TermQuery(new Term("year", "1969")), Occur.SHOULD));
        return new DocValueScoreQuery(this, testQuery.Build(), "weeksAtNumberOne");
    }

    public override void SetUp()
    {
        base.SetUp();
        // populate an index with documents - artist, song and weeksAtNumberOne
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field yearField = NewTextField("year", "", Field.Store.NO);
        SortedDocValuesField artistField = new SortedDocValuesField("artist", new BytesRef(""));
        Lucene.Document.Field weeksAtNumberOneField = new FloatDocValuesField("weeksAtNumberOne", 0.0F);
        Lucene.Document.Field weeksStoredField = new StoredField("weeks", 0.0F);
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.YES);
        Lucene.Document.Field songField = NewTextField("song", "", Field.Store.NO);
        Lucene.Document.Field storedArtistField = NewTextField("artistName", "", Field.Store.NO);
        doc.Add(idField);
        doc.Add(weeksAtNumberOneField);
        doc.Add(storedArtistField);
        doc.Add(songField);
        doc.Add(weeksStoredField);
        doc.Add(yearField);
        doc.Add(artistField);
        parsedRecords.Clear();
        for (int i = 0; i < hitsOfThe60s.Length; i++)
        {
            string[] cols = hitsOfThe60s[i].Split("\t");
            Record record = new Record(Convert.ToString(i), cols[0], cols[1], cols[2], float.Parse(cols[3]));
            parsedRecords.Put(record.id, record);
            idField.SetStringValue(record.id);
            yearField.SetStringValue(record.year);
            storedArtistField.SetStringValue(record.artist);
            artistField.SetBytesValue(new BytesRef(record.artist));
            songField.SetStringValue(record.song);
            weeksStoredField.SetFloatValue(record.weeks);
            weeksAtNumberOneField.SetFloatValue(record.weeks);
            writer.AddDocument(doc);
            if (i % 10 == 0)
            {
                // Causes the creation of multiple segments for our test
                writer.Commit();
            }
        }

        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
    }


    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        dir = null;
        base.Dispose();
    }

    private int GetMaxNumRecordsPerArtist(ScoreDoc[] sd)
    {
        int result = 0;
        Dictionary<string, int> artistCounts = new Dictionary<string, int>();
        for (int i = 0; i < sd.Length; i++)
        {
            Lucene.Document.Document doc = reader.StoredFields().Document(sd[i].doc);
            Record record = parsedRecords[doc["id"]];
            int? count = artistCounts.GetValueOrDefaultNullable(record.artist);
            int newCount = 1;
            if (count != null)
            {
                newCount = count.IntValue() + 1;
            }

            result = Math.Max(result, newCount);
            artistCounts.Put(record.artist, newCount);
        }

        return result;
    }

    private sealed class DocValueScoreQuery : Query
    {
        private readonly TestDiversifiedTopDocsCollector pclass;
        private readonly Query query;
        private readonly string scoreField;
        internal DocValueScoreQuery(TestDiversifiedTopDocsCollector pclass, Query query, string scoreField)
        {
            this.pclass = pclass;
            this.query = query;
            this.scoreField = scoreField;
        }

        public override string ToString(string field)
        {
            return "DocValueScore(" + query.ToString(field) + ")";
        }

        public override bool Equals(Query obj)
        {
            if (obj is DocValueScoreQuery == false)
            {
                return false;
            }

            return query.Equals(((DocValueScoreQuery)(obj)).query);
        }

        public override int GetHashCode()
        {
            int h = GetType().GetHashCode();
            h = 31 * h + query.GetHashCode();
            h = 31 * h + scoreField.GetHashCode();
            return h;
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query rewritten = query.Rewrite(indexSearcher);
            if (rewritten != query)
            {
                return new DocValueScoreQuery(pclass, rewritten, scoreField);
            }

            return base.Rewrite(indexSearcher);
        }

        public override void Visit(QueryVisitor visitor)
        {
            query.Visit(visitor);
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            if (scoreMode.NeedsScores() == false)
            {
                return query.CreateWeight(searcher, scoreMode, boost);
            }

            Weight inner = query.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, boost);
            return new AnonymousWeight(this, this, inner);
        }

        private sealed class AnonymousScorer : Scorer
        {
            public override float Score()
            {
                if (scoreFactors.AdvanceExact(DocID()))
                {
                    return FloatUtils.IntBitsToFloat((int)(scoreFactors.LongValue()));
                }

                return 0;
            }

            public override float GetMaxScore(int upTo)
            {
                return float.PositiveInfinity;
            }

            public override DocIdSetIterator GetEnumerator()
            {
                return innerScorer.GetEnumerator();
            }

            public override int DocID()
            {
                return innerScorer.DocID();
            }

            private readonly NumericDocValues scoreFactors;
            private readonly Lucene.Search.Scorer innerScorer;
            public AnonymousScorer(NumericDocValues scoreFactors, Lucene.Search.Scorer innerScorer)
            {
                this.scoreFactors = scoreFactors;
                this.innerScorer = innerScorer;
            }
        }

        private sealed class AnonymousWeight : Weight
        {
            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var scorerSupplier = inner.ScorerSupplier(context);
                if (scorerSupplier == null)
                    return null;
                var innerScorer = scorerSupplier[long.MaxValue];
                NumericDocValues scoreFactors = DocValues.GetNumeric(context.Reader(), this.pclass.scoreField);
                var scorer = new AnonymousScorer(scoreFactors, innerScorer);
                return new DefaultScorerSupplier(scorer);
            }

            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                Scorer s = Scorer(context);
                if (s != null)
                {
                    int advanced = s.GetEnumerator().Advance(doc);
                    if (doc != advanced)
                    {
                        return Explanation.Match(s.Score(), "match");
                    }
                }

                return Explanation.NoMatch("no match");
            }

            private readonly Lucene.Search.Query query;
            private readonly DocValueScoreQuery pclass;
            private readonly Weight inner;
            public AnonymousWeight(Lucene.Search.Query query, DocValueScoreQuery pclass, Weight inner) : base(query)
            {
                this.pclass = pclass;
                this.inner = inner;
            }
        }
    }
}