using static Lucene.QueryParsers.Flexible.Standard.Parser.EscapeQuerySyntaxImpl;
using Lucene.QueryParsers.CharStreams;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;
using Lucene.QueryParsers.CharStreams;
using static Lucene.QueryParsers.Flexible.Standard.Parser.EscapeQuerySyntaxImpl;
using static Lucene.QueryParsers.Flexible.Standard.Parser.IStandardSyntaxParserConstants;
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

namespace Lucene.QueryParsers.Flexible.Standard.Parser;

/// <summary>
/// Parser for the standard Lucene syntax
/// </summary>
public class StandardSyntaxParser : ISyntaxParser, IStandardSyntaxParserConstants
{
    public StandardSyntaxParser() : this(new FastCharStream(Reader.NullReader()))
    {
    }

    /// <summary>
    /// Parses a query string, returning a <c>Lucene.QueryParsers.Flexible.Core.Nodes.QueryNode</c>.
    /// </summary>
    /// <param name="query">the query string to be parsed.</param>
    /// <exception cref="FormatException">if the parsing fails</exception>
    public virtual IQueryNode Parse(ICharSequence query, ICharSequence field)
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
            IMessage message = new MessageImpl(QueryParserMessages.InvalidSyntaxCannotParse, query, tme.GetMessage());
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

