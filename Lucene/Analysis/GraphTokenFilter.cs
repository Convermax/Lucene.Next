using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// An abstract TokenFilter that exposes its input stream as a graph
/// </para>
/// <para>
/// Call <c>IncrementBaseToken()</c> to move the root of the graph to the next position in the
/// TokenStream, <c>IncrementGraphToken()</c> to move along the current graph, and <c>IncrementGraph()</c> to reset to the next graph based at the current root.
/// </para>
/// <para>
/// For example, given the stream 'a b/c:2 d e`, then with the base token at 'a',
/// incrementGraphToken() will produce the stream 'a b d e', and then after calling incrementGraph()
/// will produce the stream 'a c e'.
/// </para>
/// </summary>
public abstract class GraphTokenFilter : TokenFilter
{
    private readonly ArrayDeque<Token> tokenPool = new ArrayDeque<Token>();
    private readonly IList<Token> currentGraph = new List<Token>();
    /// <summary>
    /// The maximum permitted number of routes through a graph
    /// </summary>
    public static readonly int MAX_GRAPH_STACK_SIZE = 1000;
    /// <summary>
    /// The maximum permitted read-ahead in the token stream
    /// </summary>
    public static readonly int MAX_TOKEN_CACHE_SIZE = 100;
    private Token baseToken;
    private int graphDepth;
    private int graphPos;
    private int trailingPositions = -1;
    private int finalOffsets = -1;
    private int stackSize;
    private int cacheSize;
    private readonly IPositionIncrementAttribute posIncAtt;
    private readonly IOffsetAttribute offsetAtt;
    /// <summary>
    /// Create a new GraphTokenFilter
    /// </summary>
    public GraphTokenFilter(TokenStream input) : base(input)
    {
        this.posIncAtt = input.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        this.offsetAtt = input.AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
    }

    /// <summary>
    /// Move the root of the graph to the next token in the wrapped TokenStream
    /// </summary>
    /// <returns><c>false</c> if the underlying stream is exhausted</returns>
    protected internal bool IncrementBaseToken()
    {
        stackSize = 0;
        graphDepth = 0;
        graphPos = 0;
        Token oldBase = baseToken;
        baseToken = NextTokenInStream(baseToken);
        if (baseToken == null)
        {
            return false;
        }

        currentGraph.Clear();
        currentGraph.Add(baseToken);
        baseToken.attSource.CopyTo(this);
        RecycleToken(oldBase);
        return true;
    }

    /// <summary>
    /// Move to the next token in the current route through the graph
    /// </summary>
    /// <returns><c>false</c> if there are not more tokens in the current graph</returns>
    protected internal bool IncrementGraphToken()
    {
        if (graphPos < graphDepth)
        {
            graphPos++;
            currentGraph[graphPos].attSource.CopyTo(this);
            return true;
        }

        Token token = NextTokenInGraph(currentGraph[graphDepth]);
        if (token == null)
        {
            return false;
        }

        graphDepth++;
        graphPos++;
        currentGraph.Add(graphDepth, token);
        token.attSource.CopyTo(this);
        return true;
    }

