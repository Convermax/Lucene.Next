using System.Globalization;
using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Queries.Mlt;

/// <summary>
/// <para>
/// Generate "more like this" similarity queries. Based on this mail:
/// </para>
/// <code>
/// Lucene does let you access the document frequency of terms, with IndexReader.docFreq().
/// Term frequencies can be computed by re-tokenizing the text, which, for a single document,
/// is usually fast enough.  But looking up the docFreq() of every term in the document is
/// probably too slow.
///
/// You can use some heuristics to prune the set of terms, to avoid calling docFreq() too much,
/// or at all.  Since you're trying to maximize a tf*idf score, you're probably most interested
/// in terms with a high tf. Choosing a tf threshold even as low as two or three will radically
/// reduce the number of terms under consideration.  Another heuristic is that terms with a
/// high idf (i.e., a low df) tend to be longer.  So you could threshold the terms by the
/// number of characters, not selecting anything less than, e.g., six or seven characters.
/// With these sorts of heuristics you can usually find small set of, e.g., ten or fewer terms
/// that do a pretty good job of characterizing a document.
///
/// It all depends on what you're trying to do.  If you're trying to eek out that last percent
/// of precision and recall regardless of computational difficulty so that you can win a TREC
/// competition, then the techniques I mention above are useless.  But if you're trying to
/// provide a "more like this" button on a search results page that does a decent job and has
/// good performance, such techniques might be useful.
///
/// An efficient, effective "more-like-this" query generator would be a great contribution, if
/// anyone's interested.  I'd imagine that it would take a Reader or a String (the document's
/// text), analyzer Analyzer, and return a set of representative terms using heuristics like those
/// above.  The frequency and length thresholds could be parameters, etc.
///
/// Doug
/// </code>
/// <para>
/// <para><b>Initial Usage</b></para>
/// </para>
/// <para>
/// This class has lots of options to try to make it efficient and flexible. The simplest possible
/// usage is as follows. The bold fragment is specific to this class. <br/>
/// </para>
/// <code>
/// IndexReader ir = ...
/// IndexSearcher is = ...
///
/// MoreLikeThis mlt = new MoreLikeThis(ir);
/// Reader target = ... // orig source of doc you want to find similarities to
/// Query query = mlt.like( target);
///
/// TopDocs topDocs = is.search(query, 10);
/// // now the usual iteration thru 'topDocs' - the only thing to watch for is to make sure
/// // you ignore the doc if it matches your 'target' document, as it should be similar to itself
/// </code>
/// <para>
/// Thus you:
/// </para>
/// <list type="number">
/// <item><description>do your normal, Lucene setup for searching,</description></item>
/// <item><description>create a MoreLikeThis,</description></item>
/// <item><description>get the text of the doc you want to find similarities to</description></item>
/// <item><description>then call one of the like() calls to generate a similarity query</description></item>
/// <item><description>call the searcher to find the similar docs</description></item>
/// </list>
/// <para>
/// <br/>
///
/// <para><b>More Advanced Usage</b></para>
/// </para>
/// <para>
/// You may want to use setFieldNames(...) so you can examine multiple
/// fields (e.g. body and title) for similarity.
/// </para>
/// <para>
/// Depending on the size of your index and the size and makeup of your documents you may want to
/// call the other set methods to control how the similarity queries are generated:
/// </para>
/// <list type="bullet">
/// <item><description>setMinTermFreq(...)</description></item>
/// <item><description>setMinDocFreq(...)</description></item>
/// <item><description>setMaxDocFreq(...)</description></item>
/// <item><description>setMaxDocFreqPct(...)</description></item>
/// <item><description>setMinWordLen(...)</description></item>
/// <item><description>setMaxWordLen(...)</description></item>
/// <item><description>setMaxQueryTerms(...)</description></item>
/// <item><description>setMaxNumTokensParsed(...)</description></item>
/// <item><description>setStopWord(...)</description></item>
/// </list>
/// <para>
/// <br/>
/// &lt;hr&gt;
/// </para>
/// <code>
/// Changes: Mark Harwood 29/02/04
/// Some bugfixing, some refactoring, some optimisation.
/// - bugfix: retrieveTerms(int docNum) was not working for indexes without a termvector -added missing code
/// - bugfix: No significant terms being created for fields with a termvector - because
/// was only counting one occurrence per term/field pair in calculations(ie not including frequency info from TermVector)
/// - refactor: moved common code into isNoiseWord()
/// - optimise: when no termvector support available - used maxNumTermsParsed to limit amount of tokenization
/// </code>
/// </summary>
public sealed class MoreLikeThis
{
    /// <summary>
    /// Default maximum number of tokens to parse in each example doc field that is not stored with
    /// TermVector support.
    /// </summary>
    /// <seealso cref="GetMaxNumTokensParsed"/>
    public static readonly int DEFAULT_MAX_NUM_TOKENS_PARSED = 5000;
    /// <summary>
    /// Ignore terms with less than this frequency in the source doc.
    /// </summary>
    /// <seealso cref="GetMinTermFreq"/>
    /// <seealso cref="SetMinTermFreq"/>
    public static readonly int DEFAULT_MIN_TERM_FREQ = 2;
    /// <summary>
    /// Ignore words which do not occur in at least this many docs.
    /// </summary>
    /// <seealso cref="GetMinDocFreq"/>
    /// <seealso cref="SetMinDocFreq"/>
    public static readonly int DEFAULT_MIN_DOC_FREQ = 5;
    /// <summary>
    /// Ignore words which occur in more than this many docs.
    /// </summary>
    /// <seealso cref="GetMaxDocFreq"/>
    /// <seealso cref="SetMaxDocFreq"/>
    /// <seealso cref="SetMaxDocFreqPct"/>
    public static readonly int DEFAULT_MAX_DOC_FREQ = int.MaxValue;
    /// <summary>
    /// Boost terms in query based on score.
    /// </summary>
    /// <seealso cref="IsBoost"/>
    /// <seealso cref="SetBoost"/>
    public static readonly bool DEFAULT_BOOST = false;
    /// <summary>
    /// Default field names. Null is used to specify that the field names should be looked up at
    /// runtime from the provided reader.
    /// </summary>
    public static readonly string[] DEFAULT_FIELD_NAMES = new string[]
    {
        "contents"
    };
    /// <summary>
    /// Ignore words less than this length or if 0 then this has no effect.
    /// </summary>
    /// <seealso cref="GetMinWordLen"/>
    /// <seealso cref="SetMinWordLen"/>
    public static readonly int DEFAULT_MIN_WORD_LENGTH = 0;
    /// <summary>
    /// Ignore words greater than this length or if 0 then this has no effect.
    /// </summary>
    /// <seealso cref="GetMaxWordLen"/>
    /// <seealso cref="SetMaxWordLen"/>
    public static readonly int DEFAULT_MAX_WORD_LENGTH = 0;
    /// <summary>
    /// Default set of stopwords. If null means to allow stop words.
    /// </summary>
    /// <seealso cref="SetStopWords"/>
    /// <seealso cref="GetStopWords"/>
    public static readonly HashSet<object> DEFAULT_STOP_WORDS = null;
    /// <summary>
    /// Current set of stop words.
    /// </summary>
    private HashSet<object> stopWords = DEFAULT_STOP_WORDS;
    /// <summary>
    /// Return a Query with no more than this many terms.
    /// </summary>
    /// <remarks>See <c>IndexSearcher.GetMaxClauseCount</c></remarks>
    /// <seealso cref="GetMaxQueryTerms"/>
    /// <seealso cref="SetMaxQueryTerms"/>
    public static readonly int DEFAULT_MAX_QUERY_TERMS = 25;
    /// <summary>
    /// Analyzer that will be used to parse the doc.
    /// </summary>
    private Analyzer analyzer = null;
    /// <summary>
    /// Ignore words less frequent that this.
    /// </summary>
    private int minTermFreq = DEFAULT_MIN_TERM_FREQ;
    /// <summary>
    /// Ignore words which do not occur in at least this many docs.
    /// </summary>
    private int minDocFreq = DEFAULT_MIN_DOC_FREQ;
    /// <summary>
    /// Ignore words which occur in more than this many docs.
    /// </summary>
    private int maxDocFreq = DEFAULT_MAX_DOC_FREQ;
    /// <summary>
    /// Should we apply a boost to the Query based on the scores?
    /// </summary>
    private bool boost = DEFAULT_BOOST;
    /// <summary>
    /// Field name we'll analyze.
    /// </summary>
    private string[] fieldNames = DEFAULT_FIELD_NAMES;
    /// <summary>
    /// The maximum number of tokens to parse in each example doc field that is not stored with
    /// TermVector support
    /// </summary>
    private int maxNumTokensParsed = DEFAULT_MAX_NUM_TOKENS_PARSED;
    /// <summary>
    /// Ignore words if less than this len.
    /// </summary>
    private int minWordLen = DEFAULT_MIN_WORD_LENGTH;
    /// <summary>
    /// Ignore words if greater than this len.
    /// </summary>
    private int maxWordLen = DEFAULT_MAX_WORD_LENGTH;
    /// <summary>
    /// Don't return a query longer than this.
    /// </summary>
    private int maxQueryTerms = DEFAULT_MAX_QUERY_TERMS;
    // = new DefaultSimilarity();
    /// <summary>
    /// For idf() calculations.
    /// </summary>
    private TFIDFSimilarity similarity;
    /// <summary>
    /// IndexReader to use
    /// </summary>
    private readonly IndexReader ir;
    /// <summary>
    /// Boost factor to use when boosting the terms
    /// </summary>
    private float boostFactor = 1;
    /// <summary>
    /// Returns the boost factor used when boosting terms
    /// </summary>
    /// <returns>the boost factor used when boosting terms</returns>
    /// <seealso cref="SetBoostFactor(float)"/>
    public float GetBoostFactor()
    {
        return boostFactor;
    }

