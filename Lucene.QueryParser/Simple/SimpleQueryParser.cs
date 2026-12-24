using System.Globalization;
using Lucene.Analysis;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.QueryParsers.Simple;

/// <summary>
/// <para>
/// SimpleQueryParser is used to parse human readable query syntax.
/// </para>
/// <para>
/// The main idea behind this parser is that a person should be able to type whatever they want to
/// represent a query, and this parser will do its best to interpret what to search for no matter how
/// poorly composed the request may be. Tokens are considered to be any of a term, phrase, or
/// subquery for the operations described below. Whitespace including ' ' '\n' '\r' and '\t' and
/// certain operators may be used to delimit tokens ( ) + | " .
/// </para>
/// <para>
/// Any errors in query syntax will be ignored and the parser will attempt to decipher what it
/// can; however, this may mean odd or unexpected results.
/// </para>
/// <para>
/// <b>Query Operators</b>
/// </para>
/// <list type="bullet">
/// <item><description>'<c>+</c>' specifies <c>AND</c> operation: <c>token1+token2</c></description></item>
/// <item><description>'<c>|</c>' specifies <c>OR</c> operation: <c>token1|token2</c></description></item>
/// <item><description>'<c>-</c>' negates a single token: <c>-token0</c></description></item>
/// <item><description>'<c>"</c>' creates phrases of terms: <c>"term1 term2 ..."</c></description></item>
/// <item><description>'<c>*</c>' at the end of terms specifies prefix query: <c>term*</c></description></item>
/// <item><description>'<c>~</c>N' at the end of terms specifies fuzzy query: <c>term~1</c></description></item>
/// <item><description>'<c>~</c>N' at the end of phrases specifies near query: <c>"term1 term2"~5</c></description></item>
/// <item><description>'<c>(</c>' and '<c>)</c>' specifies precedence: <c>token1 + (token2 | token3)</c></description></item>
/// </list>
/// <para>
/// The default operator is <c>OR</c> if no other operator is
/// specified. For example, the following will <c>OR</c> <c>token1</c> and <c>token2</c> together:
/// <c>token1 token2</c>
/// </para>
/// <para>
/// Normal operator precedence will be simple order from right to left. For example, the following
/// will evaluate <c>token1 OR token2</c> first, then <c>AND</c> with <c>token3</c>:
///
/// &lt;blockquote&gt;
/// token1 | token2 + token3
/// &lt;/blockquote&gt;
///
/// <b>Escaping</b>
/// </para>
/// <para>
/// An individual term may contain any possible character with certain characters requiring
/// escaping using a '<c>\</c>'. The following characters will need to be escaped in terms and
/// phrases: <c>+ | " ( ) ' \</c>
/// </para>
/// <para>
/// The '<c>-</c>' operator is a special case. On individual terms (not phrases) the first
/// character of a term that is <c>-</c> must be escaped; however, any '<c>-</c>' characters beyond
/// the first character do not need to be escaped. For example:
/// </para>
/// <list type="bullet">
/// <item><description><c>-term1</c> -- Specifies <c>NOT</c> operation against <c>term1</c></description></item>
/// <item><description><c>\-term1</c> -- Searches for the term <c>-term1</c>.</description></item>
/// <item><description><c>term-1</c> -- Searches for the term <c>term-1</c>.</description></item>
/// <item><description><c>term\-1</c> -- Searches for the term <c>term-1</c>.</description></item>
/// </list>
/// <para>
/// The '<c>*</c>' operator is a special case. On individual terms (not phrases) the last
/// character of a term that is '<c>*</c>' must be escaped; however, any '<c>*</c>' characters
/// before the last character do not need to be escaped:
/// </para>
/// <list type="bullet">
/// <item><description><c>term1*</c> -- Searches for the prefix <c>term1</c></description></item>
/// <item><description><c>term1\*</c> -- Searches for the term <c>term1*</c></description></item>
/// <item><description><c>term*1</c> -- Searches for the term <c>term*1</c></description></item>
/// <item><description><c>term\*1</c> -- Searches for the term <c>term*1</c></description></item>
/// </list>
/// <para>
/// Note that above examples consider the terms before text processing.
/// </para>
/// </summary>
public class SimpleQueryParser : QueryBuilder
{
    /// <summary>
    /// Map of fields to query against with their weights
    /// </summary>
    protected readonly IDictionary<string, float> weights;
    /// <summary>
    /// flags to the parser (to turn features on/off)
    /// </summary>
    protected readonly int flags;
    /// <summary>
    /// Enables <c>AND</c> operator (+)
    /// </summary>
    public static readonly int AND_OPERATOR = 1 << 0;
    /// <summary>
    /// Enables <c>NOT</c> operator (-)
    /// </summary>
    public static readonly int NOT_OPERATOR = 1 << 1;
    /// <summary>
    /// Enables <c>OR</c> operator (|)
    /// </summary>
    public static readonly int OR_OPERATOR = 1 << 2;
    /// <summary>
    /// Enables <c>PREFIX</c> operator (*)
    /// </summary>
    public static readonly int PREFIX_OPERATOR = 1 << 3;
    /// <summary>
    /// Enables <c>PHRASE</c> operator (")
    /// </summary>
    public static readonly int PHRASE_OPERATOR = 1 << 4;
    /// <summary>
    /// Enables <c>PRECEDENCE</c> operators: <c>(</c> and <c>)</c>
    /// </summary>
    public static readonly int PRECEDENCE_OPERATORS = 1 << 5;
    /// <summary>
    /// Enables <c>ESCAPE</c> operator (\)
    /// </summary>
    public static readonly int ESCAPE_OPERATOR = 1 << 6;
    /// <summary>
    /// Enables <c>WHITESPACE</c> operators: ' ' '\n' '\r' '\t'
    /// </summary>
    public static readonly int WHITESPACE_OPERATOR = 1 << 7;
    /// <summary>
    /// Enables <c>FUZZY</c> operators: (~) on single terms
    /// </summary>
    public static readonly int FUZZY_OPERATOR = 1 << 8;
    /// <summary>
    /// Enables <c>NEAR</c> operators: (~) on phrases
    /// </summary>
    public static readonly int NEAR_OPERATOR = 1 << 9;
    private BooleanClause.Occur defaultOperator = BooleanClause.Occur.SHOULD;
    /// <summary>
    /// Creates a new parser searching over a single field.
    /// </summary>
    public SimpleQueryParser(Analyzer analyzer, string field) : this(analyzer, Collections.SingletonMap(field, 1.0F))
    {
    }

