using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using static Lucene.QueryParsers.Flexible.Core.Nodes.ModifierQueryNode;
using Lucene.QueryParsers.Flexible.Core.Processors;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor verifies if <c>ConfigurationKeys.ANALYZER</c> is defined in the <see cref="QueryConfigHandler"/>. If it is and the analyzer is not <c>null</c>, it looks for every
/// <see cref="FieldQueryNode"/> that is not <see cref="WildcardQueryNode"/>, <see cref="FuzzyQueryNode"/> or <see cref="IRangeQueryNode{T}"/> contained in the query node tree, then it applies the analyzer to that <see cref="FieldQueryNode"/> object. <br/>
/// <br/>
/// If the analyzer return only one term, the returned term is set to the <see cref="FieldQueryNode"/> and
/// it's returned. <br/>
/// <br/>
/// If the analyzer return more than one term, a <see cref="TokenizedPhraseQueryNode"/> or <see cref="MultiPhraseQueryNode"/> is created, whether there is one or more terms at the same position, and
/// it's returned. <br/>
/// <br/>
/// If no term is returned by the analyzer a <see cref="NoTokenFoundQueryNode"/> object is returned.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.ANALYZER</c></remarks>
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
        Analyzer analyzer = GetQueryConfigHandler()[ConfigurationKeys.ANALYZER];
        if (analyzer != null)
        {
            this.analyzer = analyzer;
            this.positionIncrementsEnabled = false;
            bool positionIncrementsEnabled = GetQueryConfigHandler()[ConfigurationKeys.ENABLE_POSITION_INCREMENTS];
            Operator defaultOperator = GetQueryConfigHandler()[ConfigurationKeys.DEFAULT_OPERATOR];
            this.defaultOperator = defaultOperator != null ? defaultOperator : Operator.OR;
            if (positionIncrementsEnabled != null)
            {
                this.positionIncrementsEnabled = positionIncrementsEnabled;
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
        if (node is FieldQueryNode && !(node is WildcardQueryNode) && !(node is FuzzyQueryNode) && !(node.GetParent() is IRangeQueryNode))
        {
            FieldQueryNode fieldNode = ((FieldQueryNode)(node));
            string text = fieldNode.GetTextAsString();
            string field = fieldNode.GetFieldAsString();
            CachingTokenFilter buffer = null;
            IPositionIncrementAttribute posIncrAtt = null;
            int numTokens = 0;
            int positionCount = 0;
            bool severalTokensAtSamePosition = false;
            try
            {
                try
                {
                    using (TokenStream source = this.analyzer.TokenStream(field, text))
                    {
                        buffer = new CachingTokenFilter(source);
                        buffer.Reset();
                        if (buffer.HasAttribute(typeof(IPositionIncrementAttribute)))
                        {
                            posIncrAtt = buffer.GetAttribute(typeof(IPositionIncrementAttribute));
                        }

                        try
                        {
                            while (buffer.IncrementToken())
                            {
                                numTokens++;
                                int positionIncrement = (posIncrAtt != null) ? posIncrAtt.GetPositionIncrement() : 1;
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
                        catch (System.IO.IOException e)
                        {
                        }

                        // rewind the buffer stream
                        // will never through on subsequent reset calls
                        buffer.Reset();
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw new Exception(e);
                }

                if (!buffer.HasAttribute(typeof(ICharTermAttribute)))
                {
                    return new NoTokenFoundQueryNode();
                }

                ICharTermAttribute termAtt = buffer.GetAttribute(typeof(ICharTermAttribute));
                if (numTokens == 0)
                {
                    return new NoTokenFoundQueryNode();
                }
                else if (numTokens == 1)
                {
                    string term = null;
                    try
                    {
                        bool hasNext;
                        hasNext = buffer.IncrementToken();
                        if (Asserts.Enabled && !(hasNext == true))
                            throw new InvalidOperationException("hasNext==true");
                        term = termAtt.ToString();
                    }
                    catch (System.IO.IOException e)
                    {
                    }

                    fieldNode.SetText(term);
                    return fieldNode;
                }
                else if (severalTokensAtSamePosition || !(node is QuotedFieldQueryNode))
                {
                    if (positionCount == 1 || !(node is QuotedFieldQueryNode))
                    {
                        if (positionCount == 1)
                        {
                            // simple case: only one position, with synonyms
                            IList<IQueryNode> children = new List();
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
                                catch (System.IO.IOException e)
                                {
                                }

                                children.Add(new FieldQueryNode(field, term, -1, -1));
                            }

                            return new GroupQueryNode(new SynonymQueryNode(children));
                        }
                        else
                        {
                            // multiple positions
                            IQueryNode q = new BooleanQueryNode(Collections.EmptyList());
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
                                catch (System.IO.IOException e)
                                {
                                }

                                if (posIncrAtt != null && posIncrAtt.GetPositionIncrement() == 0)
                                {
                                    if (!(currentQuery is BooleanQueryNode))
                                    {
                                        IQueryNode t = currentQuery;
                                        currentQuery = new SynonymQueryNode(Collections.EmptyList());
                                        ((BooleanQueryNode)(currentQuery)).Add(t);
                                    }

                                    ((BooleanQueryNode)(currentQuery)).Add(new FieldQueryNode(field, term, -1, -1));
                                }
                                else
                                {
                                    if (currentQuery != null)
                                    {
                                        if (this.defaultOperator == Operator.OR)
                                        {
                                            q.Add(currentQuery);
                                        }
                                        else
                                        {
                                            q.Add(new ModifierQueryNode(currentQuery, Modifier.MOD_REQ));
                                        }
                                    }

                                    currentQuery = new FieldQueryNode(field, term, -1, -1);
                                }
                            }

                            if (this.defaultOperator == Operator.OR)
                            {
                                q.Add(currentQuery);
                            }
                            else
                            {
                                q.Add(new ModifierQueryNode(currentQuery, Modifier.MOD_REQ));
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
                        IList<FieldQueryNode> multiTerms = new List();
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
                                    positionIncrement = posIncrAtt.GetPositionIncrement();
                                }
                            }
                            catch (System.IO.IOException e)
                            {
                            }

                            if (positionIncrement > 0 && multiTerms.Count > 0)
                            {
                                foreach (FieldQueryNode termNode in multiTerms)
                                {
                                    if (this.positionIncrementsEnabled)
                                    {
                                        termNode.SetPositionIncrement(position);
                                    }
                                    else
                                    {
                                        termNode.SetPositionIncrement(termGroupCount);
                                    }

                                    mpq.Add(termNode);
                                }

                                // Only increment once for each "group" of
                                // terms that were in the same position:
                                termGroupCount++;
                                multiTerms.Clear();
                            }

                            position += positionIncrement;
                            multiTerms.Add(new FieldQueryNode(field, term, -1, -1));
                        }

                        foreach (FieldQueryNode termNode in multiTerms)
                        {
                            if (this.positionIncrementsEnabled)
                            {
                                termNode.SetPositionIncrement(position);
                            }
                            else
                            {
                                termNode.SetPositionIncrement(termGroupCount);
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
                                positionIncrement = posIncrAtt.GetPositionIncrement();
                            }
                        }
                        catch (System.IO.IOException e)
                        {
                        }

                        FieldQueryNode newFieldNode = new FieldQueryNode(field, term, -1, -1);
                        if (this.positionIncrementsEnabled)
                        {
                            position += positionIncrement;
                            newFieldNode.SetPositionIncrement(position);
                        }
                        else
                        {
                            newFieldNode.SetPositionIncrement(i);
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
                    catch (System.IO.IOException e)
                    {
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