    /// <summary>
    /// Sets the boost factor to use when boosting terms
    /// </summary>
    /// <seealso cref="GetBoostFactor()"/>
    public void SetBoostFactor(float boostFactor)
    {
        this.boostFactor = boostFactor;
    }

    /// <summary>
    /// Constructor requiring an IndexReader.
    /// </summary>
    public MoreLikeThis(IndexReader ir) : this(ir, new ClassicSimilarity())
    {
    }

    public MoreLikeThis(IndexReader ir, TFIDFSimilarity sim)
    {
        this.ir = ir;
        this.similarity = sim;
    }

    public TFIDFSimilarity GetSimilarity()
    {
        return similarity;
    }

    public void SetSimilarity(TFIDFSimilarity similarity)
    {
        this.similarity = similarity;
    }

    /// <summary>
    /// Returns an analyzer that will be used to parse source doc with. The default analyzer is not
    /// set.
    /// </summary>
    /// <returns>the analyzer that will be used to parse source doc with.</returns>
    public Analyzer GetAnalyzer()
    {
        return analyzer;
    }

    /// <summary>
    /// Sets the analyzer to use. An analyzer is not required for generating a query with the <see cref="Like(int)"/> method, all other 'like' methods require an analyzer.
    /// </summary>
    /// <param name="analyzer">the analyzer to use to tokenize text.</param>
    public void SetAnalyzer(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    /// <summary>
    /// Returns the frequency below which terms will be ignored in the source doc. The default
    /// frequency is the <see cref="DEFAULT_MIN_TERM_FREQ"/>.
    /// </summary>
    /// <returns>the frequency below which terms will be ignored in the source doc.</returns>
    public int GetMinTermFreq()
    {
        return minTermFreq;
    }

    /// <summary>
    /// Sets the frequency below which terms will be ignored in the source doc.
    /// </summary>
    /// <param name = "minTermFreq">the frequency below which terms will be ignored in the source doc.</param>
    public void SetMinTermFreq(int minTermFreq)
    {
        this.minTermFreq = minTermFreq;
    }

    /// <summary>
    /// Returns the frequency at which words will be ignored which do not occur in at least this many
    /// docs. The default frequency is <see cref="DEFAULT_MIN_DOC_FREQ"/>.
    /// </summary>
    /// <returns>the frequency at which words will be ignored which do not occur in at least this many
    ///     docs.</returns>
    public int GetMinDocFreq()
    {
        return minDocFreq;
    }

    /// <summary>
    /// Sets the frequency at which words will be ignored which do not occur in at least this many
    /// docs.
    /// </summary>
    /// <param name = "minDocFreq">the frequency at which words will be ignored which do not occur in at least
    ///     this many docs.</param>
    public void SetMinDocFreq(int minDocFreq)
    {
        this.minDocFreq = minDocFreq;
    }

    /// <summary>
    /// Returns the maximum frequency in which words may still appear. Words that appear in more than
    /// this many docs will be ignored. The default frequency is <see cref="DEFAULT_MAX_DOC_FREQ"/>.
    /// </summary>
    /// <returns>get the maximum frequency at which words are still allowed, words which occur in more
    ///     docs than this are ignored.</returns>
    public int GetMaxDocFreq()
    {
        return maxDocFreq;
    }

    /// <summary>
    /// Set the maximum frequency in which words may still appear. Words that appear in more than this
    /// many docs will be ignored.
    /// </summary>
    /// <param name = "maxFreq">the maximum count of documents that a term may appear in to be still considered
    ///     relevant</param>
    public void SetMaxDocFreq(int maxFreq)
    {
        this.maxDocFreq = maxFreq;
    }

    /// <summary>
    /// <para>
    /// Set the maximum percentage in which words may still appear. Words that appear in more than this
    /// many percent of all docs will be ignored.
    /// </para>
    /// <para>
    /// This method calls <see cref="SetMaxDocFreq(int)"/> internally (both conditions cannot be used at
    /// the same time).
    /// </para>
    /// </summary>
    /// <param name="maxPercentage">the maximum percentage of documents (0-100) that a term may appear in to
    ///     be still considered relevant.</param>
    public void SetMaxDocFreqPct(int maxPercentage)
    {
        SetMaxDocFreq(checked((int)((long)maxPercentage * ir.MaxDoc() / 100)));
    }

    /// <summary>
    /// Returns whether to boost terms in query based on "score" or not. The default is <see cref="DEFAULT_BOOST"/>.
    /// </summary>
    /// <returns>whether to boost terms in query based on "score" or not.</returns>
    /// <seealso cref="SetBoost"/>
    public bool IsBoost()
    {
        return boost;
    }

    /// <summary>
    /// Sets whether to boost terms in query based on "score" or not.
    /// </summary>
    /// <param name="boost">true to boost terms in query based on "score", false otherwise.</param>
    /// <seealso cref="IsBoost"/>
    public void SetBoost(bool boost)
    {
        this.boost = boost;
    }

    /// <summary>
    /// Returns the field names that will be used when generating the 'More Like This' query. The
    /// default field names that will be used is <see cref="DEFAULT_FIELD_NAMES"/>.
    /// </summary>
    /// <returns>the field names that will be used when generating the 'More Like This' query.</returns>
    public string[] GetFieldNames()
    {
        return fieldNames;
    }

    /// <summary>
    /// Sets the field names that will be used when generating the 'More Like This' query. Set this to
    /// null for the field names to be determined at runtime from the IndexReader provided in the
    /// constructor.
    /// </summary>
    /// <param name = "fieldNames">the field names that will be used when generating the 'More Like This' query.</param>
    public void SetFieldNames(string[] fieldNames)
    {
        this.fieldNames = fieldNames;
    }

    /// <summary>
    /// Returns the minimum word length below which words will be ignored. Set this to 0 for no minimum
    /// word length. The default is <see cref="DEFAULT_MIN_WORD_LENGTH"/>.
    /// </summary>
    /// <returns>the minimum word length below which words will be ignored.</returns>
    public int GetMinWordLen()
    {
        return minWordLen;
    }

    /// <summary>
    /// Sets the minimum word length below which words will be ignored.
    /// </summary>
    /// <param name = "minWordLen">the minimum word length below which words will be ignored.</param>
    public void SetMinWordLen(int minWordLen)
    {
        this.minWordLen = minWordLen;
    }

    /// <summary>
    /// Returns the maximum word length above which words will be ignored. Set this to 0 for no maximum
    /// word length. The default is <see cref="DEFAULT_MAX_WORD_LENGTH"/>.
    /// </summary>
    /// <returns>the maximum word length above which words will be ignored.</returns>
    public int GetMaxWordLen()
    {
        return maxWordLen;
    }

    /// <summary>
    /// Sets the maximum word length above which words will be ignored.
    /// </summary>
    /// <param name = "maxWordLen">the maximum word length above which words will be ignored.</param>
    public void SetMaxWordLen(int maxWordLen)
    {
        this.maxWordLen = maxWordLen;
    }

    /// <summary>
    /// Set the set of stopwords. Any word in this set is considered "uninteresting" and ignored. Even
    /// if your Analyzer allows stopwords, you might want to tell the MoreLikeThis code to ignore them,
    /// as for the purposes of document similarity it seems reasonable to assume that "a stop word is
    /// never interesting".
    /// </summary>
    /// <param name="stopWords">set of stopwords, if null it means to allow stop words</param>
    /// <seealso cref="GetStopWords"/>
    public void SetStopWords(HashSet<object> stopWords)
    {
        this.stopWords = stopWords;
    }

    /// <summary>
    /// Get the current stop words being used.
    /// </summary>
    /// <seealso cref="SetStopWords"/>
    public HashSet<object> GetStopWords()
    {
        return stopWords;
    }

    /// <summary>
    /// Returns the maximum number of query terms that will be included in any generated query. The
    /// default is <see cref="DEFAULT_MAX_QUERY_TERMS"/>.
    /// </summary>
    /// <returns>the maximum number of query terms that will be included in any generated query.</returns>
    public int GetMaxQueryTerms()
    {
        return maxQueryTerms;
    }

    /// <summary>
    /// Sets the maximum number of query terms that will be included in any generated query.
    /// </summary>
    /// <param name = "maxQueryTerms">the maximum number of query terms that will be included in any generated
    ///     query.</param>
    public void SetMaxQueryTerms(int maxQueryTerms)
    {
        this.maxQueryTerms = maxQueryTerms;
    }

    /// <returns>The maximum number of tokens to parse in each example doc field that is not stored with
    ///     TermVector support</returns>
    /// <seealso cref="DEFAULT_MAX_NUM_TOKENS_PARSED"/>
    public int GetMaxNumTokensParsed()
    {
        return maxNumTokensParsed;
    }

    /// <summary>
    /// </summary>
    /// <param name = "i">The maximum number of tokens to parse in each example doc field that is not stored
    ///     with TermVector support</param>
    public void SetMaxNumTokensParsed(int i)
    {
        maxNumTokensParsed = i;
    }

    /// <summary>
    /// Return a query that will return docs like the passed lucene document ID.
    /// </summary>
    /// <param name = "docNum">the documentID of the lucene doc to generate the 'More Like This" query for.</param>
    /// <returns>a query that will return docs like the passed lucene document ID.</returns>
    public Query Like(int docNum)
    {
        if (fieldNames == null)
        {
            // gather list of valid fields from lucene
            ICollection<string> fields = FieldInfos.GetIndexedFields(ir);
            fieldNames = fields.ToArray();
        }

        return CreateQuery(RetrieveTerms(docNum));
    }

    /// <summary>
    /// </summary>
    /// <param name = "filteredDocument">Document with field values extracted for selected fields.</param>
    /// <returns>More Like This query for the passed document.</returns>
    public Query Like(Dictionary<string, ICollection<object>> filteredDocument)
    {
        if (fieldNames == null)
        {
            // gather list of valid fields from lucene
            ICollection<string> fields = FieldInfos.GetIndexedFields(ir);
            fieldNames = fields.ToArray();
        }

        return CreateQuery(RetrieveTerms(filteredDocument));
    }

    /// <summary>
    /// Return a query that will return docs like the passed Readers. This was added in order to treat
    /// multi-value fields.
    /// </summary>
    /// <returns>a query that will return docs like the passed Readers.</returns>
    public Query Like(string fieldName, params TextReader[] readers)
    {
        Dictionary<string, Dictionary<string, Int>> perFieldTermFrequencies = new Dictionary<string, Dictionary<string, Int>>();
        foreach (TextReader r in readers)
        {
            AddTermFrequencies(r, perFieldTermFrequencies, fieldName);
        }

        return CreateQuery(CreateQueue(perFieldTermFrequencies));
    }

    /// <summary>
    /// Create the More like query from a PriorityQueue
    /// </summary>
    private Query CreateQuery(PriorityQueue<ScoreTerm> q)
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        ScoreTerm scoreTerm;
        float bestScore = -1;
        while ((scoreTerm = q.Pop()) != null)
        {
            Query tq = new TermQuery(new Term(scoreTerm.topField, scoreTerm.word));
            if (boost)
            {
                if (bestScore == -1)
                {
                    bestScore = scoreTerm.score;
                }

                float myScore = scoreTerm.score;
                tq = new BoostQuery(tq, boostFactor * myScore / bestScore);
            }

            try
            {
                query.Add(tq, BooleanClause.Occur.SHOULD);
            }
            catch (IndexSearcher.TooManyClauses)
            {
                break;
            }
        }

        return query.Build();
    }

