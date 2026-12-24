using J2N;
using Lucene.Analysis;
using Lucene.Internal.Hppc;
using Lucene.Queryparser.Charstream;
using Lucene.Search;
using static Lucene.Queryparser.Classic.QueryParserConstants;

namespace Lucene.Queryparser.Classic;

public class QueryParser : QueryParserBase, QueryParserConstants
{
    /// <summary>
    /// The default operator for parsing queries. Use {@link QueryParserBase#setDefaultOperator} to
    /// change it.
    /// </summary>
    public enum Operator
    {
        OR,
        AND
    }

    /// <summary>
    /// default split on whitespace behavior
    /// </summary>
    public static readonly bool DEFAULT_SPLIT_ON_WHITESPACE = false;
    /// <summary>
    /// Create a query parser.
    /// </summary>
    /// <param name = "f">the default field for query terms.</param>
    /// <param name = "a">used to find terms in the query text.</param>
    public QueryParser(string f, Analyzer a) : this(new FastCharStream(new System.IO.StringReader("")))
    {
        Init(f, a);
    }

    /// <summary>
    /// Set to true if phrase queries will be automatically generated when the analyzer returns more
    /// than one term from whitespace delimited text. NOTE: this behavior may not be suitable for all
    /// languages.
    ///
    /// <p>Set to false if phrase queries should only be generated when surrounded by double quotes.
    ///
    /// <p>The combination splitOnWhitespace=false and autoGeneratePhraseQueries=true is disallowed.
    /// See <a href="https://issues.apache.org/jira/browse/LUCENE-7533">LUCENE-7533</a>.
    /// </summary>
    public override void SetAutoGeneratePhraseQueries(bool value)
    {
        if (splitOnWhitespace == false && value == true)
        {
            throw new ArgumentException("setAutoGeneratePhraseQueries(true) is disallowed when getSplitOnWhitespace() == false");
        }

        this.autoGeneratePhraseQueries = value;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#setSplitOnWhitespace(boolean)</remarks>
    public virtual bool GetSplitOnWhitespace()
    {
        return splitOnWhitespace;
    }

    /// <summary>
    /// Whether query text should be split on whitespace prior to analysis. Default is <code>
    /// {@value #DEFAULT_SPLIT_ON_WHITESPACE}</code>.
    ///
    /// <p>The combination splitOnWhitespace=false and autoGeneratePhraseQueries=true is disallowed.
    /// See <a href="https://issues.apache.org/jira/browse/LUCENE-7533">LUCENE-7533</a>.
    /// </summary>
    public virtual void SetSplitOnWhitespace(bool splitOnWhitespace)
    {
        if (splitOnWhitespace == false && GetAutoGeneratePhraseQueries() == true)
        {
            throw new ArgumentException("setSplitOnWhitespace(false) is disallowed when getAutoGeneratePhraseQueries() == true");
        }

        this.splitOnWhitespace = splitOnWhitespace;
    }

    private bool splitOnWhitespace = DEFAULT_SPLIT_ON_WHITESPACE;
    private static IntHashSet disallowedPostMultiTerm = IntHashSet.From(COLON, STAR, FUZZY_SLOP, CARAT, AND, OR);
    private static bool AllowedPostMultiTerm(int tokenKind)
    {
        return disallowedPostMultiTerm.Contains(tokenKind) == false;
    }

    // *   Query  ::= ( Clause )*
    // *   Clause ::= ["+", "-"] [<TERM> ":"] ( <TERM> | "(" Query ")" )
    public int Conjunction()
    {
        int ret = CONJ_NONE;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case AND:
            case OR:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case AND:
                            {
                                Jj_consume_token(AND);
                                ret = CONJ_AND;
                                break;
                            }

                        case OR:
                            {
                                Jj_consume_token(OR);
                                ret = CONJ_OR;
                                break;
                            }

                        default:
                            jj_la1[0] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    break;
                }

            default:
                jj_la1[1] = jj_gen;
                break;
        }

        {
            if ("" != null)
                return ret;
        }

