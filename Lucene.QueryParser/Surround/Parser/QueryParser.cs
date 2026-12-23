using Lucene.Queryparser.Charstream;
using Lucene.Queryparser.Surround.Query;
using Lucene.Queryparser.Charstream;
using static Lucene.Queryparser.Surround.Parser.QueryParserConstants;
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
using System.Globalization;

namespace Lucene.Queryparser.Surround.Parser;
public class QueryParser : QueryParserConstants
{
    internal static readonly int MINIMUM_PREFIX_LENGTH = 3;
    internal static readonly int MINIMUM_CHARS_IN_TRUNC = 3;
    internal static readonly string TRUNCATION_ERROR_MESSAGE = "Too unrestrictive truncation: ";
    internal static readonly string BOOST_ERROR_MESSAGE = "Cannot handle boost value: ";
    /* CHECKME: These should be the same as for the tokenizer. How? */
    internal static readonly char TRUNCATOR = '*';
    internal static readonly char ANY_CHAR = '?';
    internal static readonly char FIELD_OPERATOR = ':';
    public static SrndQuery Parse(string query)
    {
        QueryParser parser = new QueryParser();
        return parser.Parse2(query);
    }

    public QueryParser() : this(new FastCharStream(new System.IO.StringReader("")))
    {
    }

    public virtual SrndQuery Parse2(string query)
    {
        ReInit(new FastCharStream(new System.IO.StringReader(query)));
        try
        {
            return TopSrndQuery();
        }
        catch (TokenMgrError tme)
        {
            throw new ParseException(tme.GetMessage());
        }
    }

    protected virtual SrndQuery GetFieldsQuery(SrndQuery q, List<string> fieldNames)
    {
        /* FIXME: check acceptable subquery: at least one subquery should not be
         * a fields query.
         */
        return new FieldsQuery(q, fieldNames, FIELD_OPERATOR);
    }

    protected virtual SrndQuery GetOrQuery(IList<SrndQuery> queries, bool infix, Token orToken)
    {
        return new OrQuery(queries, infix, orToken.image);
    }

    protected virtual SrndQuery GetAndQuery(IList<SrndQuery> queries, bool infix, Token andToken)
    {
        return new AndQuery(queries, infix, andToken.image);
    }

    protected virtual SrndQuery GetNotQuery(IList<SrndQuery> queries, Token notToken)
    {
        return new NotQuery(queries, notToken.image);
    }

    protected static int GetOpDistance(string distanceOp)
    {
        /* W, 2W, 3W etc -> 1, 2 3, etc. Same for N, 2N ... */
        return distanceOp.Length == 1 ? 1 : int.Parse(distanceOp.Substring(0, distanceOp.Length - 1), CultureInfo.InvariantCulture);
    }

    protected static void CheckDistanceSubQueries(DistanceQuery distq, string opName)
    {
        string m = distq.DistanceSubQueryNotAllowed();
        if (m != null)
        {
            throw new ParseException("Operator " + opName + ": " + m);
        }
    }

    protected virtual SrndQuery GetDistanceQuery(IList<SrndQuery> queries, bool infix, Token dToken, bool ordered)
    {
        DistanceQuery dq = new DistanceQuery(queries, infix, GetOpDistance(dToken.image), dToken.image, ordered);
        CheckDistanceSubQueries(dq, dToken.image);
        return dq;
    }

    protected virtual SrndQuery GetTermQuery(string term, bool quoted)
    {
        return new SrndTermQuery(term, quoted);
    }

    protected virtual bool AllowedSuffix(string suffixed)
    {
        return (suffixed.Length - 1) >= MINIMUM_PREFIX_LENGTH;
    }

    protected virtual SrndQuery GetPrefixQuery(string prefix, bool quoted)
    {
        return new SrndPrefixQuery(prefix, quoted, TRUNCATOR);
    }