    /// <summary>
    /// Create a PriorityQueue from a word-&gt;tf map.
    /// </summary>
    /// <param name = "perFieldTermFrequencies">a per field map of words keyed on the word(String) with Int
    ///     objects as the values.</param>
    private PriorityQueue<ScoreTerm> CreateQueue(Dictionary<string, Dictionary<string, Int>> perFieldTermFrequencies)
    {
        // have collected all words in doc and their freqs
        int limit = Math.Min(maxQueryTerms, this.GetTermsCount(perFieldTermFrequencies));
        PriorityQueue<ScoreTerm> queue = PriorityQueue.UsingComparator(limit, FloatComparator.Comparing<ScoreTerm>((st) => st.score));
        foreach (KeyValuePair<string, Dictionary<string, Int>> entry in perFieldTermFrequencies.EntrySet())
        {
            Dictionary<string, Int> perWordTermFrequencies = entry.GetValue();
            string fieldName = entry.GetKey();
            long numDocs = ir.GetDocCount(fieldName);
            if (numDocs == -1)
            {
                numDocs = ir.NumDocs();
            }

            foreach (KeyValuePair<string, Int> tfEntry in perWordTermFrequencies.EntrySet())
            {
                // for every word
                string word = tfEntry.GetKey();
                // term freq in the source doc
                int tf = tfEntry.GetValue().x;
                if (minTermFreq > 0 && tf < minTermFreq)
                {
                    // filter out words that don't occur enough times in the source
                    continue;
                }

                int docFreq = ir.DocFreq(new Term(fieldName, word));
                if (minDocFreq > 0 && docFreq < minDocFreq)
                {
                    // filter out words that don't occur in enough docs
                    continue;
                }

                if (docFreq > maxDocFreq)
                {
                    // filter out words that occur in too many docs
                    continue;
                }

                if (docFreq == 0)
                {
                    // index update problem?
                    continue;
                }

                float idf = similarity.Idf(docFreq, numDocs);
                float score = tf * idf;
                if (queue.Count() < limit)
                {
                    // there is still space in the queue
                    queue.Add(new ScoreTerm(word, fieldName, score));
                }
                else
                {
                    ScoreTerm term = queue.Top();
                    // update the smallest in the queue in place and update the queue.
                    if (term.score < score)
                    {
                        term.Update(word, fieldName, score);
                        queue.UpdateTop();
                    }
                }
            }
        }

        return queue;
    }