    /// <summary>
    /// Creates a new parser searching over multiple fields with different weights.
    /// </summary>
    public SimpleQueryParser(Analyzer analyzer, IDictionary<string, float> weights) : this(analyzer, weights, -1)
    {
    }

    /// <summary>
    /// Creates a new parser with custom flags used to enable/disable certain features.
    /// </summary>
    public SimpleQueryParser(Analyzer analyzer, IDictionary<string, float> weights, int flags) : base(analyzer)
    {
        this.weights = weights;
        this.flags = flags;
    }

    /// <summary>
    /// Parses the query text and returns parsed query
    /// </summary>
    public virtual Query Parse(string queryText)
    {
        if ("*".Equals(queryText.Trim()))
        {
            return MatchAllDocsQuery.INSTANCE;
        }

        char[] data = queryText.ToCharArray();
        char[] buffer = new char[data.Length];
        State state = new State(data, buffer, 0, data.Length);
        ParseSubQuery(state);
        if (state.top == null)
        {
            return new MatchNoDocsQuery("empty string passed to query parser");
        }
        else
        {
            return state.top;
        }
    }

    private void ParseSubQuery(State state)
    {
        while (state.index < state.length)
        {
            if (state.data[state.index] == '(' && (flags & PRECEDENCE_OPERATORS) != 0)
            {
                // the beginning of a subquery has been found
                ConsumeSubQuery(state);
            }
            else if (state.data[state.index] == ')' && (flags & PRECEDENCE_OPERATORS) != 0)
            {
                // this is an extraneous character so it is ignored
                ++state.index;
            }
            else if (state.data[state.index] == '"' && (flags & PHRASE_OPERATOR) != 0)
            {
                // the beginning of a phrase has been found
                ConsumePhrase(state);
            }
            else if (state.data[state.index] == '+' && (flags & AND_OPERATOR) != 0)
            {
                // an and operation has been explicitly set
                // if an operation has already been set this one is ignored
                // if a term (or phrase or subquery) has not been found yet the
                // operation is also ignored since there is no previous
                // term (or phrase or subquery) to and with
                if (state.currentOperation == null && state.top != null)
                {
                    state.currentOperation = BooleanClause.Occur.MUST;
                }

                ++state.index;
            }
            else if (state.data[state.index] == '|' && (flags & OR_OPERATOR) != 0)
            {
                // an or operation has been explicitly set
                // if an operation has already been set this one is ignored
                // if a term (or phrase or subquery) has not been found yet the
                // operation is also ignored since there is no previous
                // term (or phrase or subquery) to or with
                if (state.currentOperation == null && state.top != null)
                {
                    state.currentOperation = BooleanClause.Occur.SHOULD;
                }

                ++state.index;
            }
            else if (state.data[state.index] == '-' && (flags & NOT_OPERATOR) != 0)
            {
                // a not operator has been found, so increase the not count
                // two not operators in a row negate each other
                ++state.not;
                ++state.index;
                // continue so the not operator is not reset
                // before the next character is determined
                continue;
            }
            else if ((state.data[state.index] == ' ' || state.data[state.index] == '\t' || state.data[state.index] == '\n' || state.data[state.index] == '\r') && (flags & WHITESPACE_OPERATOR) != 0)
            {
                // ignore any whitespace found as it may have already been
                // used a delimiter across a term (or phrase or subquery)
                // or is simply extraneous
                ++state.index;
            }
            else
            {
                // the beginning of a token has been found
                ConsumeToken(state);
            }

            // reset the not operator as even whitespace is not allowed when
            // specifying the not operation for a term (or phrase or subquery)
            state.not = 0;
        }
    }