    public IQueryNode TopLevelQuery(ICharSequence field)
    {
        IQueryNode q;
        q = Query(field);
        JjConsumeToken(0);
        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private IQueryNode Query(ICharSequence field)
    {
        List<IQueryNode> clauses = new List();
        IQueryNode node;
        while (true)
        {
            node = DisjQuery(field);
            clauses.Add(node);
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case Not:
                case FnPrefix:
                case Plus:
                case Minus:
                case Quoted:
                case number:
                case term:
                case Regexpterm:
                case RangeinStart:
                case RangeexStart:
                case Lparen:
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
            IQueryNode first = clauses[0];
            if (first is ModifierQueryNode && ((ModifierQueryNode)(first)).GetModifier() == ModifierQueryNode.Modifier.ModNot)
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

    private IQueryNode DisjQuery(ICharSequence field)
    {
        List<IQueryNode> clauses = new List();
        IQueryNode node;
        node = ConjQuery(field);
        clauses.Add(node);
        while (true)
        {
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case or:
                    {
                        break;
                    }

                default:
                    jj_la1[1] = jj_gen;
                    goto breakLabel2;
            }

            JjConsumeToken(or);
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

    private IQueryNode ConjQuery(ICharSequence field)
    {
        List<IQueryNode> clauses = new List();
        IQueryNode node;
        node = ModClause(field);
        clauses.Add(node);
        while (true)
        {
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case And:
                    {
                        break;
                    }

                default:
                    jj_la1[2] = jj_gen;
                    goto breakLabel3;
            }

            JjConsumeToken(And);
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

    private IQueryNode ModClause(ICharSequence field)
    {
        IQueryNode q;
        ModifierQueryNode.Modifier modifier = ModifierQueryNode.Modifier.ModNone;
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case Not:
            case Plus:
            case Minus:
                {
                    switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                    {
                        case Plus:
                            {
                                JjConsumeToken(Plus);
                                modifier = ModifierQueryNode.Modifier.ModReq;
                                break;
                            }

                        case Not:
                        case Minus:
                            {
                                switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                                {
                                    case Minus:
                                        {
                                            JjConsumeToken(Minus);
                                            break;
                                        }

                                    case Not:
                                        {
                                            JjConsumeToken(Not);
                                            break;
                                        }

                                    default:
                                        jj_la1[3] = jj_gen;
                                        JjConsumeToken(-1);
                                        throw new ParseException();
                                        break;
                                }

                                modifier = ModifierQueryNode.Modifier.ModNot;
                                break;
                            }

                        default:
                            jj_la1[4] = jj_gen;
                            JjConsumeToken(-1);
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
        if (modifier != ModifierQueryNode.Modifier.ModNone)
        {
            q = new ModifierQueryNode(q, modifier);
        }

        {
            if ("" != null)
                return q;
        }

        throw new Exception("Missing return statement in function");
    }

    private IQueryNode Clause(ICharSequence field)
    {
        IQueryNode q;
        if (Jj_2_3(2))
        {
            q = FieldRangeExpr(field);
        }
        else
        {
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case FnPrefix:
                case Quoted:
                case number:
                case term:
                case Regexpterm:
                case RangeinStart:
                case RangeexStart:
                case Lparen:
                    {
                        if (Jj_2_1(2))
                        {
                            field = FieldName();
                            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                            {
                                case OpColon:
                                    {
                                        JjConsumeToken(OpColon);
                                        break;
                                    }

                                case OpEqual:
                                    {
                                        JjConsumeToken(OpEqual);
                                        break;
                                    }

                                default:
                                    jj_la1[6] = jj_gen;
                                    JjConsumeToken(-1);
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
                            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                            {
                                case Lparen:
                                    {
                                        q = GroupingExpr(field);
                                        break;
                                    }

                                case FnPrefix:
                                case Quoted:
                                case number:
                                case term:
                                    {
                                        q = IntervalExpr(field);
                                        break;
                                    }

                                default:
                                    jj_la1[7] = jj_gen;
                                    JjConsumeToken(-1);
                                    throw new ParseException();
                                    break;
                            }
                        }

                        break;
                    }

                default:
                    jj_la1[8] = jj_gen;
                    JjConsumeToken(-1);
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
        name = JjConsumeToken(term);
        {
            if ("" != null)
                return DiscardEscapeChar(name.image);
        }

        throw new Exception("Missing return statement in function");
    }

    private IQueryNode GroupingExpr(ICharSequence field)
    {
        IQueryNode q;
        Token boost, minShouldMatch = null;
        JjConsumeToken(Lparen);
        q = Query(field);
        JjConsumeToken(Rparen);
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case Carat:
                {
                    q = Boost(q);
                    break;
                }

            default:
                jj_la1[9] = jj_gen;
                break;
        }

        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case 56:
                {
                    JjConsumeToken(56);
                    minShouldMatch = JjConsumeToken(number);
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
            JjConsumeToken(-1);
            throw new ParseException();
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalAtLeast()
    {
        IntervalFunction source;
        List<IntervalFunction> sources = new List<IntervalFunction>();
        Token minShouldMatch;
        JjConsumeToken(FnPrefix);
        JjConsumeToken(Atleast);
        JjConsumeToken(Lparen);
        minShouldMatch = JjConsumeToken(number);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case FnPrefix:
                case Quoted:
                case number:
                case term:
                    {
                        break;
                    }

                default:
                    jj_la1[11] = jj_gen;
                    goto breakLabel4;
            }
        }

    breakLabel4:;

        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(Maxwidth);
        JjConsumeToken(Lparen);
        maxWidth = JjConsumeToken(number);
        source = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(Maxgaps);
        JjConsumeToken(Lparen);
        maxGaps = JjConsumeToken(number);
        source = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(unordered);
        JjConsumeToken(Lparen);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case FnPrefix:
                case Quoted:
                case number:
                case term:
                    {
                        break;
                    }

                default:
                    jj_la1[12] = jj_gen;
                    goto breakLabel5;
            }
        }

    breakLabel5:;

        JjConsumeToken(Rparen);
        {
            if ("" != null)
                return new Unordered(sources);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalUnorderedNoOverlaps()
    {
        IntervalFunction a, b;
        JjConsumeToken(FnPrefix);
        JjConsumeToken(unorderedNoOverlaps);
        JjConsumeToken(Lparen);
        a = IntervalFun();
        b = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(ordered);
        JjConsumeToken(Lparen);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case FnPrefix:
                case Quoted:
                case number:
                case term:
                    {
                        break;
                    }

                default:
                    jj_la1[13] = jj_gen;
                    goto breakLabel6;
            }
        }

    breakLabel6:;

        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(FnOr);
        JjConsumeToken(Lparen);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case FnPrefix:
                case Quoted:
                case number:
                case term:
                    {
                        break;
                    }

                default:
                    jj_la1[14] = jj_gen;
                    goto breakLabel7;
            }
        }

    breakLabel7:;

        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(phrase);
        JjConsumeToken(Lparen);
        while (true)
        {
            source = IntervalFun();
            sources.Add(source);
            switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
            {
                case FnPrefix:
                case Quoted:
                case number:
                case term:
                    {
                        break;
                    }

                default:
                    jj_la1[15] = jj_gen;
                    goto breakLabel8;
            }
        }

    breakLabel8:;

        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(before);
        JjConsumeToken(Lparen);
        source = IntervalFun();
        reference = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(after);
        JjConsumeToken(Lparen);
        source = IntervalFun();
        reference = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(containing);
        JjConsumeToken(Lparen);
        big = IntervalFun();
        small = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(notContaining);
        JjConsumeToken(Lparen);
        minuend = IntervalFun();
        subtrahend = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(containedBy);
        JjConsumeToken(Lparen);
        small = IntervalFun();
        big = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(notContainedBy);
        JjConsumeToken(Lparen);
        small = IntervalFun();
        big = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(within);
        JjConsumeToken(Lparen);
        source = IntervalFun();
        positions = JjConsumeToken(number);
        reference = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(extend);
        JjConsumeToken(Lparen);
        source = IntervalFun();
        before = JjConsumeToken(number);
        after = JjConsumeToken(number);
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(notWithin);
        JjConsumeToken(Lparen);
        minuend = IntervalFun();
        positions = JjConsumeToken(number);
        subtrahend = IntervalFun();
        JjConsumeToken(Rparen);
        {
            if ("" != null)
                return new NotWithin(minuend, ParseInt(positions), subtrahend);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalOverlapping()
    {
        IntervalFunction source, reference;
        JjConsumeToken(FnPrefix);
        JjConsumeToken(overlapping);
        JjConsumeToken(Lparen);
        source = IntervalFun();
        reference = IntervalFun();
        JjConsumeToken(Rparen);
        {
            if ("" != null)
                return new Overlapping(source, reference);
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalNonOverlapping()
    {
        IntervalFunction minuend, subtrahend;
        JjConsumeToken(FnPrefix);
        JjConsumeToken(nonOverlapping);
        JjConsumeToken(Lparen);
        minuend = IntervalFun();
        subtrahend = IntervalFun();
        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(IStandardSyntaxParserConstants.wildcard);
        JjConsumeToken(Lparen);
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case number:
            case term:
                {
                    switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                    {
                        case term:
                            {
                                JjConsumeToken(term);
                                break;
                            }

                        case number:
                            {
                                JjConsumeToken(number);
                                break;
                            }

                        default:
                            jj_la1[16] = jj_gen;
                            JjConsumeToken(-1);
                            throw new ParseException();
                            break;
                    }

                    wildcard = token.image;
                    break;
                }

            case Quoted:
                {
                    JjConsumeToken(Quoted);
                    wildcard = token.image.Substring(1, token.image.Length() - 1);
                    break;
                }

            default:
                jj_la1[17] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case number:
                {
                    maxExpansions = JjConsumeToken(number);
                    break;
                }

            default:
                jj_la1[18] = jj_gen;
                break;
        }

        JjConsumeToken(Rparen);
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
        JjConsumeToken(FnPrefix);
        JjConsumeToken(Fuzzyterm);
        JjConsumeToken(Lparen);
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case number:
            case IStandardSyntaxParserConstants.term:
                {
                    switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                    {
                        case IStandardSyntaxParserConstants.term:
                            {
                                JjConsumeToken(IStandardSyntaxParserConstants.term);
                                break;
                            }

                        case number:
                            {
                                JjConsumeToken(number);
                                break;
                            }

                        default:
                            jj_la1[19] = jj_gen;
                            JjConsumeToken(-1);
                            throw new ParseException();
                            break;
                    }

                    term = token.image;
                    break;
                }

            case Quoted:
                {
                    JjConsumeToken(Quoted);
                    term = token.image.Substring(1, token.image.Length() - 1);
                    break;
                }

            default:
                jj_la1[20] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        if (Jj_2_26(2))
        {
            maxEdits = JjConsumeToken(number);
        }
        else
        {
        }

        if (Jj_2_27(2))
        {
            maxExpansions = JjConsumeToken(number);
        }
        else
        {
        }

        JjConsumeToken(Rparen);
        {
            if ("" != null)
                return new FuzzyTerm(term, maxEdits == null ? null : ParseInt(maxEdits), maxExpansions == null ? null : ParseInt(maxExpansions));
        }

        throw new Exception("Missing return statement in function");
    }

    private IntervalFunction IntervalText()
    {
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case Quoted:
                {
                    JjConsumeToken(Quoted);
                    {
                        if ("" != null)
                            return new AnalyzedText(token.image.Substring(1, token.image.Length() - 1));
                    }

                    break;
                }

            case number:
            case term:
                {
                    switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                    {
                        case term:
                            {
                                JjConsumeToken(term);
                                break;
                            }

                        case number:
                            {
                                JjConsumeToken(number);
                                break;
                            }

                        default:
                            jj_la1[21] = jj_gen;
                            JjConsumeToken(-1);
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
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        throw new Exception("Missing return statement in function");
    }

    private IQueryNode Boost(IQueryNode node)
    {
        Token boost;
        JjConsumeToken(Carat);
        boost = JjConsumeToken(number);
        {
            if ("" != null)
                return node == null ? node : new BoostQueryNode(node, ParseFloat(boost));
        }

        throw new Exception("Missing return statement in function");
    }

    private IQueryNode FuzzyOp(ICharSequence field, Token term, IQueryNode node)
    {
        Token similarity = null;
        JjConsumeToken(Tilde);
        if (Jj_2_28(2))
        {
            similarity = JjConsumeToken(number);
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
                        throw new ParseException(new MessageImpl(QueryParserMessages.InvalidSyntaxFuzzyLimits));
                }
            }
            else if (fms >= 1.0F && fms != (int)(fms))
            {
                {
                    if (true)
                        throw new ParseException(new MessageImpl(QueryParserMessages.InvalidSyntaxFuzzyEdits));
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
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case OpLessthan:
                {
                    JjConsumeToken(OpLessthan);
                    break;
                }

            case OpLessthaneq:
                {
                    JjConsumeToken(OpLessthaneq);
                    break;
                }

            case OpMorethan:
                {
                    JjConsumeToken(OpMorethan);
                    break;
                }

            case OpMorethaneq:
                {
                    JjConsumeToken(OpMorethaneq);
                    break;
                }

            default:
                jj_la1[23] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        @operator = token;
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case IStandardSyntaxParserConstants.term:
                {
                    JjConsumeToken(IStandardSyntaxParserConstants.term);
                    break;
                }

            case Quoted:
                {
                    JjConsumeToken(Quoted);
                    break;
                }

            case number:
                {
                    JjConsumeToken(number);
                    break;
                }

            default:
                jj_la1[24] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        term = token;
        if (term.kind == Quoted)
        {
            term.image = term.image.Substring(1, term.image.Length() - 1);
        }

        switch (@operator.kind)
        {
            case OpLessthan:
                lowerInclusive = true;
                upperInclusive = false;
                qLower = new FieldQueryNode(field, "*", term.beginColumn, term.endColumn);
                qUpper = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                break;
            case OpLessthaneq:
                lowerInclusive = true;
                upperInclusive = true;
                qLower = new FieldQueryNode(field, "*", term.beginColumn, term.endColumn);
                qUpper = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                break;
            case OpMorethan:
                lowerInclusive = false;
                upperInclusive = true;
                qLower = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                qUpper = new FieldQueryNode(field, "*", term.beginColumn, term.endColumn);
                break;
            case OpMorethaneq:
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

    private IQueryNode Term(ICharSequence field)
    {
        IQueryNode q;
        Token term, fuzzySlop = null;
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case Regexpterm:
                {
                    term = JjConsumeToken(Regexpterm);
                    string v = term.image.Substring(1, term.image.Length() - 1);
                    q = new RegexpQueryNode(field, v, 0, v.Length());
                    break;
                }

            case number:
            case IStandardSyntaxParserConstants.term:
                {
                    switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                    {
                        case IStandardSyntaxParserConstants.term:
                            {
                                term = JjConsumeToken(IStandardSyntaxParserConstants.term);
                                break;
                            }

                        case number:
                            {
                                term = JjConsumeToken(number);
                                break;
                            }

                        default:
                            jj_la1[25] = jj_gen;
                            JjConsumeToken(-1);
                            throw new ParseException();
                            break;
                    }

                    q = new FieldQueryNode(field, DiscardEscapeChar(term.image), term.beginColumn, term.endColumn);
                    switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
                    {
                        case Tilde:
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

            case RangeinStart:
            case RangeexStart:
                {
                    q = TermRangeExpr(field);
                    break;
                }

            case Quoted:
                {
                    q = QuotedTerm(field);
                    break;
                }

            default:
                jj_la1[27] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case Carat:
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

    private IQueryNode QuotedTerm(ICharSequence field)
    {
        IQueryNode q;
        Token term, slop;
        term = JjConsumeToken(Quoted);
        string image = term.image.Substring(1, term.image.Length() - 1);
        q = new QuotedFieldQueryNode(field, DiscardEscapeChar(image), term.beginColumn + 1, term.endColumn - 1);
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case Tilde:
                {
                    JjConsumeToken(Tilde);
                    slop = JjConsumeToken(number);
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
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case RangeinStart:
                {
                    JjConsumeToken(RangeinStart);
                    leftInclusive = true;
                    break;
                }

            case RangeexStart:
                {
                    JjConsumeToken(RangeexStart);
                    break;
                }

            default:
                jj_la1[30] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case RangeGoop:
                {
                    JjConsumeToken(RangeGoop);
                    break;
                }

            case RangeQuoted:
                {
                    JjConsumeToken(RangeQuoted);
                    break;
                }

            case RangeTo:
                {
                    JjConsumeToken(RangeTo);
                    break;
                }

            default:
                jj_la1[31] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        left = token;
        JjConsumeToken(RangeTo);
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case RangeGoop:
                {
                    JjConsumeToken(RangeGoop);
                    break;
                }

            case RangeQuoted:
                {
                    JjConsumeToken(RangeQuoted);
                    break;
                }

            case RangeTo:
                {
                    JjConsumeToken(RangeTo);
                    break;
                }

            default:
                jj_la1[32] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        right = token;
        switch ((jj_ntk == -1) ? JjNtkF() : jj_ntk)
        {
            case RangeinEnd:
                {
                    JjConsumeToken(RangeinEnd);
                    rightInclusive = true;
                    break;
                }

            case RangeexEnd:
                {
                    JjConsumeToken(RangeexEnd);
                    break;
                }

            default:
                jj_la1[33] = jj_gen;
                JjConsumeToken(-1);
                throw new ParseException();
                break;
        }

        if (left.kind == RangeQuoted)
        {
            left.image = left.image.Substring(1, left.image.Length() - 1);
        }

        if (right.kind == RangeQuoted)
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
            JjSave(0, xla);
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
            JjSave(1, xla);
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
            JjSave(2, xla);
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
            JjSave(3, xla);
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
            JjSave(4, xla);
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
            JjSave(5, xla);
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
            JjSave(6, xla);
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
            JjSave(7, xla);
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
            JjSave(8, xla);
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
            JjSave(9, xla);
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
            JjSave(10, xla);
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
            JjSave(11, xla);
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
            JjSave(12, xla);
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
            JjSave(13, xla);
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
            JjSave(14, xla);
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
            JjSave(15, xla);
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
            JjSave(16, xla);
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
            JjSave(17, xla);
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
            JjSave(18, xla);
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
            JjSave(19, xla);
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
            JjSave(20, xla);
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
            JjSave(21, xla);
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
            JjSave(22, xla);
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
            JjSave(23, xla);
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
            JjSave(24, xla);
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
            JjSave(25, xla);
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
            JjSave(26, xla);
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
            JjSave(27, xla);
        }
    }

    private bool Jj_3R_IntervalUnorderedNoOverlaps_464_3_17()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(unorderedNoOverlaps))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalContainedBy_556_3_25()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(containedBy))
            return true;
        return false;
    }

    private bool Jj_3R_FieldRangeExpr_743_3_11()
    {
        if (Jj_3R_FieldName_343_3_9())
            return true;
        Token xsp;
        xsp = jj_scanpos;
        if (JjScanToken(17))
        {
            jj_scanpos = xsp;
            if (JjScanToken(18))
            {
                jj_scanpos = xsp;
                if (JjScanToken(19))
                {
                    jj_scanpos = xsp;
                    if (JjScanToken(20))
                        return true;
                }
            }
        }

        return false;
    }

    private bool Jj_3R_IntervalWildcard_646_3_19()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(wildcard))
            return true;
        return false;
    }

    private bool Jj_3R_QuotedTerm_833_5_47()
    {
        if (JjScanToken(Tilde))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalUnordered_453_3_16()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(unordered))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalNotContaining_545_3_24()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(notContaining))
            return true;
        return false;
    }

    private bool Jj_3R_QuotedTerm_828_3_43()
    {
        if (JjScanToken(Quoted))
            return true;
        Token xsp;
        xsp = jj_scanpos;
        if (Jj_3R_QuotedTerm_833_5_47())
            jj_scanpos = xsp;
        return false;
    }

    private bool Jj_3R_IntervalNonOverlapping_635_3_30()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(nonOverlapping))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalMaxGaps_441_3_14()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(Maxgaps))
            return true;
        return false;
    }

    private bool Jj_3_28()
    {
        if (JjScanToken(number))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalContaining_534_3_23()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(containing))
            return true;
        return false;
    }

    private bool Jj_3R_FieldName_343_3_9()
    {
        if (JjScanToken(term))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalOverlapping_625_3_29()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(overlapping))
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
        if (JjScanToken(Tilde))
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
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(Maxwidth))
            return true;
        return false;
    }

    private bool Jj_3R_Term_803_8_35()
    {
        Token xsp;
        xsp = jj_scanpos;
        if (JjScanToken(25))
        {
            jj_scanpos = xsp;
            if (JjScanToken(24))
                return true;
        }

        xsp = jj_scanpos;
        if (Jj_3R_Term_805_10_41())
            jj_scanpos = xsp;
        return false;
    }

    private bool Jj_3R_IntervalAfter_523_3_20()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(after))
            return true;
        return false;
    }

