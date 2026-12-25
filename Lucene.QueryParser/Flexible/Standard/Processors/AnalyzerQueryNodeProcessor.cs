using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Util;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Modifier = Lucene.QueryParsers.Flexible.Core.Nodes.Modifier;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor verifies if <c>ConfigurationKeys.Analyzer</c> is defined in the <see cref="QueryConfigHandler"/>. If it is and the analyzer is not <c>null</c>, it looks for every
/// <see cref="FieldQueryNode"/> that is not <see cref="WildcardQueryNode"/>, <see cref="FuzzyQueryNode"/> or <see cref="IRangeQueryNode"/> contained in the query node tree, then it applies the analyzer to that <see cref="FieldQueryNode"/> object. <br/>
/// <br/>
/// If the analyzer return only one term, the returned term is set to the <see cref="FieldQueryNode"/> and
/// it's returned. <br/>
/// <br/>
/// If the analyzer return more than one term, a <see cref="TokenizedPhraseQueryNode"/> or <see cref="MultiPhraseQueryNode"/> is created, whether there is one or more terms at the same position, and
/// it's returned. <br/>
/// <br/>
/// If no term is returned by the analyzer a <see cref="NoTokenFoundQueryNode"/> object is returned.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.Analyzer</c></remarks>
/// <seealso cref="Analyzer"/>
/// <seealso cref="TokenStream"/>
public class AnalyzerQueryNodeProcessor : QueryNodeProcessorImpl
{
    private Analyzer analyzer;
    private bool positionIncrementsEnabled;
    private Operator defaultOperator;

    public AnalyzerQueryNodeProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
    {
        Analyzer analyzer = QueryConfigHandler.Get(ConfigurationKeys.Analyzer);
        if (analyzer != null)
        {
            this.analyzer = analyzer;
            this.positionIncrementsEnabled = false;
            bool? positionIncrementsEnabled = QueryConfigHandler.Get(ConfigurationKeys.EnablePositionIncrements);
            Operator? defaultOperator = QueryConfigHandler.Get(ConfigurationKeys.DefaultOperator);
            this.defaultOperator = defaultOperator != null ? defaultOperator.Value : Operator.Or;
            if (positionIncrementsEnabled != null)
            {
                this.positionIncrementsEnabled = positionIncrementsEnabled.Value;
            }

            if (this.analyzer != null)
            {
                return base.Process(queryTree);
            }
        }

        return queryTree;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is FieldQueryNode && !(node is WildcardQueryNode) && !(node is FuzzyQueryNode) && !(node.Parent is IRangeQueryNode))
        {
            FieldQueryNode fieldNode = (FieldQueryNode)node;
            string text = fieldNode.TextAsString;
            string field = fieldNode.FieldAsString;
            ICharSequence fieldCs = field == null ? null : CharBuffer.Wrap(field);
            CachingTokenFilter buffer = null;
            IPositionIncrementAttribute posIncrAtt = null;
            int numTokens = 0;
            int positionCount = 0;
            bool severalTokensAtSamePosition = false;
            try
            {
                try
                {
                    TokenStream source = this.analyzer.GetTokenStream(field, text);
                    try
                    {
                        buffer = new CachingTokenFilter(source);
                        buffer.Reset();
                        if (buffer.HasAttribute(typeof(IPositionIncrementAttribute)))
                        {
                            posIncrAtt = buffer.GetAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
                        }

                        try
                        {
                            while (buffer.IncrementToken())
                            {
                                numTokens++;
                                int positionIncrement = (posIncrAtt != null) ? posIncrAtt.PositionIncrement : 1;
                                if (positionIncrement != 0)
                                {
                                    positionCount += positionIncrement;
                                }
                                else
                                {
                                    severalTokensAtSamePosition = true;
                                }
                            }
                        }
                        catch (IOException)
                        {
                            // ignore
                        }

                        // rewind the buffer stream
                        // will never throw on subsequent reset calls
                        buffer.Reset();
                    }
                    catch (Exception t)
                    {
                        IOUtils.CloseWhileSuppressingExceptions(t, source);
                        throw;
                    }

                    source.Dispose();
                }
                catch (IOException e)
                {
                    throw new Exception(e.Message, e);
                }

                if (!buffer.HasAttribute(typeof(ICharTermAttribute)))
                {
                    return new NoTokenFoundQueryNode();
                }

                ICharTermAttribute termAtt = buffer.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
                if (numTokens == 0)
                {
                    return new NoTokenFoundQueryNode();
                }
                else if (numTokens == 1)
                {
                    string term = null;
                    try
                    {
                        bool hasNext = buffer.IncrementToken();
                        if (Asserts.Enabled && !(hasNext == true))
                            throw new InvalidOperationException("hasNext==true");
                        term = termAtt.ToString();
                    }
                    catch (IOException)
                    {
                        // safe to ignore, because we know the number of tokens
                    }

                    fieldNode.Text = term == null ? null : CharBuffer.Wrap(term);
                    return fieldNode;
                }
                else if (severalTokensAtSamePosition || !(node is QuotedFieldQueryNode))
                {
                    if (positionCount == 1 || !(node is QuotedFieldQueryNode))
                    {
                        if (positionCount == 1)
                        {
                            // simple case: only one position, with synonyms
                            IList<IQueryNode> children = new List<IQueryNode>();
                            for (int i = 0; i < numTokens; i++)
                            {
                                string term = null;
                                try
                                {
                                    bool hasNext = buffer.IncrementToken();
                                    if (Asserts.Enabled && !(hasNext == true))
                                        throw new InvalidOperationException("hasNext==true");
                                    term = termAtt.ToString();
                                }
                                catch (IOException)
                                {
                                    // safe to ignore, because we know the number of tokens
                                }

                                children.Add(new FieldQueryNode(fieldCs, term == null ? null : CharBuffer.Wrap(term), -1, -1));
                            }

                            return new GroupQueryNode(new SynonymQueryNode(children));
                        }
                        else
                        {
                            // multiple positions
                            IQueryNode q = new BooleanQueryNode(Collections.EmptyList<IQueryNode>());
                            IQueryNode currentQuery = null;
                            for (int i = 0; i < numTokens; i++)
                            {
                                string term = null;
                                try
                                {
                                    bool hasNext = buffer.IncrementToken();
                                    if (Asserts.Enabled && !(hasNext == true))
                                        throw new InvalidOperationException("hasNext==true");
                                    term = termAtt.ToString();
                                }
                                catch (IOException)
                                {
                                    // safe to ignore, because we know the number of tokens
                                }

                                if (posIncrAtt != null && posIncrAtt.PositionIncrement == 0)
                                {
                                    if (!(currentQuery is BooleanQueryNode))
                                    {
                                        IQueryNode t = currentQuery;
                                        currentQuery = new SynonymQueryNode(Collections.EmptyList<IQueryNode>());
                                        ((BooleanQueryNode)currentQuery).Add(t);
                                    }

                                    ((BooleanQueryNode)currentQuery).Add(new FieldQueryNode(fieldCs, term == null ? null : CharBuffer.Wrap(term), -1, -1));
                                }
                                else
                                {
                                    if (currentQuery != null)
                                    {
                                        if (this.defaultOperator == Operator.Or)
                                        {
                                            q.Add(currentQuery);
                                        }
                                        else
                                        {
                                            q.Add(new ModifierQueryNode(currentQuery, Modifier.ModReq));
                                        }
                                    }

                                    currentQuery = new FieldQueryNode(fieldCs, term == null ? null : CharBuffer.Wrap(term), -1, -1);
                                }
                            }

                            if (this.defaultOperator == Operator.Or)
                            {
                                q.Add(currentQuery);
                            }
                            else
                            {
                                q.Add(new ModifierQueryNode(currentQuery, Modifier.ModReq));
                            }

                            if (q is BooleanQueryNode)
                            {
                                q = new GroupQueryNode(q);
                            }

                            return q;
                        }
                    }
                    else
                    {
                        // phrase query:
                        MultiPhraseQueryNode mpq = new MultiPhraseQueryNode();
                        IList<FieldQueryNode> multiTerms = new List<FieldQueryNode>();
                        int position = -1;
                        int i = 0;
                        int termGroupCount = 0;
                        for (; i < numTokens; i++)
                        {
                            string term = null;
                            int positionIncrement = 1;
                            try
                            {
                                bool hasNext = buffer.IncrementToken();
                                if (Asserts.Enabled && !(hasNext == true))
                                    throw new InvalidOperationException("hasNext==true");
                                term = termAtt.ToString();
                                if (posIncrAtt != null)
                                {
                                    positionIncrement = posIncrAtt.PositionIncrement;
                                }
                            }
                            catch (IOException)
                            {
                                // safe to ignore, because we know the number of tokens
                            }

                            if (positionIncrement > 0 && multiTerms.Count > 0)
                            {
                                foreach (FieldQueryNode termNode in multiTerms)
                                {
                                    if (this.positionIncrementsEnabled)
                                    {
                                        termNode.PositionIncrement = position;
                                    }
                                    else
                                    {
                                        termNode.PositionIncrement = termGroupCount;
                                    }

                                    mpq.Add(termNode);
                                }

                                // Only increment once for each "group" of
                                // terms that were in the same position:
                                termGroupCount++;
                                multiTerms.Clear();
                            }

                            position += positionIncrement;
                            multiTerms.Add(new FieldQueryNode(fieldCs, term == null ? null : CharBuffer.Wrap(term), -1, -1));
                        }

                        foreach (FieldQueryNode termNode in multiTerms)
                        {
                            if (this.positionIncrementsEnabled)
                            {
                                termNode.PositionIncrement = position;
                            }
                            else
                            {
                                termNode.PositionIncrement = termGroupCount;
                            }

                            mpq.Add(termNode);
                        }

                        return mpq;
                    }
                }
                else
                {
                    TokenizedPhraseQueryNode pq = new TokenizedPhraseQueryNode();
                    int position = -1;
                    for (int i = 0; i < numTokens; i++)
                    {
                        string term = null;
                        int positionIncrement = 1;
                        try
                        {
                            bool hasNext = buffer.IncrementToken();
                            if (Asserts.Enabled && !(hasNext == true))
                                throw new InvalidOperationException("hasNext==true");
                            term = termAtt.ToString();
                            if (posIncrAtt != null)
                            {
                                positionIncrement = posIncrAtt.PositionIncrement;
                            }
                        }
                        catch (IOException)
                        {
                            // safe to ignore, because we know the number of tokens
                        }

                        FieldQueryNode newFieldNode = new FieldQueryNode(fieldCs, term == null ? null : CharBuffer.Wrap(term), -1, -1);
                        if (this.positionIncrementsEnabled)
                        {
                            position += positionIncrement;
                            newFieldNode.PositionIncrement = position;
                        }
                        else
                        {
                            newFieldNode.PositionIncrement = i;
                        }

                        pq.Add(newFieldNode);
                    }

                    return pq;
                }
            }
            finally
            {
                if (buffer != null)
                {
                    try
                    {
                        buffer.Dispose();
                    }
                    catch (IOException)
                    {
                        // safe to ignore
                    }
                }
            }
        }

        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