    protected virtual bool AllowedTruncation(string truncated)
    {
        /* At least 3 normal characters needed. */
        int nrNormalChars = 0;
        for (int i = 0; i < truncated.Length; i++)
        {
            char c = truncated.CharAt(i);
            if ((c != TRUNCATOR) && (c != ANY_CHAR))
            {
                nrNormalChars++;
            }
        }

        return nrNormalChars >= MINIMUM_CHARS_IN_TRUNC;
    }

    protected virtual SrndQuery GetTruncQuery(string truncated)
    {
        return new SrndTruncQuery(truncated);
    }

    public SrndQuery TopSrndQuery()
    {
        SrndQuery q;
        q = FieldsQuery();
        Jj_consume_token(0);
        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery FieldsQuery()
    {
        SrndQuery q;
        List<string> fieldNames;
        fieldNames = OptionalFields();
        q = OrQuery();
        {
            if ("" != null)
                return (fieldNames == null) ? q : GetFieldsQuery(q, fieldNames);
        }

        throw new Exception("Missing return statement in function");
    }

    public List<string> OptionalFields()
    {
        Token fieldName;
        List<string> fieldNames = null;
            while (true)
            {
                if (Jj_2_1(2))
                {
                }
                else
                {
                    break;
                }

                // to the colon
                fieldName = Jj_consume_token(TERM);
                Jj_consume_token(COLON);
                if (fieldNames == null)
                {
                    fieldNames = new List<string>();
                }

                fieldNames.Add(fieldName.image);
            }

        {
            if ("" != null)
                return fieldNames;
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery OrQuery()
    {
        SrndQuery q;
        List<SrndQuery> queries = null;
        Token oprt = null;
        q = AndQuery();
            while (true)
            {
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case OR:
                    {
                        break;
                    }

                    default:
                        jj_la1[0] = jj_gen;
                        goto breakLabel2;
                }

                oprt = Jj_consume_token(OR);
                /* keep only last used operator */
                if (queries == null)
                {
                    queries = new List<SrndQuery>();
                    queries.Add(q);
                }

                q = AndQuery();
                queries.Add(q);
            }

        breakLabel2:;

        {
            if ("" != null)
                return (queries == null) ? q : GetOrQuery(queries, true, oprt);
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery AndQuery()
    {
        SrndQuery q;
        List<SrndQuery> queries = null;
        Token oprt = null;
        q = NotQuery();
            while (true)
            {
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case AND:
                    {
                        break;
                    }

                    default:
                        jj_la1[1] = jj_gen;
                        goto breakLabel3;
                }

                oprt = Jj_consume_token(AND);
                /* keep only last used operator */
                if (queries == null)
                {
                    queries = new List<SrndQuery>();
                    queries.Add(q);
                }

                q = NotQuery();
                queries.Add(q);
            }

        breakLabel3:;

        {
            if ("" != null)
                return (queries == null) ? q : GetAndQuery(queries, true, oprt);
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery NotQuery()
    {
        SrndQuery q;
        List<SrndQuery> queries = null;
        Token oprt = null;
        q = NQuery();
            while (true)
            {
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case NOT:
                    {
                        break;
                    }

                    default:
                        jj_la1[2] = jj_gen;
                        goto breakLabel4;
                }

                oprt = Jj_consume_token(NOT);
                /* keep only last used operator */
                if (queries == null)
                {
                    queries = new List<SrndQuery>();
                    queries.Add(q);
                }

                q = NQuery();
                queries.Add(q);
            }

        breakLabel4:;

        {
            if ("" != null)
                return (queries == null) ? q : GetNotQuery(queries, oprt);
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery NQuery()
    {
        SrndQuery q;
        List<SrndQuery> queries;
        Token dt;
        q = WQuery();
            while (true)
            {
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case N:
                    {
                        break;
                    }

                    default:
                        jj_la1[3] = jj_gen;
                        goto breakLabel5;
                }

                dt = Jj_consume_token(N);
                queries = new List<SrndQuery>();
                queries.Add(q);
                q = WQuery();
                queries.Add(q);
                q = GetDistanceQuery(queries, true, dt, false);
            }

        breakLabel5:;

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery WQuery()
    {
        SrndQuery q;
        List<SrndQuery> queries;
        Token wt;
        q = PrimaryQuery();
            while (true)
            {
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case W:
                    {
                        break;
                    }

                    default:
                        jj_la1[4] = jj_gen;
                        goto breakLabel6;
                }

                wt = Jj_consume_token(W);
                queries = new List<SrndQuery>();
                queries.Add(q);
                q = PrimaryQuery();
                queries.Add(q);
                q = GetDistanceQuery(queries, true, wt, true);
            }

        breakLabel6:;

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery PrimaryQuery()
    {
        /* bracketed weighted query or weighted term */
        SrndQuery q;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case LPAREN:
            {
                Jj_consume_token(LPAREN);
                q = FieldsQuery();
                Jj_consume_token(RPAREN);
                break;
            }

            case OR:
            case AND:
            case W:
            case N:
            {
                q = PrefixOperatorQuery();
                break;
            }

            case TRUNCQUOTED:
            case QUOTED:
            case SUFFIXTERM:
            case TRUNCTERM:
            case TERM:
            {
                q = SimpleTerm();
                break;
            }

            default:
                jj_la1[5] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        OptionalWeights(q);
        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery PrefixOperatorQuery()
    {
        Token oprt;
        IList<SrndQuery> queries;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case OR:
            {
                oprt = Jj_consume_token(OR);
                /* prefix OR */
                queries = FieldsQueryList();
                {
                    if ("" != null)
                        return GetOrQuery(queries, false, oprt);
                }

                break;
            }

            case AND:
            {
                oprt = Jj_consume_token(AND);
                /* prefix AND */
                queries = FieldsQueryList();
                {
                    if ("" != null)
                        return GetAndQuery(queries, false, oprt);
                }

                break;
            }

            case N:
            {
                oprt = Jj_consume_token(N);
                /* prefix N */
                queries = FieldsQueryList();
                {
                    if ("" != null)
                        return GetDistanceQuery(queries, false, oprt, false);
                }

                break;
            }

            case W:
            {
                oprt = Jj_consume_token(W);
                /* prefix W */
                queries = FieldsQueryList();
                {
                    if ("" != null)
                        return GetDistanceQuery(queries, false, oprt, true);
                }

                break;
            }

            default:
                jj_la1[6] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        throw new Exception("Missing return statement in function");
    }

    public IList<SrndQuery> FieldsQueryList()
    {
        SrndQuery q;
        List<SrndQuery> queries = new List<SrndQuery>();
        Jj_consume_token(LPAREN);
        q = FieldsQuery();
        queries.Add(q);
            while (true)
            {
                Jj_consume_token(COMMA);
                q = FieldsQuery();
                queries.Add(q);
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case COMMA:
                    {
                        break;
                    }

                    default:
                        jj_la1[7] = jj_gen;
                        goto breakLabel7;
                }
            }

        breakLabel7:;

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return queries;
        }

        throw new Exception("Missing return statement in function");
    }

    public SrndQuery SimpleTerm()
    {
        Token term;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case TERM:
            {
                term = Jj_consume_token(TERM);
                {
                    if ("" != null)
                        return GetTermQuery(term.image, false);
                }

                break;
            }

            case QUOTED:
            {
                term = Jj_consume_token(QUOTED);
                {
                    if ("" != null)
                        return GetTermQuery(term.image.Substring(1, term.image.Length - 1), true);
                }

                break;
            }

            case SUFFIXTERM:
            {
                term = Jj_consume_token(SUFFIXTERM);
                /* ending in * */
                if (!AllowedSuffix(term.image))
                {
                    {
                        if (true)
                            throw new ParseException(TRUNCATION_ERROR_MESSAGE + term.image);
                    }
                }

                {
                    if ("" != null)
                        return GetPrefixQuery(term.image.Substring(0, term.image.Length - 1), false);
                }

                break;
            }

            case TRUNCTERM:
            {
                term = Jj_consume_token(TRUNCTERM);
                /* with at least one * or ? */
                if (!AllowedTruncation(term.image))
                {
                    {
                        if (true)
                            throw new ParseException(TRUNCATION_ERROR_MESSAGE + term.image);
                    }
                }

                {
                    if ("" != null)
                        return GetTruncQuery(term.image);
                }

                break;
            }

            case TRUNCQUOTED:
            {
                term = Jj_consume_token(TRUNCQUOTED);
                /* eg. "9b-b,m"* */
                if ((term.image.Length - 3) < MINIMUM_PREFIX_LENGTH)
                {
                    {
                        if (true)
                            throw new ParseException(TRUNCATION_ERROR_MESSAGE + term.image);
                    }
                }

                {
                    if ("" != null)
                        return GetPrefixQuery(term.image.Substring(1, term.image.Length - 2), true);
                }

                break;
            }

            default:
                jj_la1[8] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        throw new Exception("Missing return statement in function");
    }

    public void OptionalWeights(SrndQuery q)
    {
        Token weight = null;
            while (true)
            {
                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                {
                    case CARAT:
                    {
                        break;
                    }

                    default:
                        jj_la1[9] = jj_gen;
                        goto breakLabel8;
                }

                Jj_consume_token(CARAT);
                weight = Jj_consume_token(NUMBER);
                float f;
                try
                {
                    f = float.Parse(weight.image, System.Globalization.CultureInfo.InvariantCulture);
                }
                catch (Exception floatExc)
                {
                    {
                        if (true)
                            throw new ParseException(BOOST_ERROR_MESSAGE + weight.image + " (" + floatExc + ")");
                    }
                }

                if (f <= 0.0)
                {
                    {
                        if (true)
                            throw new ParseException(BOOST_ERROR_MESSAGE + weight.image);
                    }
                }

                q.SetWeight(f * q.GetWeight()); /* left associative, fwiw */
            }

        breakLabel8:;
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

    private bool Jj_3_1()
    {
        if (Jj_scan_token(TERM))
            return true;
        if (Jj_scan_token(COLON))
            return true;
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
    private int jj_gen;
    private readonly int[] jj_la1 = new int[10];
    private static int[] jj_la1_0;
    static QueryParser()
    {
        Jj_la1_init_0();
    }

    private static void Jj_la1_init_0()
    {
        jj_la1_0 = new int[]
        {
            0x100,
            0x200,
            0x400,
            0x1000,
            0x800,
            0x7c3b00,
            0x1b00,
            0x8000,
            0x7c0000,
            0x20000
        };
    }

    private readonly JJCalls[] jj_2_rtns = new JJCalls[1];
    private bool jj_rescan = false;
    private int jj_gc = 0;
    /// <summary>
    /// Constructor with user supplied CharStream.
    /// </summary>
    public QueryParser(CharStream stream)
    {
        token_source = new QueryParserTokenManager(stream);
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 10; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    /// <summary>
    /// Reinitialise.
    /// </summary>
    public virtual void ReInit(CharStream stream)
    {
        token_source.ReInit(stream);
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 10; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    /// <summary>
    /// Constructor with generated Token Manager.
    /// </summary>
    public QueryParser(QueryParserTokenManager tm)
    {
        token_source = tm;
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 10; i++)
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
        for (int i = 0; i < 10; i++)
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
        Token t = token;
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
        bool[] la1tokens = new bool[24];
        if (jj_kind >= 0)
        {
            la1tokens[jj_kind] = true;
            jj_kind = -1;
        }

        for (int i = 0; i < 10; i++)
        {
            if (jj_la1[i] == jj_gen)
            {
                for (int j = 0; j < 32; j++)
                {
                    if ((jj_la1_0[i] & (1 << j)) != 0)
                    {
                        la1tokens[j] = true;
                    }
                }
            }
        }

        for (int i = 0; i < 24; i++)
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
        for (int i = 0; i < 1; i++)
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