    private void ConsumeSubQuery(State state)
    {
        if (Asserts.Enabled && !((flags & PRECEDENCE_OPERATORS) != 0))
            throw new InvalidOperationException("(flags&PRECEDENCE_OPERATORS)!=0");
        int start = ++state.index;
        int precedence = 1;
        bool escaped = false;
        while (state.index < state.length)
        {
            if (!escaped)
            {
                if (state.data[state.index] == '\\' && (flags & ESCAPE_OPERATOR) != 0)
                {
                    // an escape character has been found so
                    // whatever character is next will become
                    // part of the subquery unless the escape
                    // character is the last one in the data
                    escaped = true;
                    ++state.index;
                    continue;
                }
                else if (state.data[state.index] == '(')
                {
                    // increase the precedence as there is a
                    // subquery in the current subquery
                    ++precedence;
                }
                else if (state.data[state.index] == ')')
                {
                    --precedence;
                    if (precedence == 0)
                    {
                        // this should be the end of the subquery
                        // all characters found will used for
                        // creating the subquery
                        break;
                    }
                }
            }

            escaped = false;
            ++state.index;
        }

        if (state.index == state.length)
        {
            // a closing parenthesis was never found so the opening
            // parenthesis is considered extraneous and will be ignored
            state.index = start;
        }
        else if (state.index == start)
        {
            // a closing parenthesis was found immediately after the opening
            // parenthesis so the current operation is reset since it would
            // have been applied to this subquery
            state.currentOperation = null;
            ++state.index;
        }
        else
        {
            // a complete subquery has been found and is recursively parsed by
            // starting over with a new state object
            State subState = new State(state.data, state.buffer, start, state.index);
            ParseSubQuery(subState);
            BuildQueryTree(state, subState.top);
            ++state.index;
        }
    }