    private bool Jj_3_1()
    {
        if (Jj_3R_FieldName_343_3_9())
            return true;
        Token xsp;
        xsp = jj_scanpos;
        if (JjScanToken(15))
        {
            jj_scanpos = xsp;
            if (JjScanToken(16))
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
        if (JjScanToken(Regexpterm))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalNotWithin_610_3_28()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(notWithin))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalBefore_512_3_21()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(before))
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
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(Atleast))
            return true;
        return false;
    }

    private bool Jj_3R_Boost_699_3_44()
    {
        if (JjScanToken(Carat))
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
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(phrase))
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
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(extend))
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
        if (JjScanToken(25))
        {
            jj_scanpos = xsp;
            if (JjScanToken(24))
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
        if (JjScanToken(Quoted))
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
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(FnOr))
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
        if (JjScanToken(number))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalWithin_578_3_27()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(within))
            return true;
        return false;
    }

    private bool Jj_3_26()
    {
        if (JjScanToken(number))
            return true;
        return false;
    }

    private bool Jj_3R_TermRangeExpr_855_6_46()
    {
        if (JjScanToken(RangeinStart))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalOrdered_476_3_15()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(ordered))
            return true;
        return false;
    }

    private bool Jj_3R_IntervalFuzzyTerm_665_3_32()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(Fuzzyterm))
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
            if (JjScanToken(28))
                return true;
        }

        xsp = jj_scanpos;
        if (JjScanToken(55))
        {
            jj_scanpos = xsp;
            if (JjScanToken(54))
            {
                jj_scanpos = xsp;
                if (JjScanToken(51))
                    return true;
            }
        }

        return false;
    }

    private bool Jj_3R_IntervalNotContainedBy_567_3_26()
    {
        if (JjScanToken(FnPrefix))
            return true;
        if (JjScanToken(notContainedBy))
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
    public StandardSyntaxParser(ICharStream stream)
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
    public virtual void ReInit(ICharStream stream)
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

    private Token JjConsumeToken(int kind)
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
    private bool JjScanToken(int kind)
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
                JjAddErrorToken(kind, i);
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

    private int JjNtkF()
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
    private void JjAddErrorToken(int kind, int pos)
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
        JjRescanToken();
        JjAddErrorToken(0, 0);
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
    public bool TraceEnabled()
    {
        return trace_enabled;
    }

    /// <summary>
    /// Enable tracing.
    /// </summary>
    public void EnableTracing()
    {
    }

    /// <summary>
    /// Disable tracing.
    /// </summary>
    public void DisableTracing()
    {
    }

    private void JjRescanToken()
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

    private void JjSave(int index, int xla)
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