    private int GetTermsCount(Dictionary<string, Dictionary<string, Int>> perFieldTermFrequencies)
    {
        int totalTermsCount = 0;
        ICollection<Dictionary<string, Int>> values = perFieldTermFrequencies.Values();
        foreach (Dictionary<string, Int> perWordTermFrequencies in values)
        {
            totalTermsCount += perWordTermFrequencies.Count;
        }

        return totalTermsCount;
    }

    /// <summary>
    /// Describe the parameters that control how the "more like this" query is formed.
    /// </summary>
    public string DescribeParams()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("\t").Append("maxQueryTerms  : ").Append(maxQueryTerms).Append("\n");
        sb.Append("\t").Append("minWordLen     : ").Append(minWordLen).Append("\n");
        sb.Append("\t").Append("maxWordLen     : ").Append(maxWordLen).Append("\n");
        sb.Append("\t").Append("fieldNames     : ");
        string delim = "";
        foreach (string fieldName in fieldNames)
        {
            sb.Append(delim).Append(fieldName);
            delim = ", ";
        }

        sb.Append("\n");
        sb.Append("\t").Append("boost          : ").Append(JavaText.Format(boost)).Append("\n");
        sb.Append("\t").Append("minTermFreq    : ").Append(minTermFreq).Append("\n");
        sb.Append("\t").Append("minDocFreq     : ").Append(minDocFreq).Append("\n");
        return sb.ToString();
    }

    /// <summary>
    /// Find words for a more-like-this query former.
    /// </summary>
    /// <param name = "docNum">the id of the lucene document from which to find terms</param>
    private PriorityQueue<ScoreTerm> RetrieveTerms(int docNum)
    {
        Dictionary<string, Dictionary<string, Int>> field2termFreqMap = new Dictionary<string, Dictionary<string, Int>>();
        TermVectors termVectors = ir.TermVectors();
        foreach (string fieldName in fieldNames)
        {
            Fields vectors = termVectors[docNum];
            Terms vector;
            if (vectors != null)
            {
                vector = vectors.Terms(fieldName);
            }
            else
            {
                vector = null;
            }

            // field does not store term vector info
            if (vector == null)
            {
                Document d = ir.StoredFields().Document(docNum);
                IndexableField[] fields = d.GetFields(fieldName);
                foreach (IndexableField field in fields)
                {
                    string stringValue = field.StringValue();
                    if (stringValue != null)
                    {
                        AddTermFrequencies(new StringReader(stringValue), field2termFreqMap, fieldName);
                    }
                }
            }
            else
            {
                AddTermFrequencies(field2termFreqMap, vector, fieldName);
            }
        }

        return CreateQueue(field2termFreqMap);
    }

    private PriorityQueue<ScoreTerm> RetrieveTerms(Dictionary<string, ICollection<object>> field2fieldValues)
    {
        Dictionary<string, Dictionary<string, Int>> field2termFreqMap = new Dictionary<string, Dictionary<string, Int>>();
        foreach (string fieldName in fieldNames)
        {
            ICollection<object> fieldValues = field2fieldValues.GetValueOrDefault(fieldName);
            if (fieldValues == null)
            {
                continue;
            }

            foreach (object fieldValue in fieldValues)
            {
                if (fieldValue != null)
                {
                    AddTermFrequencies(new StringReader(Convert.ToString(fieldValue, CultureInfo.InvariantCulture)), field2termFreqMap, fieldName);
                }
            }
        }

        return CreateQueue(field2termFreqMap);
    }

    /// <summary>
    /// Adds terms and frequencies found in vector into the Map termFreqMap
    /// </summary>
    /// <param name = "field2termFreqMap">a Map of terms and their frequencies per field</param>
    /// <param name = "vector">List of terms and their frequencies for a doc/field</param>
    private void AddTermFrequencies(Dictionary<string, Dictionary<string, Int>> field2termFreqMap, Terms vector, string fieldName)
    {
        Dictionary<string, Int> termFreqMap = field2termFreqMap.ComputeIfAbsent(fieldName, (_) => new Dictionary<string, Int>());
        TermsEnum termsEnum = vector.GetEnumerator();
        CharsRefBuilder spare = new CharsRefBuilder();
        BytesRef text;
        while ((text = termsEnum.Next()) != null)
        {
            spare.CopyUTF8Bytes(text);
            string term = spare.ToString();
            if (IsNoiseWord(term))
            {
                continue;
            }

            int freq = (int)termsEnum.TotalTermFreq();
            // increment frequency
            Int cnt = termFreqMap.GetValueOrDefault(term);
            if (cnt == null)
            {
                cnt = new Int();
                termFreqMap.Put(term, cnt);
                cnt.x = freq;
            }
            else
            {
                cnt.x += freq;
            }
        }
    }

    /// <summary>
    /// Adds term frequencies found by tokenizing text from reader into the Map words
    /// </summary>
    /// <param name = "r">a source of text to be tokenized</param>
    /// <param name = "perFieldTermFrequencies">a Map of terms and their frequencies per field</param>
    /// <param name = "fieldName">Used by analyzer for any special per-field analysis</param>
    private void AddTermFrequencies(TextReader r, Dictionary<string, Dictionary<string, Int>> perFieldTermFrequencies, string fieldName)
    {
        if (analyzer == null)
        {
            throw new NotSupportedException("To use MoreLikeThis without " + "term vectors, you must provide an Analyzer");
        }

        Dictionary<string, Int> termFreqMap = perFieldTermFrequencies.ComputeIfAbsent(fieldName, (_) => new Dictionary<string, Int>());
        TokenStream ts = analyzer.TokenStream(fieldName, r);
        try
        {
            int tokenCount = 0;
            // for every token
            CharTermAttribute termAtt = ts.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            TermFrequencyAttribute tfAtt = ts.AddAttribute<TermFrequencyAttribute>(typeof(TermFrequencyAttribute));
            ts.Reset();
            while (ts.IncrementToken())
            {
                string word = termAtt.ToString();
                tokenCount++;
                if (tokenCount > maxNumTokensParsed)
                {
                    break;
                }

                if (IsNoiseWord(word))
                {
                    continue;
                }

                // increment frequency
                Int? cnt = termFreqMap.GetValueOrDefaultNullable(word);
                if (cnt == null)
                {
                    termFreqMap.Put(word, new Int(tfAtt.GetTermFrequency()));
                }
                else
                {
                    cnt.x += tfAtt.GetTermFrequency();
                }
            }

            ts.End();
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, ts);
            throw;
        }

        ts.Dispose();
    }

    /// <summary>
    /// determines if the passed term is likely to be of interest in "more like" comparisons
    /// </summary>
    /// <param name = "term">The word being considered</param>
    /// <returns>true if should be ignored, false if should be used in further analysis</returns>
    private bool IsNoiseWord(string term)
    {
        int len = term.Length;
        if (minWordLen > 0 && len < minWordLen)
        {
            return true;
        }

        if (maxWordLen > 0 && len > maxWordLen)
        {
            return true;
        }

        return stopWords != null && stopWords.Contains(term);
    }

    /// <summary>
    /// Find words for a more-like-this query former. The result is a priority queue of arrays with one
    /// entry for <b>every word</b> in the document. Each array has 6 elements. The elements are:
    ///
    /// <list type="number">
    /// <item><description>The word (String)</description></item>
    /// <item><description>The top field that this word comes from (String)</description></item>
    /// <item><description>The score for this word (Float)</description></item>
    /// <item><description>The IDF value (Float)</description></item>
    /// <item><description>The frequency of this word in the index (Integer)</description></item>
    /// <item><description>The frequency of this word in the source document (Integer)</description></item>
    /// </list>
    ///
    /// This is a somewhat "advanced" routine, and in general only the 1st entry in the array is of
    /// interest. This method is exposed so that you can identify the "interesting words" in a
    /// document. For an easier method to call see <see cref="RetrieveInterestingTerms(int)">retrieveInterestingTerms()</see>.
    /// </summary>
    /// <param name="r">the reader that has the content of the document</param>
    /// <param name="fieldName">field passed to the analyzer to use when analyzing the content</param>
    /// <returns>the most interesting words in the document ordered by score, with the highest scoring,
    ///     or best entry, first</returns>
    /// <seealso cref="RetrieveInterestingTerms(int)"/>
    private PriorityQueue<ScoreTerm> RetrieveTerms(TextReader r, string fieldName)
    {
        Dictionary<string, Dictionary<string, Int>> field2termFreqMap = new Dictionary<string, Dictionary<string, Int>>();
        AddTermFrequencies(r, field2termFreqMap, fieldName);
        return CreateQueue(field2termFreqMap);
    }

    /// <seealso cref="RetrieveInterestingTerms(TextReader, string)"/>
    public string[] RetrieveInterestingTerms(int docNum)
    {
        List<string> al = new List<string>(maxQueryTerms);
        PriorityQueue<ScoreTerm> pq = RetrieveTerms(docNum);
        ScoreTerm scoreTerm;
        // have to be careful, retrieveTerms returns all words but that's probably not useful to our
        // caller...
        int lim = maxQueryTerms;
        // we just want to return the top words
        while (((scoreTerm = pq.Pop()) != null) && lim-- > 0)
        {
            // the 1st entry is the interesting word
            al.Add(scoreTerm.word);
        }

        string[] res = new string[al.Count];
        return al.ToArray();
    }

    /// <summary>
    /// Convenience routine to make it easy to return the most interesting words in a document. More
    /// advanced users will call <see cref="RetrieveTerms(TextReader, string)">retrieveTerms()</see> directly.
    /// </summary>
    /// <param name="r">the source document</param>
    /// <param name="fieldName">field passed to analyzer to use when analyzing the content</param>
    /// <returns>the most interesting words in the document</returns>
    /// <seealso cref="RetrieveTerms(TextReader, string)"/>
    /// <seealso cref="SetMaxQueryTerms"/>
    public string[] RetrieveInterestingTerms(TextReader r, string fieldName)
    {
        List<string> al = new List<string>(maxQueryTerms);
        PriorityQueue<ScoreTerm> pq = RetrieveTerms(r, fieldName);
        ScoreTerm scoreTerm;
        // have to be careful, retrieveTerms returns all words but that's probably not useful to our
        // caller...
        int lim = maxQueryTerms;
        // we just want to return the top words
        while (((scoreTerm = pq.Pop()) != null) && lim-- > 0)
        {
            // the 1st entry is the interesting word
            al.Add(scoreTerm.word);
        }

        string[] res = new string[al.Count];
        return al.ToArray();
    }

    private class ScoreTerm
    {
        // only really need 1st 3 entries, other ones are for troubleshooting
        internal string word;
        internal string topField;
        internal float score;
        internal ScoreTerm(string word, string topField, float score)
        {
            this.word = word;
            this.topField = topField;
            this.score = score;
        }

        internal virtual void Update(string word, string topField, float score)
        {
            this.word = word;
            this.topField = topField;
            this.score = score;
        }
    }

    /// <summary>
    /// Use for frequencies and to avoid renewing Integers.
    /// </summary>
    private class Int
    {
        internal int x;
        internal Int() : this(1)
        {
        }

        internal Int(int initialValue)
        {
            x = initialValue;
        }
    }
}
