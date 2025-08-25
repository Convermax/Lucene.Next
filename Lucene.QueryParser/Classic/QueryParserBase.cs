using static Lucene.Util.Automaton.Operations;
using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queryparser.Charstream;
using static Lucene.Queryparser.Classic.QueryParser;
using Lucene.Queryparser.Flexible.Standard;
using Lucene.Search;
using static Lucene.Search.BooleanClause;
using static Lucene.Search.IndexSearcher;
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

namespace Lucene.Queryparser.Classic;
public abstract class QueryParserBase : QueryBuilder, CommonQueryParserConfiguration
{
    internal static readonly int CONJ_NONE = 0;
    internal static readonly int CONJ_AND = 1;
    internal static readonly int CONJ_OR = 2;
    internal static readonly int MOD_NONE = 0;
    internal static readonly int MOD_NOT = 10;
    internal static readonly int MOD_REQ = 11;
    // make it possible to call setDefaultOperator() without accessing
    // the nested class:
    /// <summary>
    /// Alternative form of QueryParser.Operator.AND
    /// </summary>
    public static readonly Operator AND_OPERATOR = Operator.AND;
    /// <summary>
    /// Alternative form of QueryParser.Operator.OR
    /// </summary>
    public static readonly Operator OR_OPERATOR = Operator.OR;
    /// <summary>
    /// The actual operator that parser uses to combine query terms
    /// </summary>
    internal Operator @operator = OR_OPERATOR;
    internal MultiTermQuery.RewriteMethod multiTermRewriteMethod = MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE;
    internal bool allowLeadingWildcard = false;
    protected string field;
    internal int phraseSlop = 0;
    internal float fuzzyMinSim = FuzzyQuery.defaultMaxEdits;
    internal int fuzzyPrefixLength = FuzzyQuery.defaultPrefixLength;
    internal Locale locale = Locale.GetDefault();
    internal TimeZone timeZone = TimeZone.GetDefault();
    // the default date resolution
    internal DateTools.Resolution dateResolution = null;
    // maps field names to date resolutions
    internal Dictionary<string, DateTools.Resolution> fieldToDateResolution = null;
    internal bool autoGeneratePhraseQueries;
    internal int determinizeWorkLimit = DEFAULT_DETERMINIZE_WORK_LIMIT;
    // So the generated QueryParser(CharStream) won't error out
    protected QueryParserBase() : base(null)
    {
    }

    /// <summary>
    /// Initializes a query parser. Called by the QueryParser constructor
    /// </summary>
    /// <param name = "f">the default field for query terms.</param>
    /// <param name = "a">used to find terms in the query text.</param>
    public virtual void Init(string f, Analyzer a)
    {
        SetAnalyzer(a);
        field = f;
        SetAutoGeneratePhraseQueries(false);
    }

    // the generated parser will create these in QueryParser
    public abstract void ReInit(CharStream stream);
    public abstract Query TopLevelQuery(string field);
    /// <summary>
    /// Parses a query string, returning a {@link org.apache.lucene.search.Query}.
    /// </summary>
    /// <param name = "query">the query string to be parsed.</param>
    /// <exception cref = "ParseException">if the parsing fails</exception>
    public virtual Query Parse(string query)
    {
        ReInit(new FastCharStream(new System.IO.StringReader(query)));
        try
        {
            // TopLevelQuery is a Query followed by the end-of-input (EOF)
            Query res = TopLevelQuery(field);
            return res != null ? res : NewBooleanQuery().Build();
        }
        catch (ParseException tme)
        {
            // rethrow to include the original query:
            ParseException e = new ParseException("Cannot parse '" + query + "': " + tme.GetMessage());
            e.InitCause(tme);
            throw e;
        }
        catch (TokenMgrError tme)
        {
            // rethrow to include the original query:
            ParseException e = new ParseException("Cannot parse '" + query + "': " + tme.GetMessage());
            e.InitCause(tme);
            throw e;
        }
        catch (TooManyClauses tmc)
        {
            ParseException e = new ParseException("Cannot parse '" + query + "': too many boolean clauses");
            e.InitCause(tmc);
            throw e;
        }
    }