    /// <summary>
    /// Reset to the root token again, and move down the next route through the graph
    /// </summary>
    /// <returns>false if there are no more routes through the graph</returns>
    protected internal bool IncrementGraph()
    {
        if (baseToken == null)
        {
            return false;
        }

        graphPos = 0;
        for (int i = graphDepth; i >= 1; i--)
        {
            if (LastInStack(currentGraph[i]) == false)
            {
                currentGraph[i] = NextTokenInStream(currentGraph[i]);
                for (int j = i + 1; j < graphDepth; j++)
                {
                    currentGraph[j] = NextTokenInGraph(currentGraph[j]);
                }

                if (stackSize++ > MAX_GRAPH_STACK_SIZE)
                {
                    throw new InvalidOperationException("Too many graph paths (> " + MAX_GRAPH_STACK_SIZE + ")");
                }

                currentGraph[0].attSource.CopyTo(this);
                graphDepth = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <para>
    /// Return the number of trailing positions at the end of the graph
    /// </para>
    /// <para>
    /// NB this should only be called after <see cref="IncrementGraphToken()"/> has returned <c>false</c>
    /// </para>
    /// </summary>
    public virtual int GetTrailingPositions()
    {
        return trailingPositions;
    }

    public override void End()
    {
        if (trailingPositions == -1)
        {
            input.End();
            trailingPositions = posIncAtt.GetPositionIncrement();
            finalOffsets = offsetAtt.EndOffset();
        }
        else
        {
            EndAttributes();
            this.posIncAtt.SetPositionIncrement(trailingPositions);
            this.offsetAtt.SetOffset(finalOffsets, finalOffsets);
        }
    }

    public override void Reset()
    {
        input.Reset();
        // new attributes can be added between reset() calls, so we can't reuse
        // token objects from a previous run
        tokenPool.Clear();
        cacheSize = 0;
        graphDepth = 0;
        trailingPositions = -1;
        finalOffsets = -1;
        baseToken = null;
    }

    internal virtual int CachedTokenCount()
    {
        return cacheSize;
    }

    private Token NewToken()
    {
        if (tokenPool.Count == 0)
        {
            cacheSize++;
            if (cacheSize > MAX_TOKEN_CACHE_SIZE)
            {
                throw new InvalidOperationException("Too many cached tokens (> " + MAX_TOKEN_CACHE_SIZE + ")");
            }

            return new Token(this.CloneAttributes());
        }

        Token token = tokenPool.RemoveFirst();
        token.Reset(input);
        return token;
    }

    private void RecycleToken(Token token)
    {
        if (token == null)
            return;
        token.nextToken = null;
        tokenPool.Add(token);
    }

    private Token NextTokenInGraph(Token token)
    {
        int remaining = token.Length();
        do
        {
            token = NextTokenInStream(token);
            if (token == null)
            {
                return null;
            }

            remaining -= token.PosInc();
        }
        while (remaining > 0);
        return token;
    }

    // check if the next token in the tokenstream is at the same position as this one
    private bool LastInStack(Token token)
    {
        Token next = NextTokenInStream(token);
        return next == null || next.PosInc() != 0;
    }

    private Token NextTokenInStream(Token token)
    {
        if (token != null && token.nextToken != null)
        {
            return token.nextToken;
        }

        if (this.trailingPositions != -1)
        {
            // already hit the end
            return null;
        }

        if (input.IncrementToken() == false)
        {
            input.End();
            trailingPositions = posIncAtt.GetPositionIncrement();
            finalOffsets = offsetAtt.EndOffset();
            return null;
        }

        if (token == null)
        {
            return NewToken();
        }

        token.nextToken = NewToken();
        return token.nextToken;
    }

    private class Token
    {
        internal readonly AttributeSource attSource;
        internal readonly IPositionIncrementAttribute posIncAtt;
        internal readonly IPositionLengthAttribute lengthAtt;
        internal Token nextToken;
        internal Token(AttributeSource attSource)
        {
            this.attSource = attSource;
            this.posIncAtt = attSource.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
            bool hasLengthAtt = attSource.HasAttribute(typeof(IPositionLengthAttribute));
            this.lengthAtt = hasLengthAtt ? attSource.AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute)) : null;
        }

        internal virtual int PosInc()
        {
            return this.posIncAtt.GetPositionIncrement();
        }

        internal virtual int Length()
        {
            if (this.lengthAtt == null)
            {
                return 1;
            }

            return this.lengthAtt.GetPositionLength();
        }

        internal virtual void Reset(AttributeSource attSource)
        {
            attSource.CopyTo(this.attSource);
            this.nextToken = null;
        }

        public override string ToString()
        {
            return attSource.ToString();
        }
    }
}
