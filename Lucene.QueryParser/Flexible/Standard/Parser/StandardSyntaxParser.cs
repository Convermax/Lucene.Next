using static Lucene.Queryparser.Flexible.Standard.Parser.EscapeQuerySyntaxImpl;
using Lucene.Queryparser.Charstream;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Messages;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Queryparser.Flexible.Standard.Nodes.Intervalfn;
using Lucene.Queryparser.Charstream;
using static Lucene.Queryparser.Flexible.Standard.Parser.EscapeQuerySyntaxImpl;
using static Lucene.Queryparser.Flexible.Standard.Parser.StandardSyntaxParserConstants;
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

namespace Lucene.Queryparser.Flexible.Standard.Parser;

public class StandardSyntaxParser : SyntaxParser, StandardSyntaxParserConstants
{
    public StandardSyntaxParser() : this(new FastCharStream(Reader.NullReader()))
    {
    }

    /// <summary>
    /// Parses a query string, returning a {@link
    /// org.apache.lucene.queryparser.flexible.core.nodes.QueryNode}.
    /// </summary>
    /// <param name = "query">the query string to be parsed.</param>
    /// <exception cref = "ParseException">if the parsing fails</exception>
    public virtual QueryNode Parse(ICharSequence query, ICharSequence field)
    {
        ReInit(new FastCharStream(new System.IO.StringReader(query.ToString())));
        try
        {
            return TopLevelQuery(field);
        }
        catch (ParseException tme)
        {
            tme.SetQuery(query);
            throw;
        }
        catch (Exception tme)
        {
            Message message = new MessageImpl(QueryParserMessages.INVALID_SYNTAX_CANNOT_PARSE, query, tme.GetMessage());
            QueryNodeParseException e = new QueryNodeParseException(tme);
            e.SetQuery(query);
            e.SetNonLocalizedMessage(message);
            throw e;
        }
    }

    public static float ParseFloat(Token token)
    {
        return Float.ParseFloat(token.image);
    }

    public static int ParseInt(Token token)
    {
        return int.Parse(token.image);
    }