    /// <summary>
    /// </summary>
    /// <returns>Returns the default field.</returns>
    public virtual string GetField()
    {
        return field;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setAutoGeneratePhraseQueries(boolean)</remarks>
    public bool GetAutoGeneratePhraseQueries()
    {
        return autoGeneratePhraseQueries;
    }

    /// <summary>
    /// Set to true if phrase queries will be automatically generated when the analyzer returns more
    /// than one term from whitespace delimited text. NOTE: this behavior may not be suitable for all
    /// languages.
    /// 
    /// <p>Set to false if phrase queries should only be generated when surrounded by double quotes.
    /// </summary>
    public virtual void SetAutoGeneratePhraseQueries(bool value)
    {
        this.autoGeneratePhraseQueries = value;
    }

    /// <summary>
    /// Get the minimal similarity for fuzzy queries.
    /// </summary>
    public virtual float GetFuzzyMinSim()
    {
        return fuzzyMinSim;
    }

    /// <summary>
    /// Set the minimum similarity for fuzzy queries. Default is 2f.
    /// </summary>
    public virtual void SetFuzzyMinSim(float fuzzyMinSim)
    {
        this.fuzzyMinSim = fuzzyMinSim;
    }

    /// <summary>
    /// Get the prefix length for fuzzy queries.
    /// </summary>
    /// <returns>Returns the fuzzyPrefixLength.</returns>
    public virtual int GetFuzzyPrefixLength()
    {
        return fuzzyPrefixLength;
    }

    /// <summary>
    /// Set the prefix length for fuzzy queries. Default is 0.
    /// </summary>
    /// <param name = "fuzzyPrefixLength">The fuzzyPrefixLength to set.</param>
    public virtual void SetFuzzyPrefixLength(int fuzzyPrefixLength)
    {
        this.fuzzyPrefixLength = fuzzyPrefixLength;
    }

    /// <summary>
    /// Sets the default slop for phrases. If zero, then exact phrase matches are required. Default
    /// value is zero.
    /// </summary>
    public virtual void SetPhraseSlop(int phraseSlop)
    {
        this.phraseSlop = phraseSlop;
    }

    /// <summary>
    /// Gets the default slop for phrases.
    /// </summary>
    public virtual int GetPhraseSlop()
    {
        return phraseSlop;
    }

    /// <summary>
    /// Set to <code>true</code> to allow leading wildcard characters.
    /// 
    /// <p>When set, <code>*</code> or <code>?</code> are allowed as the first character of a
    /// PrefixQuery and WildcardQuery. Note that this can produce very slow queries on big indexes.
    /// 
    /// <p>Default: false.
    /// </summary>
    public virtual void SetAllowLeadingWildcard(bool allowLeadingWildcard)
    {
        this.allowLeadingWildcard = allowLeadingWildcard;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setAllowLeadingWildcard(boolean)</remarks>
    public virtual bool GetAllowLeadingWildcard()
    {
        return allowLeadingWildcard;
    }

    /// <summary>
    /// Sets the boolean operator of the QueryParser. In default mode (<code>OR_OPERATOR</code>) terms
    /// without any modifiers are considered optional: for example <code>capital of Hungary</code> is
    /// equal to <code>capital OR of OR Hungary</code>.<br>
    /// In <code>AND_OPERATOR</code> mode terms are considered to be in conjunction: the
    /// above-mentioned query is parsed as <code>capital AND of AND Hungary</code>
    /// </summary>
    public virtual void SetDefaultOperator(Operator op)
    {
        this.@operator = op;
    }

    /// <summary>
    /// Gets implicit operator setting, which will be either AND_OPERATOR or OR_OPERATOR.
    /// </summary>
    public virtual Operator GetDefaultOperator()
    {
        return @operator;
    }

    public virtual void SetMultiTermRewriteMethod(MultiTermQuery.RewriteMethod method)
    {
        multiTermRewriteMethod = method;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setMultiTermRewriteMethod</remarks>
    public virtual MultiTermQuery.RewriteMethod GetMultiTermRewriteMethod()
    {
        return multiTermRewriteMethod;
    }

    /// <summary>
    /// Set locale used by date range parsing, lowercasing, and other locale-sensitive operations.
    /// </summary>
    public virtual void SetLocale(Locale locale)
    {
        this.locale = locale;
    }

    /// <summary>
    /// Returns current locale, allowing access by subclasses.
    /// </summary>
    public virtual Locale GetLocale()
    {
        return locale;
    }

    public virtual void SetTimeZone(TimeZone timeZone)
    {
        this.timeZone = timeZone;
    }

    public virtual TimeZone GetTimeZone()
    {
        return timeZone;
    }

    /// <summary>
    /// Sets the default date resolution used by RangeQueries for fields for which no specific date
    /// resolutions has been set. Field specific resolutions can be set with {@link
    /// #setDateResolution(String, org.apache.lucene.document.DateTools.Resolution)}.
    /// </summary>
    /// <param name = "dateResolution">the default date resolution to set</param>
    public virtual void SetDateResolution(DateTools.Resolution dateResolution)
    {
        this.dateResolution = dateResolution;
    }

    /// <summary>
    /// Sets the date resolution used by RangeQueries for a specific field.
    /// </summary>
    /// <param name = "fieldName">field for which the date resolution is to be set</param>
    /// <param name = "dateResolution">date resolution to set</param>
    public virtual void SetDateResolution(string fieldName, DateTools.Resolution dateResolution)
    {
        if (fieldName == null)
        {
            throw new ArgumentException("Field must not be null.");
        }

        if (fieldToDateResolution == null)
        {
            // lazily initialize HashMap
            fieldToDateResolution = new Dictionary();
        }

        fieldToDateResolution.Put(fieldName, dateResolution);
    }

    /// <summary>
    /// Returns the date resolution that is used by RangeQueries for the given field. Returns null, if
    /// no default or field specific date resolution has been set for the given field.
    /// </summary>
    public virtual DateTools.Resolution GetDateResolution(string fieldName)
    {
        if (fieldName == null)
        {
            throw new ArgumentException("Field must not be null.");
        }

        if (fieldToDateResolution == null)
        {
            // no field specific date resolutions set; return default date resolution instead
            return this.dateResolution;
        }

        DateTools.Resolution resolution = fieldToDateResolution[fieldName];
        if (resolution == null)
        {
            // no date resolutions set for the given field; return default date resolution instead
            resolution = this.dateResolution;
        }

        return resolution;
    }

    /// <summary>
    /// </summary>
    /// <param name = "determinizeWorkLimit">the maximum effort that determinizing a regexp query can spend. If
    ///     the query requires more effort, a TooComplexToDeterminizeException is thrown.</param>
    public virtual void SetDeterminizeWorkLimit(int determinizeWorkLimit)
    {
        this.determinizeWorkLimit = determinizeWorkLimit;
    }

    /// <summary>
    /// </summary>
    /// <returns>the maximum effort that determinizing a regexp query can spend. If the query requires
    ///     more effort, a TooComplexToDeterminizeException is thrown.</returns>
    public virtual int GetDeterminizeWorkLimit()
    {
        return determinizeWorkLimit;
    }

    protected virtual void AddClause(IList<BooleanClause> clauses, int conj, int mods, Query q)
    {
        bool required, prohibited;
        // If this term is introduced by AND, make the preceding term required,
        // unless it's already prohibited
        if (clauses.Count > 0 && conj == CONJ_AND)
        {
            BooleanClause c = clauses[clauses.Count - 1];
            if (!c.IsProhibited())
                clauses[clauses.Count - 1] = new BooleanClause(c.Query(), Occur.MUST);
        }

        if (clauses.Count > 0 && @operator == AND_OPERATOR && conj == CONJ_OR)
        {
            // If this term is introduced by OR, make the preceding term optional,
            // unless it's prohibited (that means we leave -a OR b but +a OR b-->a OR b)
            // notice if the input is a OR b, first term is parsed as required; without
            // this modification a OR b would be parsed as +a OR b
            BooleanClause c = clauses[clauses.Count - 1];
            if (!c.IsProhibited())
                clauses[clauses.Count - 1] = new BooleanClause(c.Query(), Occur.SHOULD);
        }

        // We might have been passed a null query; the term might have been
        // filtered away by the analyzer.
        if (q == null)
            return;
        if (@operator == OR_OPERATOR)
        {
            // We set REQUIRED if we're introduced by AND or +; PROHIBITED if
            // introduced by NOT or -; make sure not to set both.
            prohibited = (mods == MOD_NOT);
            required = (mods == MOD_REQ);
            if (conj == CONJ_AND && !prohibited)
            {
                required = true;
            }
        }
        else
        {
            // We set PROHIBITED if we're introduced by NOT or -; We set REQUIRED
            // if not PROHIBITED and not introduced by OR
            prohibited = (mods == MOD_NOT);
            required = (!prohibited && conj != CONJ_OR);
        }

        if (required && !prohibited)
            clauses.Add(NewBooleanClause(q, BooleanClause.Occur.MUST));
        else if (!required && !prohibited)
            clauses.Add(NewBooleanClause(q, BooleanClause.Occur.SHOULD));
        else if (!required && prohibited)
            clauses.Add(NewBooleanClause(q, BooleanClause.Occur.MUST_NOT));
        else
            throw new Exception("Clause cannot be both required and prohibited");
    }

    /// <summary>
    /// Adds clauses generated from analysis over text containing whitespace. There are no operators,
    /// so the query's clauses can either be MUST (if the default operator is AND) or SHOULD (default
    /// OR).
    /// 
    /// <p>If all of the clauses in the given Query are TermQuery-s, this method flattens the result by
    /// adding the TermQuery-s individually to the output clause list; otherwise, the given Query is
    /// added as a single clause including its nested clauses.
    /// </summary>
    protected virtual void AddMultiTermClauses(IList<BooleanClause> clauses, Query q)
    {
        // We might have been passed a null query; the term might have been
        // filtered away by the analyzer.
        if (q == null)
        {
            return;
        }

        bool allNestedTermQueries = false;
        if (q is BooleanQuery)
        {
            allNestedTermQueries = true;
            foreach (BooleanClause clause in ((BooleanQuery)(q)).Clauses())
            {
                if (!(clause.Query() is TermQuery))
                {
                    allNestedTermQueries = false;
                    break;
                }
            }
        }

        if (allNestedTermQueries)
        {
            clauses.AddAll(((BooleanQuery)(q)).Clauses());
        }
        else
        {
            BooleanClause.Occur occur = @operator == OR_OPERATOR ? BooleanClause.Occur.SHOULD : BooleanClause.Occur.MUST;
            if (q is BooleanQuery)
            {
                foreach (BooleanClause clause in ((BooleanQuery)(q)).Clauses())
                {
                    clauses.Add(NewBooleanClause(clause.Query(), occur));
                }
            }
            else
            {
                clauses.Add(NewBooleanClause(q, occur));
            }
        }
    }

    /// <summary>
    /// </summary>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query GetFieldQuery(string field, string queryText, bool quoted)
    {
        return NewFieldQuery(GetAnalyzer(), field, queryText, quoted);
    }

    /// <summary>
    /// </summary>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query NewFieldQuery(Analyzer analyzer, string field, string queryText, bool quoted)
    {
        BooleanClause.Occur occur = @operator == Operator.AND ? BooleanClause.Occur.MUST : BooleanClause.Occur.SHOULD;
        return CreateFieldQuery(analyzer, occur, field, queryText, quoted || autoGeneratePhraseQueries, phraseSlop);
    }

    /// <summary>
    /// Base implementation delegates to {@link #getFieldQuery(String,String,boolean)}. This method may
    /// be overridden, for example, to return a SpanNearQuery instead of a PhraseQuery.
    /// </summary>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query GetFieldQuery(string field, string queryText, int slop)
    {
        Query query = GetFieldQuery(field, queryText, true);
        if (query is PhraseQuery)
        {
            query = AddSlopToPhrase((PhraseQuery)(query), slop);
        }
        else if (query is MultiPhraseQuery)
        {
            MultiPhraseQuery mpq = (MultiPhraseQuery)(query);
            if (slop != mpq.GetSlop())
            {
                query = new MultiPhraseQuery.Builder(mpq).SetSlop(slop).Build();
            }
        }

        return query;
    }

    /// <summary>
    /// Rebuild a phrase query with a slop value
    /// </summary>
    private PhraseQuery AddSlopToPhrase(PhraseQuery query, int slop)
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.SetSlop(slop);
        org.apache.lucene.index.Term[] terms = query.GetTerms();
        int[] positions = query.GetPositions();
        for (int i = 0; i < terms.Length; ++i)
        {
            builder.Add(terms[i], positions[i]);
        }

        return builder.Build();
    }

    protected virtual Query GetRangeQuery(string field, string part1, string part2, bool startInclusive, bool endInclusive)
    {
        DateFormat df = DateFormat.GetDateInstance(DateFormat.SHORT, locale);
        df.SetLenient(true);
        DateTools.Resolution resolution = GetDateResolution(field);
        try
        {
            part1 = DateTools.DateToString(df.Parse(part1), resolution);
        }
        catch (Exception e)
        {
        }

        try
        {
            Date d2 = df.Parse(part2);
            if (endInclusive)
            {
                // The user can only specify the date, not the time, so make sure
                // the time is set to the latest possible time of that date to really
                // include all documents:
                Calendar cal = Calendar.GetInstance(timeZone, locale);
                cal.SetTime(d2);
                cal[Calendar.HOUR_OF_DAY] = 23;
                cal[Calendar.MINUTE] = 59;
                cal[Calendar.SECOND] = 59;
                cal[Calendar.MILLISECOND] = 999;
                d2 = cal.GetTime();
            }

            part2 = DateTools.DateToString(d2, resolution);
        }
        catch (Exception e)
        {
        }

        return NewRangeQuery(field, part1, part2, startInclusive, endInclusive);
    }

    /// <summary>
    /// Builds a new BooleanClause instance
    /// </summary>
    /// <param name = "q">sub query</param>
    /// <param name = "occur">how this clause should occur when matching documents</param>
    /// <returns>new BooleanClause instance</returns>
    protected virtual BooleanClause NewBooleanClause(Query q, BooleanClause.Occur occur)
    {
        return new BooleanClause(q, occur);
    }

    /// <summary>
    /// Builds a new PrefixQuery instance
    /// </summary>
    /// <param name = "prefix">Prefix term</param>
    /// <returns>new PrefixQuery instance</returns>
    protected virtual Query NewPrefixQuery(Term prefix)
    {
        return new PrefixQuery(prefix, multiTermRewriteMethod);
    }

    /// <summary>
    /// Builds a new RegexpQuery instance
    /// </summary>
    /// <param name = "regexp">Regexp term</param>
    /// <returns>new RegexpQuery instance</returns>
    protected virtual Query NewRegexpQuery(Term regexp)
    {
        return new RegexpQuery(regexp, RegExp.ALL, 0, RegexpQuery.DEFAULT_PROVIDER, determinizeWorkLimit, multiTermRewriteMethod);
    }

    /// <summary>
    /// Builds a new FuzzyQuery instance
    /// </summary>
    /// <param name = "term">Term</param>
    /// <param name = "minimumSimilarity">minimum similarity</param>
    /// <param name = "prefixLength">prefix length</param>
    /// <returns>new FuzzyQuery Instance</returns>
    protected virtual Query NewFuzzyQuery(Term term, float minimumSimilarity, int prefixLength)
    {
        // FuzzyQuery doesn't yet allow constant score rewrite
        string text = term.Text();
        int numEdits = FuzzyQuery.FloatToEdits(minimumSimilarity, text.CodePointCount(0, text.Length()));
        return new FuzzyQuery(term, numEdits, prefixLength);
    }

    /// <summary>
    /// Builds a new {@link TermRangeQuery} instance
    /// </summary>
    /// <param name = "field">Field</param>
    /// <param name = "part1">min</param>
    /// <param name = "part2">max</param>
    /// <param name = "startInclusive">true if the start of the range is inclusive</param>
    /// <param name = "endInclusive">true if the end of the range is inclusive</param>
    /// <returns>new {@link TermRangeQuery} instance</returns>
    protected virtual Query NewRangeQuery(string field, string part1, string part2, bool startInclusive, bool endInclusive)
    {
        BytesRef start;
        BytesRef end;
        if (part1 == null)
        {
            start = null;
        }
        else
        {
            start = GetAnalyzer().Normalize(field, part1);
        }

        if (part2 == null)
        {
            end = null;
        }
        else
        {
            end = GetAnalyzer().Normalize(field, part2);
        }

        return new TermRangeQuery(field, start, end, startInclusive, endInclusive, multiTermRewriteMethod);
    }

    /// <summary>
    /// Builds a new MatchAllDocsQuery instance
    /// </summary>
    /// <returns>new MatchAllDocsQuery instance</returns>
    protected virtual Query NewMatchAllDocsQuery()
    {
        return new MatchAllDocsQuery();
    }

    /// <summary>
    /// Builds a new WildcardQuery instance
    /// </summary>
    /// <param name = "t">wildcard term</param>
    /// <returns>new WildcardQuery instance</returns>
    protected virtual Query NewWildcardQuery(Term t)
    {
        return new WildcardQuery(t, determinizeWorkLimit, multiTermRewriteMethod);
    }

    /// <summary>
    /// Factory method for generating query, given a set of clauses. By default creates a boolean query
    /// composed of clauses passed in.
    /// 
    /// <p>Can be overridden by extending classes, to modify query being returned.
    /// </summary>
    /// <param name = "clauses">List that contains {@link org.apache.lucene.search.BooleanClause} instances to
    ///     join.</param>
    /// <returns>Resulting {@link org.apache.lucene.search.Query} object.</returns>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query GetBooleanQuery(IList<BooleanClause> clauses)
    {
        if (clauses.IsEmpty())
        {
            // all clause words were filtered away by the analyzer.
            return null;
        }

        BooleanQuery.Builder query = NewBooleanQuery();
        foreach (BooleanClause clause in clauses)
        {
            query.Add(clause);
        }

        return query.Build();
    }

    /// <summary>
    /// Factory method for generating a query. Called when parser parses an input term token that
    /// contains one or more wildcard characters (? and *), but is not a prefix term token (one that
    /// has just a single * character at the end)
    /// 
    /// <p>Depending on settings, prefix term may be lower-cased automatically. It will not go through
    /// the default Analyzer, however, since normal Analyzers are unlikely to work properly with
    /// wildcard templates.
    /// 
    /// <p>Can be overridden by extending classes, to provide custom handling for wildcard queries,
    /// which may be necessary due to missing analyzer calls.
    /// </summary>
    /// <param name = "field">Name of the field query will use.</param>
    /// <param name = "termStr">Term token that contains one or more wild card characters (? or *), but is not
    ///     simple prefix term</param>
    /// <returns>Resulting {@link org.apache.lucene.search.Query} built for the term</returns>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query GetWildcardQuery(string field, string termStr)
    {
        if ("*".Equals(field))
        {
            if ("*".Equals(termStr))
                return NewMatchAllDocsQuery();
        }

        if (!allowLeadingWildcard && (termStr.StartsWith("*") || termStr.StartsWith("?")))
            throw new ParseException("'*' or '?' not allowed as first character in WildcardQuery");
        Term t = new Term(field, AnalyzeWildcard(field, termStr));
        return NewWildcardQuery(t);
    }

    private static readonly Regex WILDCARD_PATTERN = Pattern.Compile("(\\\\.)|([?*]+)");
    private BytesRef AnalyzeWildcard(string field, string termStr)
    {
        // best effort to not pass the wildcard characters and escaped characters through #normalize
        Matcher wildcardMatcher = WILDCARD_PATTERN.Matcher(termStr);
        BytesRefBuilder sb = new BytesRefBuilder();
        int last = 0;
        while (wildcardMatcher.Find())
        {
            if (wildcardMatcher.Start() > 0)
            {
                string chunk = termStr.Substring(last, wildcardMatcher.Start());
                BytesRef normalized = GetAnalyzer().Normalize(field, chunk);
                sb.Append(normalized);
            }

            // append the matched group - without normalizing
            sb.Append(new BytesRef(wildcardMatcher.Group()));
            last = wildcardMatcher.End();
        }

        if (last < termStr.Length())
        {
            string chunk = termStr.Substring(last);
            BytesRef normalized = GetAnalyzer().Normalize(field, chunk);
            sb.Append(normalized);
        }

        return sb.ToBytesRef();
    }

    /// <summary>
    /// Factory method for generating a query. Called when parser parses an input term token that
    /// contains a regular expression query.
    /// 
    /// <p>Depending on settings, pattern term may be lower-cased automatically. It will not go through
    /// the default Analyzer, however, since normal Analyzers are unlikely to work properly with
    /// regular expression templates.
    /// 
    /// <p>Can be overridden by extending classes, to provide custom handling for regular expression
    /// queries, which may be necessary due to missing analyzer calls.
    /// </summary>
    /// <param name = "field">Name of the field query will use.</param>
    /// <param name = "termStr">Term token that contains a regular expression</param>
    /// <returns>Resulting {@link org.apache.lucene.search.Query} built for the term</returns>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query GetRegexpQuery(string field, string termStr)
    {
        // We need to pass the whole string to #normalize, which will not work with
        // custom attribute factories for the binary term impl, and may not work
        // with some analyzers
        BytesRef term = GetAnalyzer().Normalize(field, termStr);
        Term t = new Term(field, term);
        return NewRegexpQuery(t);
    }

    /// <summary>
    /// Factory method for generating a query (similar to {@link #getWildcardQuery}). Called when
    /// parser parses an input term token that uses prefix notation; that is, contains a single '*'
    /// wildcard character as its last character. Since this is a special case of generic wildcard
    /// term, and such a query can be optimized easily, this usually results in a different query
    /// object.
    /// 
    /// <p>Depending on settings, a prefix term may be lower-cased automatically. It will not go
    /// through the default Analyzer, however, since normal Analyzers are unlikely to work properly
    /// with wildcard templates.
    /// 
    /// <p>Can be overridden by extending classes, to provide custom handling for wild card queries,
    /// which may be necessary due to missing analyzer calls.
    /// </summary>
    /// <param name = "field">Name of the field query will use.</param>
    /// <param name = "termStr">Term token to use for building term for the query (<b>without</b> trailing '*'
    ///     character!)</param>
    /// <returns>Resulting {@link org.apache.lucene.search.Query} built for the term</returns>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query GetPrefixQuery(string field, string termStr)
    {
        if (!allowLeadingWildcard && termStr.StartsWith("*"))
            throw new ParseException("'*' not allowed as first character in PrefixQuery");
        BytesRef term = GetAnalyzer().Normalize(field, termStr);
        Term t = new Term(field, term);
        return NewPrefixQuery(t);
    }

    /// <summary>
    /// Factory method for generating a query (similar to {@link #getWildcardQuery}). Called when
    /// parser parses an input term token that has the fuzzy suffix (~) appended.
    /// </summary>
    /// <param name = "field">Name of the field query will use.</param>
    /// <param name = "termStr">Term token to use for building term for the query</param>
    /// <returns>Resulting {@link org.apache.lucene.search.Query} built for the term</returns>
    /// <exception cref = "org.apache.lucene.queryparser.classic.ParseException">throw in overridden method to
    ///     disallow</exception>
    protected virtual Query GetFuzzyQuery(string field, string termStr, float minSimilarity)
    {
        BytesRef term = GetAnalyzer().Normalize(field, termStr);
        Term t = new Term(field, term);
        return NewFuzzyQuery(t, minSimilarity, fuzzyPrefixLength);
    }

    // extracted from the .jj grammar
    internal virtual Query HandleBareTokenQuery(string qfield, Token term, Token fuzzySlop, bool prefix, bool wildcard, bool fuzzy, bool regexp)
    {
        Query q;
        string termImage = DiscardEscapeChar(term.image);
        if (wildcard)
        {
            q = GetWildcardQuery(qfield, term.image);
        }
        else if (prefix)
        {
            q = GetPrefixQuery(qfield, DiscardEscapeChar(term.image.Substring(0, term.image.Length() - 1)));
        }
        else if (regexp)
        {
            q = GetRegexpQuery(qfield, term.image.Substring(1, term.image.Length() - 1));
        }
        else if (fuzzy)
        {
            q = HandleBareFuzzy(qfield, fuzzySlop, termImage);
        }
        else
        {
            q = GetFieldQuery(qfield, termImage, false);
        }

        return q;
    }

    /// <summary>
    /// Determines the similarity distance for the given fuzzy token and term string.
    /// 
    /// <p>The default implementation uses the string image of the {@code fuzzyToken} in an attempt to
    /// parse it to a primitive float value. Otherwise, the {@linkplain #getFuzzyMinSim() minimal
    /// similarity} distance is returned. Subclasses can override this method to return a similarity
    /// distance, say based on the {@code termStr}, if the {@code fuzzyToken} does not specify a
    /// distance.
    /// </summary>
    /// <param name = "fuzzyToken">The Fuzzy token</param>
    /// <param name = "termStr">The Term string</param>
    /// <returns>The similarity distance</returns>
    protected virtual float GetFuzzyDistance(Token fuzzyToken, string termStr)
    {
        try
        {
            return Float.ParseFloat(fuzzyToken.image.Substring(1));
        }
        catch (Exception ignored)
        {
        }

        return fuzzyMinSim;
    }

    internal virtual Query HandleBareFuzzy(string qfield, Token fuzzySlop, string termImage)
    {
        float fms = GetFuzzyDistance(fuzzySlop, termImage);
        if (fms < 0.0F)
        {
            throw new ParseException("Minimum similarity for a FuzzyQuery has to be between 0.0f and 1.0f !");
        }
        else if (fms >= 1.0F && fms != (int)(fms))
        {
            throw new ParseException("Fractional edit distances are not allowed!");
        }

        return GetFuzzyQuery(qfield, termImage, fms);
    }

    // extracted from the .jj grammar
    internal virtual Query HandleQuotedTerm(string qfield, Token term, Token fuzzySlop)
    {
        // default
        int s = phraseSlop;
        if (fuzzySlop != null)
        {
            try
            {
                s = (int)(Float.ParseFloat(fuzzySlop.image.Substring(1)));
            }
            catch (Exception ignored)
            {
            }
        }

        return GetFieldQuery(qfield, DiscardEscapeChar(term.image.Substring(1, term.image.Length() - 1)), s);
    }

    // extracted from the .jj grammar
    internal virtual Query HandleBoost(Query q, Token boost)
    {
        if (boost != null)
        {
            float f = (float)(1.0);
            try
            {
                f = Float.ParseFloat(boost.image);
            }
            catch (Exception ignored)
            {
            }

            // avoid boosting null queries, such as those caused by stop words
            if (q != null)
            {
                q = new BoostQuery(q, f);
            }
        }

        return q;
    }

    /// <summary>
    /// Returns a String where the escape char has been removed, or kept only once if there was a
    /// double escape.
    /// 
    /// <p>Supports escaped Unicode characters, e.g. translates {@code \u005Cu0041} to {@code A}.
    /// </summary>
    internal virtual string DiscardEscapeChar(string input)
    {
        // Create char array to hold unescaped char sequence
        char[] output = new char[input.Length()];
        // The length of the output can be less than the input
        // due to discarded escape chars. This variable holds
        // the actual length of the output
        int length = 0;
        // We remember whether the last processed character was
        // an escape character
        bool lastCharWasEscapeChar = false;
        // The multiplier the current unicode digit must be multiplied with.
        // E.g. the first digit must be multiplied with 16^3, the second with 16^2...
        int codePointMultiplier = 0;
        // Used to calculate the codepoint of the escaped unicode character
        int codePoint = 0;
        for (int i = 0; i < input.Length(); i++)
        {
            char curChar = input.CharAt(i);
            if (codePointMultiplier > 0)
            {
                codePoint += HexToInt(curChar) * codePointMultiplier;
                codePointMultiplier >>>= 4;
                if (codePointMultiplier == 0)
                {
                    output[length++] = (char)(codePoint);
                    codePoint = 0;
                }
            }
            else if (lastCharWasEscapeChar)
            {
                if (curChar == 'u')
                {
                    // found an escaped unicode character
                    codePointMultiplier = 16 * 16 * 16;
                }
                else
                {
                    // this character was escaped
                    output[length] = curChar;
                    length++;
                }

                lastCharWasEscapeChar = false;
            }
            else
            {
                if (curChar == '\\')
                {
                    lastCharWasEscapeChar = true;
                }
                else
                {
                    output[length] = curChar;
                    length++;
                }
            }
        }

        if (codePointMultiplier > 0)
        {
            throw new ParseException("Truncated Unicode escape sequence.");
        }

        if (lastCharWasEscapeChar)
        {
            throw new ParseException("Term can not end with escape character.");
        }

        return new string (output, 0, length);
    }

    /// <summary>
    /// Returns the numeric value of the hexadecimal character
    /// </summary>
    internal static int HexToInt(char c)
    {
        if ('0' <= c && c <= '9')
        {
            return c - '0';
        }
        else if ('a' <= c && c <= 'f')
        {
            return c - 'a' + 10;
        }
        else if ('A' <= c && c <= 'F')
        {
            return c - 'A' + 10;
        }
        else
        {
            throw new ParseException("Non-hex character in Unicode escape sequence: " + c);
        }
    }

    /// <summary>
    /// Returns a String where those characters that QueryParser expects to be escaped are escaped by a
    /// preceding <code>\</code>.
    /// </summary>
    public static string Escape(string s)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < s.Length(); i++)
        {
            char c = s.CharAt(i);
            // These characters are part of the query syntax and must be escaped
            if (c == '\\' || c == '+' || c == '-' || c == '!' || c == '(' || c == ')' || c == ':' || c == '^' || c == '[' || c == ']' || c == '"' || c == '{' || c == '}' || c == '~' || c == '*' || c == '?' || c == '|' || c == '&' || c == '/')
            {
                sb.Append('\\');
            }

            sb.Append(c);
        }

        return sb.ToString();
    }
}