    private void ConsumePhrase(State state)
    {
        if (Asserts.Enabled && !((flags & PHRASE_OPERATOR) != 0))
            throw new InvalidOperationException("(flags&PHRASE_OPERATOR)!=0");
        int start = ++state.index;
        int copied = 0;
        bool escaped = false;
        bool hasSlop = false;
        while (state.index < state.length)
        {
            if (!escaped)
            {
                if (state.data[state.index] == '\\' && (flags & ESCAPE_OPERATOR) != 0)
                {
                    // an escape character has been found so
                    // whatever character is next will become
                    // part of the phrase unless the escape
                    // character is the last one in the data
                    escaped = true;
                    ++state.index;
                    continue;
                }
                else if (state.data[state.index] == '"')
                {
                    // if there are still characters after the closing ", check for a
                    // tilde
                    if (state.length > (state.index + 1) && state.data[state.index + 1] == '~' && (flags & NEAR_OPERATOR) != 0)
                    {
                        state.index++;
                        // check for characters after the tilde
                        if (state.length > (state.index + 1))
                        {
                            hasSlop = true;
                        }

                        break;
                    }
                    else
                    {
                        // this should be the end of the phrase
                        // all characters found will used for
                        // creating the phrase query
                        break;
                    }
                }
            }

            escaped = false;
            state.buffer[copied++] = state.data[state.index++];
        }

        if (state.index == state.length)
        {
            // a closing double quote was never found so the opening
            // double quote is considered extraneous and will be ignored
            state.index = start;
        }
        else if (state.index == start)
        {
            // a closing double quote was found immediately after the opening
            // double quote so the current operation is reset since it would
            // have been applied to this phrase
            state.currentOperation = null;
            ++state.index;
        }
        else
        {
            // a complete phrase has been found and is parsed through
            // through the analyzer from the given field
            string phrase = new string(state.buffer, 0, copied);
            Query branch;
            if (hasSlop)
            {
                branch = NewPhraseQuery(phrase, ParseFuzziness(state));
            }
            else
            {
                branch = NewPhraseQuery(phrase, 0);
            }

            BuildQueryTree(state, branch);
            ++state.index;
        }
    }

    private void ConsumeToken(State state)
    {
        int copied = 0;
        bool escaped = false;
        bool prefix = false;
        bool fuzzy = false;
        while (state.index < state.length)
        {
            if (!escaped)
            {
                if (state.data[state.index] == '\\' && (flags & ESCAPE_OPERATOR) != 0)
                {
                    // an escape character has been found so
                    // whatever character is next will become
                    // part of the term unless the escape
                    // character is the last one in the data
                    escaped = true;
                    prefix = false;
                    ++state.index;
                    continue;
                }
                else if (TokenFinished(state))
                {
                    // this should be the end of the term
                    // all characters found will used for
                    // creating the term query
                    break;
                }
                else if (copied > 0 && state.data[state.index] == '~' && (flags & FUZZY_OPERATOR) != 0)
                {
                    fuzzy = true;
                    break;
                }

                // wildcard tracks whether or not the last character
                // was a '*' operator that hasn't been escaped
                // there must be at least one valid character before
                // searching for a prefixed set of terms
                prefix = copied > 0 && state.data[state.index] == '*' && (flags & PREFIX_OPERATOR) != 0;
            }

            escaped = false;
            state.buffer[copied++] = state.data[state.index++];
        }

        if (copied > 0)
        {
            Query branch;
            if (fuzzy && (flags & FUZZY_OPERATOR) != 0)
            {
                string token = new string(state.buffer, 0, copied);
                int fuzziness = ParseFuzziness(state);
                // edit distance has a maximum, limit to the maximum supported
                fuzziness = Math.Min(fuzziness, LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE);
                if (fuzziness == 0)
                {
                    branch = NewDefaultQuery(token);
                }
                else
                {
                    branch = NewFuzzyQuery(token, fuzziness);
                }
            }
            else if (prefix)
            {
                // if a term is found with a closing '*' it is considered to be a prefix query
                // and will have prefix added as an option
                string token = new string(state.buffer, 0, copied - 1);
                branch = NewPrefixQuery(token);
            }
            else
            {
                // a standard term has been found so it will be run through
                // the entire analysis chain from the specified schema field
                string token = new string(state.buffer, 0, copied);
                branch = NewDefaultQuery(token);
            }

            BuildQueryTree(state, branch);
        }
    }