    public QueryNode TopLevelQuery(ICharSequence field)
    {
        QueryNode q;
        q = Query(field);
        Jj_consume_token(0);
        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode Query(ICharSequence field)
    {
        List<QueryNode> clauses = new List();
        QueryNode node;
        while (true)
        {
            node = DisjQuery(field);
            clauses.Add(node);
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case NOT:
                case FN_PREFIX:
                case PLUS:
                case MINUS:
                case QUOTED:
                case NUMBER:
                case TERM:
                case REGEXPTERM:
                case RANGEIN_START:
                case RANGEEX_START:
                case LPAREN:
                    {
                        break;
                    }

                default:
                    jj_la1[0] = jj_gen;
                    goto breakLabel1;
            }
        }

    breakLabel1:;

        // Handle the case of a "pure" negation query which
        // needs to be wrapped as a boolean query, otherwise
        // the returned result drops the negation.
        if (clauses.Count == 1)
        {
            QueryNode first = clauses[0];
            if (first is ModifierQueryNode && ((ModifierQueryNode)(first)).GetModifier() == ModifierQueryNode.Modifier.MOD_NOT)
            {
                clauses[0] = new BooleanQueryNode(Collections.SingletonList(first));
            }
        }

        {
            if ("" != null)
                return clauses.Count == 1 ? clauses[0] : new BooleanQueryNode(clauses);
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode DisjQuery(ICharSequence field)
    {
        List<QueryNode> clauses = new List();
        QueryNode node;
        node = ConjQuery(field);
        clauses.Add(node);
        while (true)
        {
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case OR:
                    {
                        break;
                    }

                default:
                    jj_la1[1] = jj_gen;
                    goto breakLabel2;
            }

            Jj_consume_token(OR);
            node = ConjQuery(field);
            clauses.Add(node);
        }

    breakLabel2:;

        {
            if ("" != null)
                return clauses.Count == 1 ? clauses[0] : new OrQueryNode(clauses);
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode ConjQuery(ICharSequence field)
    {
        List<QueryNode> clauses = new List();
        QueryNode node;
        node = ModClause(field);
        clauses.Add(node);
        while (true)
        {
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case AND:
                    {
                        break;
                    }

                default:
                    jj_la1[2] = jj_gen;
                    goto breakLabel3;
            }

            Jj_consume_token(AND);
            node = ModClause(field);
            clauses.Add(node);
        }

    breakLabel3:;

        {
            if ("" != null)
                return clauses.Count == 1 ? clauses[0] : new AndQueryNode(clauses);
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode ModClause(ICharSequence field)
    {
        QueryNode q;
        ModifierQueryNode.Modifier modifier = ModifierQueryNode.Modifier.MOD_NONE;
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
                                modifier = ModifierQueryNode.Modifier.MOD_REQ;
                                break;
                            }

                        case NOT:
                        case MINUS:
                            {
                                switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                                {
                                    case MINUS:
                                        {
                                            Jj_consume_token(MINUS);
                                            break;
                                        }

                                    case NOT:
                                        {
                                            Jj_consume_token(NOT);
                                            break;
                                        }

                                    default:
                                        jj_la1[3] = jj_gen;
                                        Jj_consume_token(-1);
                                        throw new ParseException();
                                        break;
                                }

                                modifier = ModifierQueryNode.Modifier.MOD_NOT;
                                break;
                            }

                        default:
                            jj_la1[4] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    break;
                }

            default:
                jj_la1[5] = jj_gen;
                break;
        }

        q = Clause(field);
        if (modifier != ModifierQueryNode.Modifier.MOD_NONE)
        {
            q = new ModifierQueryNode(q, modifier);
        }

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode Clause(ICharSequence field)
    {
        QueryNode q;
        if (Jj_2_3(2))
        {
            q = FieldRangeExpr(field);
        }
        else
        {
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case FN_PREFIX:
                case QUOTED:
                case NUMBER:
                case TERM:
                case REGEXPTERM:
                case RANGEIN_START:
                case RANGEEX_START:
                case LPAREN:
                    {
                        if (Jj_2_1(2))
                        {
                            field = FieldName();
                            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                            {
                                case OP_COLON:
                                    {
                                        Jj_consume_token(OP_COLON);
                                        break;
                                    }

                                case OP_EQUAL:
                                    {
                                        Jj_consume_token(OP_EQUAL);
                                        break;
                                    }

                                default:
                                    jj_la1[6] = jj_gen;
                                    Jj_consume_token(-1);
                                    throw new ParseException();
                                    break;
                            }
                        }
                        else
                        {
                        }

                        if (Jj_2_2(2))
                        {
                            q = Term(field);
                        }
                        else
                        {
                            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                            {
                                case LPAREN:
                                    {
                                        q = GroupingExpr(field);
                                        break;
                                    }

                                case FN_PREFIX:
                                case QUOTED:
                                case NUMBER:
                                case TERM:
                                    {
                                        q = IntervalExpr(field);
                                        break;
                                    }

                                default:
                                    jj_la1[7] = jj_gen;
                                    Jj_consume_token(-1);
                                    throw new ParseException();
                                    break;
                            }
                        }

                        break;
                    }

                default:
                    jj_la1[8] = jj_gen;
                    Jj_consume_token(-1);
                    throw new ParseException();
                    break;
            }
        }

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private ICharSequence FieldName()
    {
        Token name;
        name = Jj_consume_token(TERM);
        {
            if ("" != null)
                return DiscardEscapeChar(name.image);
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode GroupingExpr(ICharSequence field)
    {
        QueryNode q;
        Token boost, minShouldMatch = null;
        Jj_consume_token(LPAREN);
        q = Query(field);
        Jj_consume_token(RPAREN);
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case CARAT:
                {
                    q = Boost(q);
                    break;
                }

            default:
                jj_la1[9] = jj_gen;
                break;
        }

        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case 56:
                {
                    Jj_consume_token(56);
                    minShouldMatch = Jj_consume_token(NUMBER);
                    break;
                }

            default:
                jj_la1[10] = jj_gen;
                break;
        }

        if (minShouldMatch != null)
        {
            q = new MinShouldMatchNode(ParseInt(minShouldMatch), new GroupQueryNode(q));
        }
        else
        {
            q = new GroupQueryNode(q);
        }

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalQueryNode IntervalExpr(ICharSequence field)
    {
        IntervalFunction source;
        source = IntervalFun();
        {
            if ("" != null)
                return new IntervalQueryNode(field == null ? null : field.ToString(), source);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalFun()
    {
        IntervalFunction source;
        if (Jj_2_4(2))
        {
            source = IntervalAtLeast();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_5(2))
        {
            source = IntervalMaxWidth();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_6(2))
        {
            source = IntervalMaxGaps();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_7(2))
        {
            source = IntervalOrdered();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_8(2))
        {
            source = IntervalUnordered();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_9(2))
        {
            source = IntervalUnorderedNoOverlaps();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_10(2))
        {
            source = IntervalOr();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_11(2))
        {
            source = IntervalWildcard();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_12(2))
        {
            source = IntervalAfter();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_13(2))
        {
            source = IntervalBefore();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_14(2))
        {
            source = IntervalPhrase();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_15(2))
        {
            source = IntervalContaining();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_16(2))
        {
            source = IntervalNotContaining();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_17(2))
        {
            source = IntervalContainedBy();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_18(2))
        {
            source = IntervalNotContainedBy();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_19(2))
        {
            source = IntervalWithin();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_20(2))
        {
            source = IntervalNotWithin();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_21(2))
        {
            source = IntervalOverlapping();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_22(2))
        {
            source = IntervalNonOverlapping();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_23(2))
        {
            source = IntervalExtend();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_24(2))
        {
            source = IntervalFuzzyTerm();
            {
                if ("" != null)
                    return source;
            }
        }
        else if (Jj_2_25(2))
        {
            source = IntervalText();
            {
                if ("" != null)
                    return source;
            }
        }
        else
        {
            Jj_consume_token(-1);
            throw new ParseException();
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalAtLeast()
    {
        IntervalFunction source;
        List<IntervalFunction> sources = new List<IntervalFunction>();
        Token minShouldMatch;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(ATLEAST);
        Jj_consume_token(LPAREN);
        minShouldMatch = Jj_consume_token(NUMBER);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case FN_PREFIX:
                case QUOTED:
                case NUMBER:
                case TERM:
                    {
                        break;
                    }

                default:
                    jj_la1[11] = jj_gen;
                    goto breakLabel4;
            }
        }

    breakLabel4:;

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new AtLeast(ParseInt(minShouldMatch), sources);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalMaxWidth()
    {
        IntervalFunction source;
        Token maxWidth;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(MAXWIDTH);
        Jj_consume_token(LPAREN);
        maxWidth = Jj_consume_token(NUMBER);
        source = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new MaxWidth(ParseInt(maxWidth), source);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalMaxGaps()
    {
        IntervalFunction source;
        Token maxGaps;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(MAXGAPS);
        Jj_consume_token(LPAREN);
        maxGaps = Jj_consume_token(NUMBER);
        source = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new MaxGaps(ParseInt(maxGaps), source);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalUnordered()
    {
        IntervalFunction source;
        List<IntervalFunction> sources = new List<IntervalFunction>();
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(UNORDERED);
        Jj_consume_token(LPAREN);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case FN_PREFIX:
                case QUOTED:
                case NUMBER:
                case TERM:
                    {
                        break;
                    }

                default:
                    jj_la1[12] = jj_gen;
                    goto breakLabel5;
            }
        }

    breakLabel5:;

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Unordered(sources);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalUnorderedNoOverlaps()
    {
        IntervalFunction a, b;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(UNORDERED_NO_OVERLAPS);
        Jj_consume_token(LPAREN);
        a = IntervalFun();
        b = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new UnorderedNoOverlaps(a, b);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalOrdered()
    {
        IntervalFunction source;
        List<IntervalFunction> sources = new List<IntervalFunction>();
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(ORDERED);
        Jj_consume_token(LPAREN);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case FN_PREFIX:
                case QUOTED:
                case NUMBER:
                case TERM:
                    {
                        break;
                    }

                default:
                    jj_la1[13] = jj_gen;
                    goto breakLabel6;
            }
        }

    breakLabel6:;

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Ordered(sources);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalOr()
    {
        IntervalFunction source;
        List<IntervalFunction> sources = new List<IntervalFunction>();
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(FN_OR);
        Jj_consume_token(LPAREN);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case FN_PREFIX:
                case QUOTED:
                case NUMBER:
                case TERM:
                    {
                        break;
                    }

                default:
                    jj_la1[14] = jj_gen;
                    goto breakLabel7;
            }
        }

    breakLabel7:;

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Or(sources);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalPhrase()
    {
        IntervalFunction source;
        List<IntervalFunction> sources = new List<IntervalFunction>();
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(PHRASE);
        Jj_consume_token(LPAREN);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
            {
                case FN_PREFIX:
                case QUOTED:
                case NUMBER:
                case TERM:
                    {
                        break;
                    }

                default:
                    jj_la1[15] = jj_gen;
                    goto breakLabel8;
            }
        }

    breakLabel8:;

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Phrase(sources);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalBefore()
    {
        IntervalFunction source;
        IntervalFunction reference;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(BEFORE);
        Jj_consume_token(LPAREN);
        source = IntervalFun();
        reference = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Before(source, reference);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalAfter()
    {
        IntervalFunction source;
        IntervalFunction reference;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(AFTER);
        Jj_consume_token(LPAREN);
        source = IntervalFun();
        reference = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new After(source, reference);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalContaining()
    {
        IntervalFunction big;
        IntervalFunction small;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(CONTAINING);
        Jj_consume_token(LPAREN);
        big = IntervalFun();
        small = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Containing(big, small);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalNotContaining()
    {
        IntervalFunction minuend;
        IntervalFunction subtrahend;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(NOT_CONTAINING);
        Jj_consume_token(LPAREN);
        minuend = IntervalFun();
        subtrahend = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new NotContaining(minuend, subtrahend);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalContainedBy()
    {
        IntervalFunction big;
        IntervalFunction small;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(CONTAINED_BY);
        Jj_consume_token(LPAREN);
        small = IntervalFun();
        big = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new ContainedBy(small, big);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalNotContainedBy()
    {
        IntervalFunction big;
        IntervalFunction small;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(NOT_CONTAINED_BY);
        Jj_consume_token(LPAREN);
        small = IntervalFun();
        big = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new NotContainedBy(small, big);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalWithin()
    {
        IntervalFunction source, reference;
        Token positions;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(WITHIN);
        Jj_consume_token(LPAREN);
        source = IntervalFun();
        positions = Jj_consume_token(NUMBER);
        reference = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Within(source, ParseInt(positions), reference);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalExtend()
    {
        IntervalFunction source;
        Token before, after;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(EXTEND);
        Jj_consume_token(LPAREN);
        source = IntervalFun();
        before = Jj_consume_token(NUMBER);
        after = Jj_consume_token(NUMBER);
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Extend(source, ParseInt(before), ParseInt(after));
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalNotWithin()
    {
        IntervalFunction minuend, subtrahend;
        Token positions;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(NOT_WITHIN);
        Jj_consume_token(LPAREN);
        minuend = IntervalFun();
        positions = Jj_consume_token(NUMBER);
        subtrahend = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new NotWithin(minuend, ParseInt(positions), subtrahend);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalOverlapping()
    {
        IntervalFunction source, reference;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(OVERLAPPING);
        Jj_consume_token(LPAREN);
        source = IntervalFun();
        reference = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Overlapping(source, reference);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalNonOverlapping()
    {
        IntervalFunction minuend, subtrahend;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(NON_OVERLAPPING);
        Jj_consume_token(LPAREN);
        minuend = IntervalFun();
        subtrahend = IntervalFun();
        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new NonOverlapping(minuend, subtrahend);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalWildcard()
    {
        string wildcard;
        Token maxExpansions = null;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(WILDCARD);
        Jj_consume_token(LPAREN);
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case NUMBER:
            case TERM:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case TERM:
                            {
                                Jj_consume_token(TERM);
                                break;
                            }

                        case NUMBER:
                            {
                                Jj_consume_token(NUMBER);
                                break;
                            }

                        default:
                            jj_la1[16] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    wildcard = token.image;
                    break;
                }

            case QUOTED:
                {
                    Jj_consume_token(QUOTED);
                    wildcard = token.image.Substring(1, token.image.Length() - 1);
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
            case NUMBER:
                {
                    maxExpansions = Jj_consume_token(NUMBER);
                    break;
                }

            default:
                jj_la1[18] = jj_gen;
                break;
        }

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new Wildcard(wildcard, maxExpansions == null ? 0 : ParseInt(maxExpansions));
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalFuzzyTerm()
    {
        string term;
        Token maxEdits = null;
        Token maxExpansions = null;
        Jj_consume_token(FN_PREFIX);
        Jj_consume_token(FUZZYTERM);
        Jj_consume_token(LPAREN);
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case NUMBER:
            case TERM:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case TERM:
                            {
                                Jj_consume_token(TERM);
                                break;
                            }

                        case NUMBER:
                            {
                                Jj_consume_token(NUMBER);
                                break;
                            }

                        default:
                            jj_la1[19] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    term = token.image;
                    break;
                }

            case QUOTED:
                {
                    Jj_consume_token(QUOTED);
                    term = token.image.Substring(1, token.image.Length() - 1);
                    break;
                }

            default:
                jj_la1[20] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        if (Jj_2_26(2))
        {
            maxEdits = Jj_consume_token(NUMBER);
        }
        else
        {
        }

        if (Jj_2_27(2))
        {
            maxExpansions = Jj_consume_token(NUMBER);
        }
        else
        {
        }

        Jj_consume_token(RPAREN);
        {
            if ("" != null)
                return new FuzzyTerm(term, maxEdits == null ? null : ParseInt(maxEdits), maxExpansions == null ? null : ParseInt(maxExpansions));
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalText()
    {
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case QUOTED:
                {
                    Jj_consume_token(QUOTED);
                    {
                        if ("" != null)
                            return new AnalyzedText(token.image.Substring(1, token.image.Length() - 1));
                    }

                    break;
                }

            case NUMBER:
            case TERM:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case TERM:
                            {
                                Jj_consume_token(TERM);
                                break;
                            }

                        case NUMBER:
                            {
                                Jj_consume_token(NUMBER);
                                break;
                            }

                        default:
                            jj_la1[21] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    {
                        if ("" != null)
                            return new AnalyzedText(token.image);
                    }

                    break;
                }

            default:
                jj_la1[22] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode Boost(QueryNode node)
    {
        Token boost;
        Jj_consume_token(CARAT);
        boost = Jj_consume_token(NUMBER);
        {
            if ("" != null)
                return node == null ? node : new BoostQueryNode(node, ParseFloat(boost));
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode FuzzyOp(ICharSequence field, Token term, QueryNode node)
    {
        Token similarity = null;
        Jj_consume_token(TILDE);
        if (Jj_2_28(2))
        {
            similarity = Jj_consume_token(NUMBER);
        }
        else
        {
        }

        float fms = org.apache.lucene.search.FuzzyQuery.defaultMaxEdits;
        if (similarity != null)
        {
            fms = ParseFloat(similarity);
            if (fms < 0.0F)
            {
                {
                    if (true)
                        throw new ParseException(new MessageImpl(QueryParserMessages.INVALID_SYNTAX_FUZZY_LIMITS));
                }
            }
            else if (fms >= 1.0F && fms != (int)(fms))
            {
                {
                    if (true)
                        throw new ParseException(new MessageImpl(QueryParserMessages.INVALID_SYNTAX_FUZZY_EDITS));
                }
            }
        }

        {
            if ("" != null)
                return new FuzzyQueryNode(field, DiscardEscapeChar(term.image), fms, term.beginColumn, term.endColumn);
        }

        throw new Exception("Missing return statement in function");
    }

    private TermRangeQueryNode FieldRangeExpr(ICharSequence field)
    {
        Token @operator, term;
        FieldQueryNode qLower, qUpper;
        bool lowerInclusive, upperInclusive;
        field = FieldName();
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case OP_LESSTHAN:
                {
                    Jj_consume_token(OP_LESSTHAN);
                    break;
                }

            case OP_LESSTHANEQ:
                {
                    Jj_consume_token(OP_LESSTHANEQ);
                    break;
                }

            case OP_MORETHAN:
                {
                    Jj_consume_token(OP_MORETHAN);
                    break;
                }

            case OP_MORETHANEQ:
                {
                    Jj_consume_token(OP_MORETHANEQ);
                    break;
                }

            default:
                jj_la1[23] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        @operator = token;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case TERM:
                {
                    Jj_consume_token(TERM);
                    break;
                }

            case QUOTED:
                {
                    Jj_consume_token(QUOTED);
                    break;
                }

            case NUMBER:
                {
                    Jj_consume_token(NUMBER);
                    break;
                }

            default:
                jj_la1[24] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        term = token;
        if (term.kind == QUOTED)
        {
            term.image = term.image.Substring(1, term.image.Length() - 1);
        }

        switch (@operator.kind)
        {
            case OP_LESSTHAN:
                lowerInclusive = true;
                upperInclusive = false;
                qLower = new FieldQueryNode(field, "*", term.beginColumn, term.endColumn);
                qUpper = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                break;
            case OP_LESSTHANEQ:
                lowerInclusive = true;
                upperInclusive = true;
                qLower = new FieldQueryNode(field, "*", term.beginColumn, term.endColumn);
                qUpper = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                break;
            case OP_MORETHAN:
                lowerInclusive = false;
                upperInclusive = true;
                qLower = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                qUpper = new FieldQueryNode(field, "*", term.beginColumn, term.endColumn);
                break;
            case OP_MORETHANEQ:
                lowerInclusive = true;
                upperInclusive = true;
                qLower = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                qUpper = new FieldQueryNode(field, "*", term.beginColumn, term.endColumn);
                break;
            default:
                {
                    if (true)
                        throw new Exception("Unhandled case, operator=" + @operator);
                }

                break;
        }

        {
            if ("" != null)
                return new TermRangeQueryNode(qLower, qUpper, lowerInclusive, upperInclusive);
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode Term(ICharSequence field)
    {
        QueryNode q;
        Token term, fuzzySlop = null;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case REGEXPTERM:
                {
                    term = Jj_consume_token(REGEXPTERM);
                    string v = term.image.Substring(1, term.image.Length() - 1);
                    q = new RegexpQueryNode(field, v, 0, v.Length());
                    break;
                }

            case NUMBER:
            case TERM:
                {
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case TERM:
                            {
                                term = Jj_consume_token(TERM);
                                break;
                            }

                        case NUMBER:
                            {
                                term = Jj_consume_token(NUMBER);
                                break;
                            }

                        default:
                            jj_la1[25] = jj_gen;
                            Jj_consume_token(-1);
                            throw new ParseException();
                            break;
                    }

                    q = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                    switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
                    {
                        case TILDE:
                            {
                                q = FuzzyOp(field, term, q);
                                break;
                            }

                        default:
                            jj_la1[26] = jj_gen;
                            break;
                    }

                    break;
                }

            case RANGEIN_START:
            case RANGEEX_START:
                {
                    q = TermRangeExpr(field);
                    break;
                }

            case QUOTED:
                {
                    q = QuotedTerm(field);
                    break;
                }

            default:
                jj_la1[27] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case CARAT:
                {
                    q = Boost(q);
                    break;
                }

            default:
                jj_la1[28] = jj_gen;
                break;
        }

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private QueryNode QuotedTerm(ICharSequence field)
    {
        QueryNode q;
        Token term, slop;
        term = Jj_consume_token(QUOTED);
        string image = term.image.Substring(1, term.image.Length() - 1);
        q = new QuotedFieldQueryNode(field, DiscardEscapeChar(image), term.beginColumn + 1, term.endColumn - 1);
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case TILDE:
                {
                    Jj_consume_token(TILDE);
                    slop = Jj_consume_token(NUMBER);
                    q = new SlopQueryNode(q, ParseInt(slop));
                    break;
                }

            default:
                jj_la1[29] = jj_gen;
                break;
        }

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private TermRangeQueryNode TermRangeExpr(ICharSequence field)
    {
        Token left, right;
        bool leftInclusive = false;
        bool rightInclusive = false;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case RANGEIN_START:
                {
                    Jj_consume_token(RANGEIN_START);
                    leftInclusive = true;
                    break;
                }

            case RANGEEX_START:
                {
                    Jj_consume_token(RANGEEX_START);
                    break;
                }

            default:
                jj_la1[30] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case RANGE_GOOP:
                {
                    Jj_consume_token(RANGE_GOOP);
                    break;
                }

            case RANGE_QUOTED:
                {
                    Jj_consume_token(RANGE_QUOTED);
                    break;
                }

            case RANGE_TO:
                {
                    Jj_consume_token(RANGE_TO);
                    break;
                }

            default:
                jj_la1[31] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        left = token;
        Jj_consume_token(RANGE_TO);
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case RANGE_GOOP:
                {
                    Jj_consume_token(RANGE_GOOP);
                    break;
                }

            case RANGE_QUOTED:
                {
                    Jj_consume_token(RANGE_QUOTED);
                    break;
                }

            case RANGE_TO:
                {
                    Jj_consume_token(RANGE_TO);
                    break;
                }

            default:
                jj_la1[32] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        right = token;
        switch ((jj_ntk == -1) ? Jj_ntk_f() : jj_ntk)
        {
            case RANGEIN_END:
                {
                    Jj_consume_token(RANGEIN_END);
                    rightInclusive = true;
                    break;
                }

            case RANGEEX_END:
                {
                    Jj_consume_token(RANGEEX_END);
                    break;
                }

            default:
                jj_la1[33] = jj_gen;
                Jj_consume_token(-1);
                throw new ParseException();
                break;
        }

        if (left.kind == RANGE_QUOTED)
        {
            left.image = left.image.Substring(1, left.image.Length() - 1);
        }

        if (right.kind == RANGE_QUOTED)
        {
            right.image = right.image.Substring(1, right.image.Length() - 1);
        }

        FieldQueryNode qLower = new FieldQueryNode(field, DiscardEscapeChar(left.image), left.beginColumn, left.endColumn);
        FieldQueryNode qUpper = new FieldQueryNode(field, DiscardEscapeChar(right.image), right.beginColumn, right.endColumn);
        {
            if ("" != null)
                return new TermRangeQueryNode(qLower, qUpper, leftInclusive, rightInclusive);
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

    private bool Jj_2_4(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_4());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(3, xla);
        }
    }

    private bool Jj_2_5(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_5());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(4, xla);
        }
    }

    private bool Jj_2_6(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_6());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(5, xla);
        }
    }

    private bool Jj_2_7(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_7());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(6, xla);
        }
    }

    private bool Jj_2_8(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_8());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(7, xla);
        }
    }

    private bool Jj_2_9(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_9());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(8, xla);
        }
    }

    private bool Jj_2_10(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_10());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(9, xla);
        }
    }

    private bool Jj_2_11(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_11());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(10, xla);
        }
    }

    private bool Jj_2_12(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_12());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(11, xla);
        }
    }

    private bool Jj_2_13(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_13());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(12, xla);
        }
    }

    private bool Jj_2_14(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_14());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(13, xla);
        }
    }

    private bool Jj_2_15(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_15());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(14, xla);
        }
    }

    private bool Jj_2_16(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_16());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(15, xla);
        }
    }

    private bool Jj_2_17(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_17());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(16, xla);
        }
    }

    private bool Jj_2_18(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_18());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(17, xla);
        }
    }

    private bool Jj_2_19(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_19());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(18, xla);
        }
    }

    private bool Jj_2_20(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_20());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(19, xla);
        }
    }

    private bool Jj_2_21(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_21());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(20, xla);
        }
    }

    private bool Jj_2_22(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_22());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(21, xla);
        }
    }

    private bool Jj_2_23(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_23());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(22, xla);
        }
    }

    private bool Jj_2_24(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_24());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(23, xla);
        }
    }

    private bool Jj_2_25(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_25());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(24, xla);
        }
    }

    private bool Jj_2_26(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_26());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(25, xla);
        }
    }

    private bool Jj_2_27(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_27());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(26, xla);
        }
    }

    private bool Jj_2_28(int xla)
    {
        jj_la = xla;
        jj_lastpos = jj_scanpos = token;
        try
        {
            return (!Jj_3_28());
        }
        catch (LookaheadSuccess ls)
        {
            return true;
        }
        finally
        {
            Jj_save(27, xla);
        }
    }

    private bool Jj_3R_IntervalUnorderedNoOverlaps_464_3_17()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(UNORDERED_NO_OVERLAPS))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalContainedBy_556_3_25()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(CONTAINED_BY))
            return true;
        return false;
    }

    private bool Jj_3R_FieldRangeExpr_743_3_11()
    {
        if (Jj_3R_FieldName_343_3_9())
            return true;
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_scan_token(17))
        {
            jj_scanpos = xsp;
            if (Jj_scan_token(18))
            {
                jj_scanpos = xsp;
                if (Jj_scan_token(19))
                {
                    jj_scanpos = xsp;
                    if (Jj_scan_token(20))
                        return true;
                }
            }
        }

        return false;
    }

    private bool Jj_3R_IntervalWildcard_646_3_19()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(WILDCARD))
            return true;
        return false;
    }

    private bool Jj_3R_QuotedTerm_833_5_47()
    {
        if (Jj_scan_token(TILDE))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalUnordered_453_3_16()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(UNORDERED))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalNotContaining_545_3_24()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(NOT_CONTAINING))
            return true;
        return false;
    }

    private bool Jj_3R_QuotedTerm_828_3_43()
    {
        if (Jj_scan_token(QUOTED))
            return true;
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_3R_QuotedTerm_833_5_47())
            jj_scanpos = xsp;
        return false;
    }

    private bool Jj_3R_IntervalNonOverlapping_635_3_30()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(NON_OVERLAPPING))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalMaxGaps_441_3_14()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(MAXGAPS))
            return true;
        return false;
    }

    private bool Jj_3_28()
    {
        if (Jj_scan_token(NUMBER))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalContaining_534_3_23()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(CONTAINING))
            return true;
        return false;
    }

    private bool Jj_3R_FieldName_343_3_9()
    {
        if (Jj_scan_token(TERM))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalOverlapping_625_3_29()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(OVERLAPPING))
            return true;
        return false;
    }

    private bool Jj_3R_Term_805_10_41()
    {
        if (Jj_3R_FuzzyOp_716_3_45())
            return true;
        return false;
    }

    private bool Jj_3R_Term_807_8_37()
    {
        if (Jj_3R_QuotedTerm_828_3_43())
            return true;
        return false;
    }

    private bool Jj_3R_FuzzyOp_716_3_45()
    {
        if (Jj_scan_token(TILDE))
            return true;
        return false;
    }

    private bool Jj_3R_Term_809_5_38()
    {
        if (Jj_3R_Boost_699_3_44())
            return true;
        return false;
    }

    private bool Jj_3R_Term_806_8_36()
    {
        if (Jj_3R_TermRangeExpr_854_3_42())
            return true;
        return false;
    }

    private bool Jj_3_2()
    {
        if (Jj_3R_Term_797_3_10())
            return true;
        return false;
    }

    private bool Jj_3R_IntervalMaxWidth_429_3_13()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(MAXWIDTH))
            return true;
        return false;
    }

    private bool Jj_3R_Term_803_8_35()
    {
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_scan_token(25))
        {
            jj_scanpos = xsp;
            if (Jj_scan_token(24))
                return true;
        }

        xsp = jj_scanpos;
        if (Jj_3R_Term_805_10_41())
            jj_scanpos = xsp;
        return false;
    }

    private bool Jj_3R_IntervalAfter_523_3_20()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(AFTER))
            return true;
        return false;
    }

    private bool Jj_3_1()
    {
        if (Jj_3R_FieldName_343_3_9())
            return true;
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_scan_token(15))
        {
            jj_scanpos = xsp;
            if (Jj_scan_token(16))
                return true;
        }

        return false;
    }

    private bool Jj_3_3()
    {
        if (Jj_3R_FieldRangeExpr_743_3_11())
            return true;
        return false;
    }

    private bool Jj_3R_Term_798_8_34()
    {
        if (Jj_scan_token(REGEXPTERM))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalNotWithin_610_3_28()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(NOT_WITHIN))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalBefore_512_3_21()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(BEFORE))
            return true;
        return false;
    }

    private bool Jj_3R_Term_797_3_10()
    {
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_3R_Term_798_8_34())
        {
            jj_scanpos = xsp;
            if (Jj_3R_Term_803_8_35())
            {
                jj_scanpos = xsp;
                if (Jj_3R_Term_806_8_36())
                {
                    jj_scanpos = xsp;
                    if (Jj_3R_Term_807_8_37())
                        return true;
                }
            }
        }

        xsp = jj_scanpos;
        if (Jj_3R_Term_809_5_38())
            jj_scanpos = xsp;
        return false;
    }

    private bool Jj_3R_IntervalAtLeast_417_3_12()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(ATLEAST))
            return true;
        return false;
    }

    private bool Jj_3R_Boost_699_3_44()
    {
        if (Jj_scan_token(CARAT))
            return true;
        return false;
    }

    private bool Jj_3_25()
    {
        if (Jj_3R_IntervalText_684_5_33())
            return true;
        return false;
    }

    private bool Jj_3_24()
    {
        if (Jj_3R_IntervalFuzzyTerm_665_3_32())
            return true;
        return false;
    }

    private bool Jj_3_23()
    {
        if (Jj_3R_IntervalExtend_594_3_31())
            return true;
        return false;
    }

    private bool Jj_3_22()
    {
        if (Jj_3R_IntervalNonOverlapping_635_3_30())
            return true;
        return false;
    }

    private bool Jj_3_21()
    {
        if (Jj_3R_IntervalOverlapping_625_3_29())
            return true;
        return false;
    }

    private bool Jj_3R_IntervalPhrase_500_3_22()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(PHRASE))
            return true;
        return false;
    }

    private bool Jj_3_20()
    {
        if (Jj_3R_IntervalNotWithin_610_3_28())
            return true;
        return false;
    }

    private bool Jj_3R_IntervalExtend_594_3_31()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(EXTEND))
            return true;
        return false;
    }

    private bool Jj_3_19()
    {
        if (Jj_3R_IntervalWithin_578_3_27())
            return true;
        return false;
    }

    private bool Jj_3_18()
    {
        if (Jj_3R_IntervalNotContainedBy_567_3_26())
            return true;
        return false;
    }

    private bool Jj_3R_IntervalText_685_5_40()
    {
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_scan_token(25))
        {
            jj_scanpos = xsp;
            if (Jj_scan_token(24))
                return true;
        }

        return false;
    }

    private bool Jj_3_17()
    {
        if (Jj_3R_IntervalContainedBy_556_3_25())
            return true;
        return false;
    }

    private bool Jj_3R_IntervalText_684_5_39()
    {
        if (Jj_scan_token(QUOTED))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalText_684_5_33()
    {
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_3R_IntervalText_684_5_39())
        {
            jj_scanpos = xsp;
            if (Jj_3R_IntervalText_685_5_40())
                return true;
        }

        return false;
    }

    private bool Jj_3_16()
    {
        if (Jj_3R_IntervalNotContaining_545_3_24())
            return true;
        return false;
    }

    private bool Jj_3_15()
    {
        if (Jj_3R_IntervalContaining_534_3_23())
            return true;
        return false;
    }

    private bool Jj_3_14()
    {
        if (Jj_3R_IntervalPhrase_500_3_22())
            return true;
        return false;
    }

    private bool Jj_3_13()
    {
        if (Jj_3R_IntervalBefore_512_3_21())
            return true;
        return false;
    }

    private bool Jj_3_12()
    {
        if (Jj_3R_IntervalAfter_523_3_20())
            return true;
        return false;
    }

    private bool Jj_3_11()
    {
        if (Jj_3R_IntervalWildcard_646_3_19())
            return true;
        return false;
    }

    private bool Jj_3_10()
    {
        if (Jj_3R_IntervalOr_488_3_18())
            return true;
        return false;
    }

    private bool Jj_3_9()
    {
        if (Jj_3R_IntervalUnorderedNoOverlaps_464_3_17())
            return true;
        return false;
    }

    private bool Jj_3R_IntervalOr_488_3_18()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(FN_OR))
            return true;
        return false;
    }

    private bool Jj_3_8()
    {
        if (Jj_3R_IntervalUnordered_453_3_16())
            return true;
        return false;
    }

    private bool Jj_3_7()
    {
        if (Jj_3R_IntervalOrdered_476_3_15())
            return true;
        return false;
    }

    private bool Jj_3_6()
    {
        if (Jj_3R_IntervalMaxGaps_441_3_14())
            return true;
        return false;
    }

    private bool Jj_3_5()
    {
        if (Jj_3R_IntervalMaxWidth_429_3_13())
            return true;
        return false;
    }

    private bool Jj_3_4()
    {
        if (Jj_3R_IntervalAtLeast_417_3_12())
            return true;
        return false;
    }

    private bool Jj_3_27()
    {
        if (Jj_scan_token(NUMBER))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalWithin_578_3_27()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(WITHIN))
            return true;
        return false;
    }

    private bool Jj_3_26()
    {
        if (Jj_scan_token(NUMBER))
            return true;
        return false;
    }

    private bool Jj_3R_TermRangeExpr_855_6_46()
    {
        if (Jj_scan_token(RANGEIN_START))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalOrdered_476_3_15()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(ORDERED))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalFuzzyTerm_665_3_32()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(FUZZYTERM))
            return true;
        return false;
    }

    private bool Jj_3R_TermRangeExpr_854_3_42()
    {
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_3R_TermRangeExpr_855_6_46())
        {
            jj_scanpos = xsp;
            if (Jj_scan_token(28))
                return true;
        }

        xsp = jj_scanpos;
        if (Jj_scan_token(55))
        {
            jj_scanpos = xsp;
            if (Jj_scan_token(54))
            {
                jj_scanpos = xsp;
                if (Jj_scan_token(51))
                    return true;
            }
        }

        return false;
    }

    private bool Jj_3R_IntervalNotContainedBy_567_3_26()
    {
        if (Jj_scan_token(FN_PREFIX))
            return true;
        if (Jj_scan_token(NOT_CONTAINED_BY))
            return true;
        return false;
    }

    /// <summary>
    /// Generated Token Manager.
    /// </summary>
    public StandardSyntaxParserTokenManager token_source;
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
    private readonly int[] jj_la1 = new int[34];
    private static int[] jj_la1_0;
    private static int[] jj_la1_1;
    static StandardSyntaxParser()
    {
        Jj_la1_init_0();
        Jj_la1_init_1();
    }

    private static void Jj_la1_init_0()
    {
        jj_la1_0 = new int[]
        {
            0x3f803c00,
            0x200,
            0x100,
            0x2400,
            0x3400,
            0x3400,
            0x18000,
            0x23800800,
            0x3f800800,
            0x200000,
            0x0,
            0x3800800,
            0x3800800,
            0x3800800,
            0x3800800,
            0x3800800,
            0x3000000,
            0x3800000,
            0x1000000,
            0x3000000,
            0x3800000,
            0x3000000,
            0x3800000,
            0x1e0000,
            0x3800000,
            0x3000000,
            0x400000,
            0x1f800000,
            0x200000,
            0x400000,
            0x18000000,
            0x0,
            0x0,
            0x0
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
            0x1000000,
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
            0x0,
            0x0,
            0x0,
            0x0,
            0xc80000,
            0xc80000,
            0x300000
        };
    }

    private readonly JJCalls[] jj_2_rtns = new JJCalls[28];
    private bool jj_rescan = false;
    private int jj_gc = 0;
    /// <summary>
    /// Constructor with user supplied CharStream.
    /// </summary>
    public StandardSyntaxParser(CharStream stream)
    {
        token_source = new StandardSyntaxParserTokenManager(stream);
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 34; i++)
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
        for (int i = 0; i < 34; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    /// <summary>
    /// Constructor with generated Token Manager.
    /// </summary>
    public StandardSyntaxParser(StandardSyntaxParserTokenManager tm)
    {
        token_source = tm;
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 34; i++)
            jj_la1[i] = -1;
        for (int i = 0; i < jj_2_rtns.Length; i++)
            jj_2_rtns[i] = new JJCalls();
    }

    /// <summary>
    /// Reinitialise.
    /// </summary>
    public virtual void ReInit(StandardSyntaxParserTokenManager tm)
    {
        token_source = tm;
        token = new Token();
        jj_ntk = -1;
        jj_gen = 0;
        for (int i = 0; i < 34; i++)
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
        bool[] la1tokens = new bool[57];
        if (jj_kind >= 0)
        {
            la1tokens[jj_kind] = true;
            jj_kind = -1;
        }

        for (int i = 0; i < 34; i++)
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

        for (int i = 0; i < 57; i++)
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

    private bool trace_enabled;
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
        for (int i = 0; i < 28; i++)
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
                            case 3:
                                Jj_3_4();
                                break;
                            case 4:
                                Jj_3_5();
                                break;
                            case 5:
                                Jj_3_6();
                                break;
                            case 6:
                                Jj_3_7();
                                break;
                            case 7:
                                Jj_3_8();
                                break;
                            case 8:
                                Jj_3_9();
                                break;
                            case 9:
                                Jj_3_10();
                                break;
                            case 10:
                                Jj_3_11();
                                break;
                            case 11:
                                Jj_3_12();
                                break;
                            case 12:
                                Jj_3_13();
                                break;
                            case 13:
                                Jj_3_14();
                                break;
                            case 14:
                                Jj_3_15();
                                break;
                            case 15:
                                Jj_3_16();
                                break;
                            case 16:
                                Jj_3_17();
                                break;
                            case 17:
                                Jj_3_18();
                                break;
                            case 18:
                                Jj_3_19();
                                break;
                            case 19:
                                Jj_3_20();
                                break;
                            case 20:
                                Jj_3_21();
                                break;
                            case 21:
                                Jj_3_22();
                                break;
                            case 22:
                                Jj_3_23();
                                break;
                            case 23:
                                Jj_3_24();
                                break;
                            case 24:
                                Jj_3_25();
                                break;
                            case 25:
                                Jj_3_26();
                                break;
                            case 26:
                                Jj_3_27();
                                break;
                            case 27:
                                Jj_3_28();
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
