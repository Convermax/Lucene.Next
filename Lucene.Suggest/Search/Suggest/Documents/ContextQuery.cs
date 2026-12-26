using System.Text;
using Lucene.Analysis.Miscellaneous;
using Lucene.Internal.Hppc;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// A <see cref="CompletionQuery"/> that matches documents specified by a wrapped <see cref="CompletionQuery"/>
/// supporting boosting and/or filtering by specified contexts.
/// </para>
/// <para>
/// Use this query against <see cref="ContextSuggestField"/>
/// </para>
/// <para>
/// Example of using a <see cref="CompletionQuery"/> with boosted contexts:
/// </para>
/// <code>
///  CompletionQuery completionQuery = ...;
///  ContextQuery query = new ContextQuery(completionQuery);
///  query.addContext("context1", 2);
///  query.addContext("context2", 1);
/// </code>
/// <para>
/// NOTE:
/// </para>
/// <list type="bullet">
/// <item><description>This query can be constructed with <see cref="PrefixCompletionQuery"/>, <see cref="RegexCompletionQuery"/> or <see cref="FuzzyCompletionQuery"/> query.</description></item>
/// <item><description>To suggest across all contexts, use <see cref="AddAllContexts()"/>. When no context is added,
///       the default behaviour is to suggest across all contexts.</description></item>
/// <item><description>To apply the same boost to multiple contexts sharing the same prefix, Use <see cref="AddContext(string, float, bool)"/> with the common context prefix, boost and set
///       <c>exact</c> to false.</description></item>
/// <item><description>Using this query against a <see cref="SuggestField"/> (not context enabled), would yield results
///       ignoring any context filtering/boosting</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ContextQuery : CompletionQuery, IAccountable
{
    private static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(ContextQuery));

    private IntsRefBuilder scratch = new IntsRefBuilder();
    private Dictionary<IntsRef, ContextMetaData> contexts;
    private bool matchAllContexts = false;

    /// <summary>
    /// Inner completion query
    /// </summary>
    protected CompletionQuery innerQuery;

    private long ramBytesUsed;

    /// <summary>
    /// <para>
    /// Constructs a context completion query that matches documents specified by <c>query</c>.
    /// </para>
    /// <para>
    /// Use <see cref="AddContext(string, float, bool)"/> to add context(s) with boost
    /// </para>
    /// </summary>
    public ContextQuery(CompletionQuery query) : base(query.Term, query.Filter)
    {
        if (query is ContextQuery)
        {
            throw new ArgumentException("'query' parameter must not be of type " + this.GetType().GetSimpleName());
        }

        this.innerQuery = query;
        contexts = new Dictionary<IntsRef, ContextMetaData>();
        UpdateRamBytesUsed();
    }

    private void UpdateRamBytesUsed()
    {
        ramBytesUsed = BaseRamBytes + RamUsageEstimator.SizeOfObject(contexts) + RamUsageEstimator.SizeOfObject(innerQuery, RamUsageEstimator.QueryDefaultRamBytesUsed);
    }

    /// <summary>
    /// Adds an exact context with default boost of 1
    /// </summary>
    public virtual void AddContext(string context)
    {
        AddContext(context, 1F, true);
    }

    /// <summary>
    /// Adds an exact context with boost
    /// </summary>
    public virtual void AddContext(string context, float boost)
    {
        AddContext(context, boost, true);
    }

    /// <summary>
    /// Adds a context with boost, set <c>exact</c> to false if the context is a prefix of any
    /// indexed contexts
    /// </summary>
    public virtual void AddContext(string context, float boost, bool exact)
    {
        if (boost < 0F)
        {
            throw new ArgumentException("'boost' must be >= 0");
        }

        for (int i = 0; i < context.Length; i++)
        {
            if (ContextSuggestField.ContextSeparator == context.CharAt(i))
            {
                throw new ArgumentException("Illegal value [" + context + "] UTF-16 codepoint [0x" + Integer.ToHexString((int)context.CharAt(i)) + "] at position " + i + " is a reserved character");
            }
        }

        contexts.Put(IntsRef.DeepCopyOf(Lucene.Util.Fst.Util.ToIntsRef(new BytesRef(context), scratch)), new ContextMetaData(boost, exact));
        UpdateRamBytesUsed();
    }

    /// <summary>
    /// Add all contexts with a boost of 1f
    /// </summary>
    public virtual void AddAllContexts()
    {
        matchAllContexts = true;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        BytesRefBuilder scratch = new BytesRefBuilder();
        foreach (KeyValuePair<IntsRef, ContextMetaData> entry in contexts.GetEntrySet())
        {
            if (buffer.Length != 0)
            {
                buffer.Append(",");
            }
            else
            {
                buffer.Append("contexts");
                buffer.Append(":[");
            }

            buffer.Append(Lucene.Util.Fst.Util.ToBytesRef(entry.Key, scratch).Utf8ToString());
            ContextMetaData metaData = entry.Value;
            if (metaData.Exact == false)
            {
                buffer.Append("*");
            }

            if (metaData.Boost != 0)
            {
                buffer.Append("^");
                buffer.Append(JavaText.Format(metaData.Boost));
            }
        }

        if (buffer.Length != 0)
        {
            buffer.Append("]");
            buffer.Append(",");
        }

        return buffer.ToString() + innerQuery.ToString(field);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        CompletionWeight innerWeight = ((CompletionWeight)innerQuery.CreateWeight(searcher, scoreMode, boost));
        Automaton innerAutomaton = innerWeight.Automaton;

        // If the inner automaton matches nothing, then we return an empty weight to avoid
        // traversing all contexts during scoring.
        if (Operations.IsEmpty(innerAutomaton))
        {
            return new CompletionWeight(this, Automata.MakeEmpty());
        }

        // if separators are preserved the fst contains a SEP_LABEL
        // behind each gap. To have a matching automaton, we need to
        // include the SEP_LABEL in the query as well
        Automaton optionalSepLabel = Operations.Optional(Automata.MakeChar(ConcatenateGraphFilter.SepLabel));
        Automaton contextsAutomaton = Operations.Concatenate(ListUtils.Of(ToContextAutomaton(contexts, matchAllContexts), optionalSepLabel, innerAutomaton));
        contextsAutomaton = Operations.Determinize(contextsAutomaton, Operations.DefaultDeterminizeWorkLimit);
        Dictionary<IntsRef, float> contextMap = new Dictionary<IntsRef, float>(contexts.Count);
        IntHashSet contextLengths = new IntHashSet();
        foreach (KeyValuePair<IntsRef, ContextMetaData> entry in contexts.GetEntrySet())
        {
            ContextMetaData contextMetaData = entry.Value;
            contextMap.Put(entry.Key, contextMetaData.Boost);
            contextLengths.Add(entry.Key.Length);
        }

        int[] contextLengthArray = contextLengths.ToArray();
        SortDescending(contextLengthArray);
        return new ContextCompletionWeight(this, contextsAutomaton, innerWeight, contextMap, contextLengthArray);
    }

    /// <summary>
    /// Sorts and reverses the array.
    /// </summary>
    private static void SortDescending(int[] array)
    {
        Arrays.Sort(array);
        for (int i = 0, midLength = array.Length / 2, last = array.Length - 1; i < midLength; i++)
        {
            int swapIndex = last - i;
            int tmp = array[i];
            array[i] = array[swapIndex];
            array[swapIndex] = tmp;
        }
    }

    private static Automaton ToContextAutomaton(Dictionary<IntsRef, ContextMetaData> contexts, bool matchAllContexts)
    {
        Automaton matchAllAutomaton = Operations.Repeat(Automata.MakeAnyString());
        Automaton sep = Automata.MakeChar(ContextSuggestField.ContextSeparator);
        if (matchAllContexts || contexts.Count == 0)
        {
            return Operations.Concatenate(ListUtils.Of(matchAllAutomaton, sep));
        }
        else
        {
            IList<Automaton> automataList = new List<Automaton>();
            foreach (KeyValuePair<IntsRef, ContextMetaData> entry in contexts.GetEntrySet())
            {
                ContextMetaData contextMetaData = entry.Value;
                IntsRef @ref = entry.Key;
                IList<Automaton> contextAutomaton = new List<Automaton>();
                contextAutomaton.Add(Automata.MakeString(@ref.Ints, @ref.Offset, @ref.Length));
                if (contextMetaData.Exact == false)
                {
                    contextAutomaton.Add(matchAllAutomaton);
                }

                contextAutomaton.Add(sep);
                automataList.Add(Operations.Concatenate(contextAutomaton));
            }

            Automaton contextsAutomaton = Operations.Union(automataList);
            return contextsAutomaton;
        }
    }

    /// <summary>
    /// Holder for context value meta data
    /// </summary>
    /// <param name="Boost">Boost associated with a context value</param>
    /// <param name="Exact">flag to indicate whether the context value should be treated as an exact value or
    ///     a context prefix</param>
    private record ContextMetaData(float Boost, bool Exact)
    {
    }

    private class ContextCompletionWeight : CompletionWeight
    {
        private readonly Dictionary<IntsRef, float> contextMap;
        private readonly int[] contextLengths;
        private readonly CompletionWeight innerWeight;
        private readonly BytesRefBuilder scratch = new BytesRefBuilder();

        private float currentBoost;
        private string currentContext;

        public ContextCompletionWeight(CompletionQuery query, Automaton automaton, CompletionWeight innerWeight, Dictionary<IntsRef, float> contextMap, int[] contextLengths) : base(query, automaton)
        {
            this.contextMap = contextMap;
            this.contextLengths = contextLengths;
            this.innerWeight = innerWeight;
        }

        protected internal override void SetNextMatch(IntsRef pathPrefix)
        {
            IntsRef @ref = pathPrefix.Clone();

            // check if the pathPrefix matches any
            // defined context, longer context first
            foreach (int contextLength in contextLengths)
            {
                if (contextLength > pathPrefix.Length)
                {
                    continue;
                }

                @ref.Length = contextLength;
                if (contextMap.ContainsKey(@ref))
                {
                    currentBoost = contextMap[@ref];
                    @ref.Length = pathPrefix.Length;
                    SetInnerWeight(@ref, contextLength);
                    return;
                }
            }
            // unknown context
            @ref.Length = pathPrefix.Length;
            currentBoost = 0F;
            SetInnerWeight(@ref, 0);
        }

        private void SetInnerWeight(IntsRef @ref, int offset)
        {
            IntsRefBuilder refBuilder = new IntsRefBuilder();
            for (int i = offset; i < @ref.Length; i++)
            {
                if (@ref.Ints[@ref.Offset + i] == ContextSuggestField.ContextSeparator)
                {
                    if (i > 0)
                    {
                        refBuilder.CopyInts(@ref.Ints, @ref.Offset, i);
                        currentContext = Lucene.Util.Fst.Util.ToBytesRef(refBuilder.Get(), scratch).Utf8ToString();
                    }
                    else
                    {
                        currentContext = null;
                    }

                    @ref.Offset = ++i;
                    if (Asserts.Enabled && !(@ref.Offset < @ref.Length))
                        throw new InvalidOperationException("input should not end with the context separator");
                    if (@ref.Ints[i] == ConcatenateGraphFilter.SepLabel)
                    {
                        @ref.Offset++;
                        if (Asserts.Enabled && !(@ref.Offset < @ref.Length))
                            throw new InvalidOperationException("input should not end with a context separator followed by SEP_LABEL");
                    }

                    @ref.Length = @ref.Length - @ref.Offset;
                    refBuilder.CopyInts(@ref.Ints, @ref.Offset, @ref.Length);
                    innerWeight.SetNextMatch(refBuilder.Get());
                    return;
                }
            }
        }

        protected internal override string Context()
        {
            return currentContext;
        }

        protected internal override float Boost()
        {
            return currentBoost + innerWeight.Boost();
        }
    }

    public override bool Equals(Query o)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public long RamBytesUsed => ramBytesUsed;
}