    private static BooleanQuery AddClause(BooleanQuery bq, Query query, BooleanClause.Occur occur)
    {
        BooleanQuery.Builder newBq = new BooleanQuery.Builder();
        newBq.SetMinimumNumberShouldMatch(bq.GetMinimumNumberShouldMatch());
        foreach (BooleanClause clause in bq)
        {
            newBq.Add(clause);
        }

        newBq.Add(query, occur);
        return newBq.Build();
    }

    // buildQueryTree should be called after a term, phrase, or subquery
    // is consumed to be added to our existing query tree
    // this method will only add to the existing tree if the branch contained in state is not null
    private void BuildQueryTree(State state, Query branch)
    {
        if (branch != null)
        {
            // modify our branch to a BooleanQuery wrapper for not
            // this is necessary any time a term, phrase, or subquery is negated
            if (state.not % 2 == 1)
            {
                BooleanQuery.Builder nq = new BooleanQuery.Builder();
                nq.Add(branch, BooleanClause.Occur.MUST_NOT);
                nq.Add(MatchAllDocsQuery.INSTANCE, BooleanClause.Occur.SHOULD);
                branch = nq.Build();
            }

            // first term (or phrase or subquery) found and will begin our query tree
            if (state.top == null)
            {
                state.top = branch;
            }
            else
            {
                // more than one term (or phrase or subquery) found
                // set currentOperation to the default if no other operation is explicitly set
                if (state.currentOperation == null)
                {
                    state.currentOperation = defaultOperator;
                }

                // operational change requiring a new parent node
                // this occurs if the previous operation is not the same as current operation
                // because the previous operation must be evaluated separately to preserve
                // the proper precedence and the current operation will take over as the top of the tree
                if (state.previousOperation != state.currentOperation)
                {
                    BooleanQuery.Builder bq = new BooleanQuery.Builder();
                    bq.Add(state.top, state.currentOperation.Value);
                    state.top = bq.Build();
                }

                // reset all of the state for reuse
                state.top = AddClause((BooleanQuery)state.top, branch, state.currentOperation.Value);
                state.previousOperation = state.currentOperation.Value;
            }

            // reset the current operation as it was intended to be applied to
            // the incoming term (or phrase or subquery) even if branch was null
            // due to other possible errors
            state.currentOperation = null;
        }
    }

    /// <summary>
    /// Helper parsing fuzziness from parsing state
    /// </summary>
    /// <returns>slop/edit distance, 0 in the case of non-parsing slop/edit string</returns>
    private int ParseFuzziness(State state)
    {
        char[] slopText = new char[state.length];
        int slopLength = 0;
        if (state.data[state.index] == '~')
        {
            while (state.index < state.length)
            {
                state.index++;
                // it's possible that the ~ was at the end, so check after incrementing
                // to make sure we don't go out of bounds
                if (state.index < state.length)
                {
                    if (TokenFinished(state))
                    {
                        break;
                    }

                    slopText[slopLength] = state.data[state.index];
                    slopLength++;
                }
            }

            int fuzziness = 0;
            try
            {
                string fuzzyString = new string(slopText, 0, slopLength);
                if (fuzzyString.IsEmpty())
                {
                    // Use automatic fuzziness, ~2
                    fuzziness = 2;
                }
                else
                {
                    fuzziness = int.Parse(fuzzyString, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception e) when (e is FormatException or OverflowException)
            {
            }

            // negative -> 0
            if (fuzziness < 0)
            {
                fuzziness = 0;
            }

            return fuzziness;
        }

        return 0;
    }

    /// <summary>
    /// Helper returning true if the state has reached the end of token.
    /// </summary>
    private bool TokenFinished(State state)
    {
        if ((state.data[state.index] == '"' && (flags & PHRASE_OPERATOR) != 0) || (state.data[state.index] == '|' && (flags & OR_OPERATOR) != 0) || (state.data[state.index] == '+' && (flags & AND_OPERATOR) != 0) || (state.data[state.index] == '(' && (flags & PRECEDENCE_OPERATORS) != 0) || (state.data[state.index] == ')' && (flags & PRECEDENCE_OPERATORS) != 0) || ((state.data[state.index] == ' ' || state.data[state.index] == '\t' || state.data[state.index] == '\n' || state.data[state.index] == '\r') && (flags & WHITESPACE_OPERATOR) != 0))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Factory method to generate a standard query (no phrase or prefix operators).
    /// </summary>
    protected virtual Query NewDefaultQuery(string text)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        foreach (KeyValuePair<string, float> entry in weights.EntrySet())
        {
            Query q = CreateBooleanQuery(entry.GetKey(), text, defaultOperator);
            if (q != null)
            {
                float boost = entry.GetValue();
                if (boost != 1F)
                {
                    q = new BoostQuery(q, boost);
                }

                bq.Add(q, BooleanClause.Occur.SHOULD);
            }
        }

        return Simplify(bq.Build());
    }

    /// <summary>
    /// Factory method to generate a fuzzy query.
    /// </summary>
    protected virtual Query NewFuzzyQuery(string text, int fuzziness)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        foreach (KeyValuePair<string, float> entry in weights.EntrySet())
        {
            string fieldName = entry.GetKey();
            BytesRef term = GetAnalyzer().Normalize(fieldName, text);
            Query q = new FuzzyQuery(new Term(fieldName, term), fuzziness);
            float boost = entry.GetValue();
            if (boost != 1F)
            {
                q = new BoostQuery(q, boost);
            }

            bq.Add(q, BooleanClause.Occur.SHOULD);
        }

        return Simplify(bq.Build());
    }

    /// <summary>
    /// Factory method to generate a phrase query with slop.
    /// </summary>
    protected virtual Query NewPhraseQuery(string text, int slop)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        foreach (KeyValuePair<string, float> entry in weights.EntrySet())
        {
            Query q = CreatePhraseQuery(entry.GetKey(), text, slop);
            if (q != null)
            {
                float boost = entry.GetValue();
                if (boost != 1F)
                {
                    q = new BoostQuery(q, boost);
                }

                bq.Add(q, BooleanClause.Occur.SHOULD);
            }
        }

        return Simplify(bq.Build());
    }