        throw new Exception("Missing return statement in function");
    }

    public int Modifiers()
    {
        int ret = MOD_NONE;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case NOT:
            case PLUS:
            case MINUS:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case PLUS:
                            {
                                Jj_consume_token(PLUS);
                                ret = MOD_REQ;
                                break;
                            }

                        case MINUS:
                            {
                                Jj_consume_token(MINUS);
                                ret = MOD_NOT;
                                break;
                            }

                        case NOT:
                            {
                                Jj_consume_token(NOT);
                                ret = MOD_NOT;
                                break;
                            }

                        default:
                            jj_la1[2] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    break;
                }

            default:
                jj_la1[3] = jj_gen;
                break;
        }

        {
            if ("" != null)
                return ret;
        }

        throw new Exception("Missing return statement in function");
    }

    // This makes sure that there is no garbage after the query string
    public override Query TopLevelQuery(string field)
    {
        Query q;
        q = Query(field);
        Jj_consume_token(0);
        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    public Query Query(string field)
    {
        IList<BooleanClause> clauses = new List<BooleanClause>();
        Query q, firstQuery = null;
        int conj, mods;
        if (Jj_2_1(2))
        {
            firstQuery = MultiTerm(field, clauses);
        }
        else
        {
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case NOT:
                case PLUS:
                case MINUS:
                case BAREOPER:
                case LPAREN:
                case STAR:
                case QUOTED:
                case TERM:
                case PREFIXTERM:
                case WILDTERM:
                case REGEXPTERM:
                case RANGEIN_START:
                case RANGEEX_START:
                case NUMBER:
                    {
                        mods = Modifiers();
                        q = Clause(field);
                        AddClause(clauses, CONJ_NONE, mods, q);
                        if (mods == MOD_NONE)
                        {
                            firstQuery = q;
                        }

                        break;
                    }

                default:
                    jj_la1[4] = jj_gen;
                    Jj_consume_token(-1);
                    throw new ParseException();
                    break;
            }
        }

    label_1:
        while (true)
        {
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case AND:
                case OR:
                case NOT:
                case PLUS:
                case MINUS:
                case BAREOPER:
                case LPAREN:
                case STAR:
                case QUOTED:
                case TERM:
                case PREFIXTERM:
                case WILDTERM:
                case REGEXPTERM:
                case RANGEIN_START:
                case RANGEEX_START:
                case NUMBER:
                    {
                        break;
                    }

                default:
                    jj_la1[5] = jj_gen;
                    goto label_1_end;
            }

            if (Jj_2_2(2))
            {
                MultiTerm(field, clauses);
            }
            else
            {
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case AND:
                    case OR:
                    case NOT:
                    case PLUS:
                    case MINUS:
                    case BAREOPER:
                    case LPAREN:
                    case STAR:
                    case QUOTED:
                    case TERM:
                    case PREFIXTERM:
                    case WILDTERM:
                    case REGEXPTERM:
                    case RANGEIN_START:
                    case RANGEEX_START:
                    case NUMBER:
                        {
                            conj = Conjunction();
                            mods = Modifiers();
                            q = Clause(field);
                            AddClause(clauses, conj, mods, q);
                            break;
                        }

                    default:
                        jj_la1[6] = jj_gen;
                        Jj_consume_token(-1);
                        throw new ParseException();
                        break;
                }
            }
        }

    label_1_end:
        if (clauses.Count == 1 && firstQuery != null)
        {
            {
                if ("" != null)
                    return firstQuery;
            }
        }
        else
        {
            {
                if ("" != null)
                    return GetBooleanQuery(clauses);
            }
        }

        throw new Exception("Missing return statement in function");
    }

    public Query Clause(string field)
    {
        Query q;
        Token fieldToken = null, boost = null;
        if (Jj_2_3(2))
        {
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case TERM:
                    {
                        fieldToken = Jj_consume_token(TERM);
                        Jj_consume_token(COLON);
                        field = DiscardEscapeChar(fieldToken.image);
                        break;
                    }

                case STAR:
                    {
                        Jj_consume_token(STAR);
                        Jj_consume_token(COLON);
                        field = "*";
                        break;
                    }

                default:
                    jj_la1[7] = jj_gen;
                    Jj_consume_token(-1);
                    throw new ParseException();
                    break;
            }
        }
        else
        {
        }

        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case BAREOPER:
            case STAR:
            case QUOTED:
            case TERM:
            case PREFIXTERM:
            case WILDTERM:
            case REGEXPTERM:
            case RANGEIN_START:
            case RANGEEX_START:
            case NUMBER:
                {
                    q = Term(field);
                    break;
                }

            case LPAREN:
                {
                    Jj_consume_token(LPAREN);
                    q = Query(field);
                    Jj_consume_token(RPAREN);
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case CARAT:
                            {
                                Jj_consume_token(CARAT);
                                boost = Jj_consume_token(NUMBER);
                                break;
                            }

                        default:
                            jj_la1[8] = jj_gen;
                            break;
                    }

                    break;
                }

            default:
                jj_la1[9] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        {
            if ("" != null)
                return HandleBoost(q, boost);
        }

        throw new Exception("Missing return statement in function");
    }

    public Query Term(string field)
    {
        Token term, boost = null, fuzzySlop = null, goop1, goop2;
        bool prefix = false;
        bool wildcard = false;
        bool fuzzy = false;
        bool regexp = false;
        bool startInc = false;
        bool endInc = false;
        Query q;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case BAREOPER:
            case STAR:
            case TERM:
            case PREFIXTERM:
            case WILDTERM:
            case REGEXPTERM:
            case NUMBER:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case TERM:
                            {
                                term = Jj_consume_token(TERM);
                                break;
                            }

                        case STAR:
                            {
                                term = Jj_consume_token(STAR);
                                wildcard = true;
                                break;
                            }

                        case PREFIXTERM:
                            {
                                term = Jj_consume_token(PREFIXTERM);
                                prefix = true;
                                break;
                            }

                        case WILDTERM:
                            {
                                term = Jj_consume_token(WILDTERM);
                                wildcard = true;
                                break;
                            }

                        case REGEXPTERM:
                            {
                                term = Jj_consume_token(REGEXPTERM);
                                regexp = true;
                                break;
                            }

                        case NUMBER:
                            {
                                term = Jj_consume_token(NUMBER);
                                break;
                            }

                        case BAREOPER:
                            {
                                term = Jj_consume_token(BAREOPER);
                                term.image = term.image.SubstringFromTo(0, 1);
                                break;
                            }

                        default:
                            jj_la1[10] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case CARAT:
                        case FUZZY_SLOP:
                            {
                                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                                {
                                    case CARAT:
                                        {
                                            Jj_consume_token(CARAT);
                                            boost = Jj_consume_token(NUMBER);
                                            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                                            {
                                                case FUZZY_SLOP:
                                                    {
                                                        fuzzySlop = Jj_consume_token(FUZZY_SLOP);
                                                        fuzzy = true;
                                                        break;
                                                    }

                                                default:
                                                    jj_la1[11] = jj_gen;
                                                    break;
                                            }

                                            break;
                                        }

                                    case FUZZY_SLOP:
                                        {
                                            fuzzySlop = Jj_consume_token(FUZZY_SLOP);
                                            fuzzy = true;
                                            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                                            {
                                                case CARAT:
                                                    {
                                                        Jj_consume_token(CARAT);
                                                        boost = Jj_consume_token(NUMBER);
                                                        break;
                                                    }

                                                default:
                                                    jj_la1[12] = jj_gen;
                                                    break;
                                            }

                                            break;
                                        }

                                    default:
                                        jj_la1[13] = jj_gen;
                                        Jj_consume_token(-1);
                                        throw new ParseException();
                                        break;
                                }

                                break;
                            }

                        default:
                            jj_la1[14] = jj_gen;
                            break;
                    }

                    q = HandleBareTokenQuery(field, term, fuzzySlop, prefix, wildcard, fuzzy, regexp);
                    break;
                }

            case RANGEIN_START:
            case RANGEEX_START:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case RANGEIN_START:
                            {
                                Jj_consume_token(RANGEIN_START);
                                startInc = true;
                                break;
                            }

                        case RANGEEX_START:
                            {
                                Jj_consume_token(RANGEEX_START);
                                break;
                            }

                        default:
                            jj_la1[15] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case RANGE_GOOP:
                            {
                                goop1 = Jj_consume_token(RANGE_GOOP);
                                break;
                            }

                        case RANGE_QUOTED:
                            {
                                goop1 = Jj_consume_token(RANGE_QUOTED);
                                break;
                            }

                        case RANGE_TO:
                            {
                                goop1 = Jj_consume_token(RANGE_TO);
                                break;
                            }

                        default:
                            jj_la1[16] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    Jj_consume_token(RANGE_TO);
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case RANGE_GOOP:
                            {
                                goop2 = Jj_consume_token(RANGE_GOOP);
                                break;
                            }

                        case RANGE_QUOTED:
                            {
                                goop2 = Jj_consume_token(RANGE_QUOTED);
                                break;
                            }

                        case RANGE_TO:
                            {
                                goop2 = Jj_consume_token(RANGE_TO);
                                break;
                            }

                        default:
                            jj_la1[17] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case RANGEIN_END:
                            {
                                Jj_consume_token(RANGEIN_END);
                                endInc = true;
                                break;
                            }

                        case RANGEEX_END:
                            {
                                Jj_consume_token(RANGEEX_END);
                                break;
                            }

                        default:
                            jj_la1[18] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case CARAT:
                            {
                                Jj_consume_token(CARAT);
                                boost = Jj_consume_token(NUMBER);
                                break;
                            }

                        default:
                            jj_la1[19] = jj_gen;
                            break;
                    }

                    bool startOpen = false;
                    bool endOpen = false;
                    if (goop1.kind == RANGE_QUOTED)
                    {
                        goop1.image = goop1.image.SubstringFromTo(1, goop1.image.Length - 1);
                    }
                    else if ("*".Equals(goop1.image))
                    {
                        startOpen = true;
                    }

                    if (goop2.kind == RANGE_QUOTED)
                    {
                        goop2.image = goop2.image.SubstringFromTo(1, goop2.image.Length - 1);
                    }
                    else if ("*".Equals(goop2.image))
                    {
                        endOpen = true;
                    }

                    q = GetRangeQuery(field, startOpen ? null : DiscardEscapeChar(goop1.image), endOpen ? null : DiscardEscapeChar(goop2.image), startInc, endInc);
                    break;
                }

            case QUOTED:
                {
                    term = Jj_consume_token(QUOTED);
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case CARAT:
                        case FUZZY_SLOP:
                            {
                                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                                {
                                    case CARAT:
                                        {
                                            Jj_consume_token(CARAT);
                                            boost = Jj_consume_token(NUMBER);
                                            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                                            {
                                                case FUZZY_SLOP:
                                                    {
                                                        fuzzySlop = Jj_consume_token(FUZZY_SLOP);
                                                        fuzzy = true;
                                                        break;
                                                    }

                                                default:
                                                    jj_la1[20] = jj_gen;
                                                    break;
                                            }

                                            break;
                                        }

                                    case FUZZY_SLOP:
                                        {
                                            fuzzySlop = Jj_consume_token(FUZZY_SLOP);
                                            fuzzy = true;
                                            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                                            {
                                                case CARAT:
                                                    {
                                                        Jj_consume_token(CARAT);
                                                        boost = Jj_consume_token(NUMBER);
                                                        break;
                                                    }

                                                default:
                                                    jj_la1[21] = jj_gen;
                                                    break;
                                            }

                                            break;
                                        }

                                    default:
                                        jj_la1[22] = jj_gen;
                                        Jj_consume_token(-1);
                                        throw new ParseException();
                                        break;
                                }

                                break;
                            }

                        default:
                            jj_la1[23] = jj_gen;
                            break;
                    }

                    q = HandleQuotedTerm(field, term, fuzzySlop);
                    break;
                }

            default:
                jj_la1[24] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        {
            if ("" != null)
                return HandleBoost(q, boost);
        }

        throw new Exception("Missing return statement in function");
    }

    /// <summary>
    /// Returns the first query if splitOnWhitespace=true or otherwise the entire produced query
    /// </summary>
    public Query MultiTerm(string field, IList<BooleanClause> clauses)
    {
        Token text, whitespace, followingText;
        Query firstQuery = null;
        text = Jj_consume_token(TERM);
        if (splitOnWhitespace)
        {
            firstQuery = GetFieldQuery(field, DiscardEscapeChar(text.image), false);
            AddClause(clauses, CONJ_NONE, MOD_NONE, firstQuery);
        }

        if (GetToken(1).kind == TERM && AllowedPostMultiTerm(GetToken(2).kind))
        {
        }
        else
        {
            Jj_consume_token(-1);
            throw new ParseException();
        }

        while (true)
        {
            followingText = Jj_consume_token(TERM);
            if (splitOnWhitespace)
            {
                Query q = GetFieldQuery(field, DiscardEscapeChar(followingText.image), false);
                AddClause(clauses, CONJ_NONE, MOD_NONE, q);
            }
            else
            {
                // build up the text to send to analysis
                text.image += " " + followingText.image;
            }

            if (GetToken(1).kind == TERM && AllowedPostMultiTerm(GetToken(2).kind))
            {
            }
            else
            {
                goto label_2_end;
            }
        }

    label_2_end:
        if (splitOnWhitespace == false)
        {
            firstQuery = GetFieldQuery(field, DiscardEscapeChar(text.image), false);
            AddClause(clauses, CONJ_NONE, MOD_NONE, firstQuery);
        }

        {
            if ("" != null)
                return firstQuery;
        }

        throw new Exception("Missing return statement in function");
    }

    private bool Jj_2_1(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_1());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(0, xla);
        }
    }

    private bool Jj_2_2(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_2());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(1, xla);
        }
    }

    private bool Jj_2_3(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_3());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(2, xla);
        }
    }

    private bool Jj_3R_MultiTerm_381_3_3()
    {
        if (Jj_scan_token(TERM))
            return true;
        jj_lookingAhead = true;
        jj_semLA = GetToken(1).kind == TERM && AllowedPostMultiTerm(GetToken(2).kind);
        jj_lookingAhead = false;
        if (!jj_semLA || Jj_3R_MultiTerm_389_3_6())
            return true;
        Token xsp;
        if (Jj_3R_MultiTerm_391_5_7())
            return true;
        while (true)
        {
            xsp = jj_scanpos;
            if (Jj_3R_MultiTerm_391_5_7())
            {
                jj_scanpos = xsp;
                break;
            }
        }

        return false;
    }

    private bool Jj_3R_MultiTerm_389_3_6()
    {
        return false;
    }

    private bool Jj_3R_Clause_306_9_5()
    {
        if (Jj_scan_token(STAR))
            return true;
        if (Jj_scan_token(COLON))
            return true;
        return false;
    }

    private bool Jj_3R_Clause_305_7_4()
    {
        if (Jj_scan_token(TERM))
            return true;
        if (Jj_scan_token(COLON))
            return true;
        return false;
    }

    private bool Jj_3_2()
    {
        if (Jj_3R_MultiTerm_381_3_3())
            return true;
        return false;
    }

    private bool Jj_3_1()
    {
        if (Jj_3R_MultiTerm_381_3_3())
            return true;
        return false;
    }

    private bool Jj_3R_MultiTerm_391_5_7()
    {
        if (Jj_scan_token(TERM))
            return true;
        return false;
    }

    private bool Jj_3_3()
    {
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_3R_Clause_305_7_4())
        {
            jj_scanpos = xsp;
            if (Jj_3R_Clause_306_9_5())
                return true;
        }

        return false;
    }

    /// <summary>
    /// Generated Token Manager.
    /// </summary>
    public QueryParserTokenManager token_source;
    /// <summary>
    /// Current token.
    /// </summary>
    public Token token;
    /// <summary>
    /// Next token.
    /// </summary>
    public Token jj_nt;
    private int jj_ntk;
    private Token jj_scanpos, jj_lastpos;
    private int jj_la;
    /// <summary>
    /// Whether we are looking ahead.
    /// </summary>
    private bool jj_lookingAhead = false;
    private bool jj_semLA;
    private int jj_gen;
    private readonly int[] jj_la1 = new int[25];
    private static int[] jj_la1_0;
    private static int[] jj_la1_1;
    static QueryParser()
    {
        Jj_la1_init_0();
        Jj_la1_init_1();
    }

    private static void Jj_la1_init_0()
    {
        jj_la1_0 = new int[]
        {
            0x300,
            0x300,
            0x1c00,
            0x1c00,
            0xfda7c00,
            0xfda7f00,
            0xfda7f00,
            0x120000,
            0x40000,
            0xfda6000,
            0x9d22000,
            0x200000,
            0x40000,
            0x240000,
            0x240000,
            0x6000000,
            unchecked((int)0x90000000),
            unchecked((int)0x90000000),
            0x60000000,
            0x40000,
            0x200000,
            0x40000,
            0x240000,
            0x240000,
            0xfda2000
        };
    }

    private static void Jj_la1_init_1()
    {
        jj_la1_1 = new int[]
        {
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x1,
            0x1,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0,
            0x0
        };
    }

    private readonly JJCalls[] jj_2_rtns = new JJCalls[3];
    private bool jj_rescan = false;
    private int jj_gc = 0;
    /// <summary>
    /// Constructor with user supplied CharStream.
    /// </summary>
    protected QueryParser(CharStream stream)
    {
        token_source = new QueryParserTokenManager(stream);
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 25; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    /// <summary>
    /// Reinitialise.
    /// </summary>
    public override void ReInit(CharStream stream)
    {
        token_source.ReInit(stream);
        token = new Token();
        jj_ntk = -1;
        jj_lookingAhead = false;
        jj_gen = 0;
        for (int i = 0; i < 25; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    /// <summary>
    /// Constructor with generated Token Manager.
    /// </summary>
    protected QueryParser(QueryParserTokenManager tm)
    {
        token_source = tm;
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 25; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    /// <summary>
    /// Reinitialise.
    /// </summary>
    public virtual void ReInit(QueryParserTokenManager tm)
    {
        token_source = tm;
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 25; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    private Token Jj_consume_token(int kind)
    {
        Token oldToken;
        if ((oldToken = token).next != null)
            token = token.next;
        else
            token = token.next = token_source.GetNextToken();
        jj_ntk = -1;
        if (token.kind == kind)
        {
            jj_gen++;
            if (++jj_gc > 100)
            {
                jj_gc = 0;
                for (int i = 0; i < jj_2_rtns.Length; i++)
                {
                    JJCalls c = jj_2_rtns[i];
                    while (c != null)
                    {
                        if (c.gen < jj_gen)
                            c.first = null;
                        c = c.next;
                    }
                }
            }

            return token;
        }

        token = oldToken;
        jj_kind = kind;
        throw GenerateParseException();
    }

    private sealed class LookaheadSuccess : Exception
    {
        //public override Exception FillInStackTrace()
        //{
        //    return this;
        //}
    }

    private static readonly LookaheadSuccess jj_ls = new LookaheadSuccess();
    private bool Jj_scan_token(int kind)
    {
        if (jj_scanpos == jj_lastpos)
        {
            jj_la--;
            if (jj_scanpos.next == null)
            {
                jj_lastpos = jj_scanpos = jj_scanpos.next = token_source.GetNextToken();
            }
            else
            {
                jj_lastpos = jj_scanpos = jj_scanpos.next;
            }
        }
        else
        {
            jj_scanpos = jj_scanpos.next;
        }

        if (jj_rescan)
        {
            int i = 0;
            Token tok = token;
            while (tok != null && tok != jj_scanpos)
            {
                i++;
                tok = tok.next;
            }

            if (tok != null)
                Jj_add_error_token(kind, i);
        }

        if (jj_scanpos.kind != kind)
            return true;
        if (jj_la == 0 && jj_scanpos == jj_lastpos)
            throw jj_ls;
        return false;
    }

    /// <summary>
    /// Get the next Token.
    /// </summary>
    public Token GetNextToken()
    {
        if (token.next != null)
            token = token.next;
        else
            token = token.next = token_source.GetNextToken();
        jj_ntk = -1;
        jj_gen++;
        return token;
    }

    /// <summary>
    /// Get the specific Token.
    /// </summary>
    public Token GetToken(int index)
    {
        Token t = jj_lookingAhead ? jj_scanpos : token;
        for (int i = 0; i < index; i++)
        {
            if (t.next != null)
                t = t.next;
            else
                t = t.next = token_source.GetNextToken();
        }

        return t;
    }

    private int Jj_ntk_f()
    {
        if ((jj_nt = token.next) == null)
            return (jj_ntk = (token.next = token_source.GetNextToken()).kind);
        else
            return (jj_ntk = jj_nt.kind);
    }

    private List<int[]> jj_expentries = new List<int[]>();
    private int[] jj_expentry;
    private int jj_kind = -1;
    private int[] jj_lasttokens = new int[100];
    private int jj_endpos;
    private void Jj_add_error_token(int kind, int pos)
    {
        if (pos >= 100)
        {
            return;
        }

        if (pos == jj_endpos + 1)
        {
            jj_lasttokens[jj_endpos++] = kind;
        }
        else if (jj_endpos != 0)
        {
            jj_expentry = new int[jj_endpos];
            for (int i = 0; i < jj_endpos; i++)
            {
                jj_expentry[i] = jj_lasttokens[i];
            }

            foreach (int[] oldentry in jj_expentries)
            {
                if (oldentry.Length == jj_expentry.Length)
                {
                    bool isMatched = true;
                    for (int i = 0; i < jj_expentry.Length; i++)
                    {
                        if (oldentry[i] != jj_expentry[i])
                        {
                            isMatched = false;
                            break;
                        }
                    }

                    if (isMatched)
                    {
                        jj_expentries.Add(jj_expentry);
                        break;
                    }
                }
            }

            if (pos != 0)
            {
                jj_lasttokens[(jj_endpos = pos) - 1] = kind;
            }
        }
    }

    /// <summary>
    /// Generate ParseException.
    /// </summary>
    public virtual ParseException GenerateParseException()
    {
        jj_expentries.Clear();
        bool[] la1tokens = new bool[33];
        if (jj_kind >= 0)
        {
            la1tokens[jj_kind] = true;
            jj_kind = -1;
        }

        for (int i = 0; i < 25; i++)
        {
            if (jj_la1[i] == jj_gen)
            {
                for (int j = 0; j < 32; j++)
                {
                    if ((jj_la1_0[i] & (1 << j)) != 0)
                    {
                        la1tokens[j] = true;
                    }

                    if ((jj_la1_1[i] & (1 << j)) != 0)
                    {
                        la1tokens[32 + j] = true;
                    }
                }
            }
        }

        for (int i = 0; i < 33; i++)
        {
            if (la1tokens[i])
            {
                jj_expentry = new int[1];
                jj_expentry[0] = i;
                jj_expentries.Add(jj_expentry);
            }
        }

        jj_endpos = 0;
        Jj_rescan_token();
        Jj_add_error_token(0, 0);
        int[][] exptokseq = new int[jj_expentries.Count()][];
        for (int i = 0; i < jj_expentries.Count(); i++)
        {
            exptokseq[i] = jj_expentries[i];
        }

        return new ParseException(token, exptokseq, tokenImage);
    }

    private bool trace_enabled = false;
    /// <summary>
    /// Trace enabled.
    /// </summary>
    public bool Trace_enabled()
    {
        return trace_enabled;
    }

    /// <summary>
    /// Enable tracing.
    /// </summary>
    public void Enable_tracing()
    {
    }

    /// <summary>
    /// Disable tracing.
    /// </summary>
    public void Disable_tracing()
    {
    }

    private void Jj_rescan_token()
    {
        jj_rescan = true;
        for (int i = 0; i < 3; i++)
        {
            try
            {
                JJCalls p = jj_2_rtns[i];
                do
                {
                    if (p.gen > jj_gen)
                    {
                        jj_la = p.arg;
                        jj_lastpos = jj_scanpos = p.first;
                        switch (i)
                        {
                            case 0:
                                Jj_3_1();
                                break;
                            case 1:
                                Jj_3_2();
                                break;
                            case 2:
                                Jj_3_3();
                                break;
                        }
                    }

                    p = p.next;
                }
                while (p != null);
            }
            catch (LookaheadSuccess ls)
            {
            }
        }

        jj_rescan = false;
    }

    private void Jj_save(int index, int xla)
    {
        JJCalls p = jj_2_rtns[index];
        while (p.gen > jj_gen)
        {
            if (p.next == null)
            {
                p = p.next = new JJCalls();
                break;
            }

            p = p.next;
        }

        p.gen = jj_gen + xla - jj_la;
        p.first = token;
        p.arg = xla;
    }

    internal sealed class JJCalls
    {
        internal int gen;
        internal Token first;
        internal int arg;
        internal JJCalls next;
    }
}