    /// <summary>
    /// Factory method to generate a prefix query.
    /// </summary>
    protected virtual Query NewPrefixQuery(string text)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        foreach (KeyValuePair<string, float> entry in weights.EntrySet())
        {
            string fieldName = entry.GetKey();
            BytesRef term = GetAnalyzer().Normalize(fieldName, text);
            Query q = new PrefixQuery(new Term(fieldName, term));
            float boost = entry.GetValue();
            if (boost != 1F)
            {
                q = new BoostQuery(q, boost);
            }

            bq.Add(q, BooleanClause.Occur.SHOULD);
        }

        return Simplify(bq.Build());
    }

    /// <summary>
    /// Helper to simplify boolean queries with 0 or 1 clause
    /// </summary>
    protected virtual Query Simplify(BooleanQuery bq)
    {
        if (bq.Clauses().IsEmpty())
        {
            return null;
        }
        else if (bq.Clauses().Count == 1)
        {
            return bq.Clauses().GetEnumerator().Next().query;
        }
        else
        {
            return bq;
        }
    }

    /// <summary>
    /// Returns the implicit operator setting, which will be either <c>SHOULD</c> or <c>MUST</c>.
    /// </summary>
    public virtual BooleanClause.Occur GetDefaultOperator()
    {
        return defaultOperator;
    }

    /// <summary>
    /// Sets the implicit operator setting, which must be either <c>SHOULD</c> or <c>MUST</c>.
    /// </summary>
    public virtual void SetDefaultOperator(BooleanClause.Occur @operator)
    {
        if (@operator != BooleanClause.Occur.SHOULD && @operator != BooleanClause.Occur.MUST)
        {
            throw new ArgumentException("invalid operator: only SHOULD or MUST are allowed");
        }

        this.defaultOperator = @operator;
    }

    internal class State
    {
        // the characters in the query string
        internal readonly char[] data;
        // a temporary buffer used to reduce necessary allocations
        internal readonly char[] buffer;
        internal int index;
        internal int length;
        internal BooleanClause.Occur? currentOperation;
        internal BooleanClause.Occur? previousOperation;
        internal int not;
        internal Query top;
        internal State(char[] data, char[] buffer, int index, int length)
        {
            this.data = data;
            this.buffer = buffer;
            this.index = index;
            this.length = length;
        }
    }
}
