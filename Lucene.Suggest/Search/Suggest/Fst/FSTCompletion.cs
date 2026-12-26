using Lucene.Util;
using Lucene.Util.Fst;

namespace Lucene.Search.Suggest.Fst;

/// <summary>
/// Finite state automata based implementation of "autocomplete" functionality.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="FSTCompletionBuilder"/>

// TODO: we could store exact weights as outputs from the FST (int4 encoded
// floats). This would provide exact outputs from this method and to some
// degree allowed post-sorting on a more fine-grained weight.

// TODO: support for Analyzers (infix suggestions, synonyms?)
public class FSTCompletion
{
    /// <summary>
    /// A single completion for a given key.
    /// </summary>
    public sealed class Completion : IComparable<Completion>
    {
        /// <summary>
        /// UTF-8 bytes of the suggestion
        /// </summary>
        public readonly BytesRef Utf8;

        /// <summary>
        /// source bucket (weight) of the suggestion
        /// </summary>
        public readonly int Bucket;

        internal Completion(BytesRef key, int bucket)
        {
            this.Utf8 = BytesRef.DeepCopyOf(key);
            this.Bucket = bucket;
        }

        public override string ToString()
        {
            return Utf8.Utf8ToString() + "/" + Bucket;
        }

        /// <summary>
        /// Completions are equal when their <see cref="Utf8"/> images are equal (bucket is not compared).
        /// </summary>
        public int CompareTo(Completion o)
        {
            return this.Utf8.CompareTo(o.Utf8);
        }
    }

    /// <summary>
    /// Default number of buckets.
    /// </summary>
    public static readonly int DefaultBuckets = 10;

    /// <summary>
    /// An empty result. Keep this an <see cref="List{T}"/> to keep all the returned lists of single type
    /// (monomorphic calls).
    /// </summary>
    private static readonly List<Completion> EmptyResult = new List<Completion>();

    /// <summary>
    /// Finite state automaton encoding all the lookup terms. See class notes for details.
    /// </summary>
    private readonly FST<object> automaton;

    /// <summary>
    /// An array of arcs leaving the root automaton state and encoding weights of all completions in
    /// their sub-trees.
    /// </summary>
    private readonly FST.Arc<object>[] rootArcs;

    /// <seealso cref="FSTCompletion(FST{object}, bool, bool)"/>
    private readonly bool exactFirst;

    /// <seealso cref="FSTCompletion(FST{object}, bool, bool)"/>
    private readonly bool higherWeightsFirst;

    /// <summary>
    /// Constructs an FSTCompletion, specifying higherWeightsFirst and exactFirst.
    /// </summary>
    /// <param name="automaton">Automaton with completions. See <see cref="FSTCompletionBuilder"/>.</param>
    /// <param name="higherWeightsFirst">Return most popular suggestions first. This is the default behavior
    ///     for this implementation. Setting it to <c>false</c> has no effect (use constant term
    ///     weights to sort alphabetically only).</param>
    /// <param name="exactFirst">Find and push an exact match to the first position of the result list if
    ///     found.</param>
    public FSTCompletion(FST<object> automaton, bool higherWeightsFirst, bool exactFirst)
    {
        this.automaton = automaton;
        if (automaton != null)
        {
            this.rootArcs = CacheRootArcs(automaton);
        }
        else
        {
            this.rootArcs = new FST.Arc<object>[0];
        }

        this.higherWeightsFirst = higherWeightsFirst;
        this.exactFirst = exactFirst;
    }

    /// <summary>
    /// Defaults to higher weights first and exact first.
    /// </summary>
    /// <seealso cref="FSTCompletion(FST{object}, bool, bool)"/>
    public FSTCompletion(FST<object> automaton) : this(automaton, true, true)
    {
    }

    /// <summary>
    /// Cache the root node's output arcs starting with completions with the highest weights.
    /// </summary>
    private static FST.Arc<object>[] CacheRootArcs(FST<object> automaton)
    {
        try
        {
            IList<FST.Arc<object>> rootArcs = new List<FST.Arc<object>>();
            FST.Arc<object> arc = automaton.GetFirstArc(new FST.Arc<object>());
            FST.BytesReader fstReader = automaton.GetBytesReader();
            automaton.ReadFirstTargetArc(arc, arc, fstReader);
            while (true)
            {
                rootArcs.Add(new FST.Arc<object>().CopyFrom(arc));
                if (arc.IsLast)
                    break;
                automaton.ReadNextArc(arc, fstReader);
            }

            Collections.Reverse(rootArcs); // we want highest weights first.
            return rootArcs.ToArray();
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    /// <summary>
    /// Returns the first exact match by traversing root arcs, starting from the arc <c>rootArcIndex</c>.
    /// </summary>
    /// <param name="rootArcIndex">The first root arc index in <see cref="rootArcs"/> to consider when matching.</param>
    /// <param name="utf8">The sequence of utf8 bytes to follow.</param>
    /// <returns>Returns the bucket number of the match or <c>-1</c> if no match was found.</returns>
    private int GetExactMatchStartingFromRootArc(int rootArcIndex, BytesRef utf8)
    {
        // Get the UTF-8 bytes representation of the input key.
        try
        {
            FST.Arc<object> scratch = new FST.Arc<object>();
            FST.BytesReader fstReader = automaton.GetBytesReader();
            for (; rootArcIndex < rootArcs.Length; rootArcIndex++)
            {
                FST.Arc<object> rootArc = rootArcs[rootArcIndex];
                FST.Arc<object> arc = scratch.CopyFrom(rootArc);

                // Descend into the automaton using the key as prefix.
                if (DescendWithPrefix(arc, utf8))
                {
                    automaton.ReadFirstTargetArc(arc, arc, fstReader);
                    if (arc.Label == Lucene.Util.Fst.FST.EndLabel)
                    {
                        // Normalize prefix-encoded weight.
                        return rootArc.Label;
                    }
                }
            }
        }
        catch (IOException e)
        {
            // Should never happen, but anyway.
            throw new Exception(e.Message, e);
        }

        // No match.
        return -1;
    }

    /// <summary>
    /// Lookup suggestions to <c>key</c>.
    /// </summary>
    /// <param name="key">The prefix to which suggestions should be sought.</param>
    /// <param name="num">At most this number of suggestions will be returned.</param>
    /// <returns>Returns the suggestions, sorted by their approximated weight first (decreasing) and
    ///     then alphabetically (UTF-8 codepoint order).</returns>
    public virtual IList<Completion> Lookup(string key, int num)
    {
        if (key.IsEmpty() || automaton == null)
        {
            return EmptyResult;
        }

        if (!higherWeightsFirst && rootArcs.Length > 1)
        {
            // We could emit a warning here (?). An optimal strategy for alphabetically sorted
            // suggestions would be to add them with a constant weight -- this saves
            // unnecessary traversals and sorting.
            return Lookup(key).OrderBy(c => c).Take(num).ToList();
        }
        else
        {
            return Lookup(key).Take(num).ToList();
        }
    }

    /// <summary>
    /// Lookup suggestions to <c>key</c> and return a stream of matching completions. The stream
    /// fetches completions dynamically - it can be filtered and limited to acquire the desired number
    /// of completions without collecting all of them.
    /// </summary>
    /// <param name="key">The prefix to which suggestions should be sought.</param>
    /// <returns>Returns the suggestions</returns>
    public virtual IEnumerable<Completion> Lookup(string key)
    {
        if (key.IsEmpty() || automaton == null)
        {
            return Enumerable.Empty<Completion>();
        }

        try
        {
            return LookupSortedByWeight(new BytesRef(key));
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    /// <summary>
    /// Lookup suggestions sorted by weight (descending order).
    /// </summary>
    private IEnumerable<Completion> LookupSortedByWeight(BytesRef key)
    {
        // Look for an exact match first.
        Completion exactCompletion = null;
        if (exactFirst)
        {
            for (int i = 0; i < rootArcs.Length; i++)
            {
                int exactMatchBucket = GetExactMatchStartingFromRootArc(i, key);
                if (exactMatchBucket != -1)
                {
                    // root arcs are sorted by decreasing weight so any first exact match will always win.
                    exactCompletion = new Completion(key, exactMatchBucket);
                    break;
                }
            }
        }

        if (exactFirst && exactCompletion != null)
        {
            yield return exactCompletion;
        }

        for (int i = 0; i < rootArcs.Length; i++)
        {
            FST.Arc<object> rootArc = rootArcs[i];
            FST.Arc<object> arc = new FST.Arc<object>().CopyFrom(rootArc);
            if (DescendWithPrefix(arc, key))
            {
                // A subgraph starting from the current node has the completions
                // of the key prefix. The arc we're at is the last key's byte,
                // so we will collect it too.
                BytesRef output = BytesRef.DeepCopyOf(key);
                output.Length = key.Length;
                foreach (Completion completion in CompletionStream(output, rootArc.Label, arc))
                {
                    if (exactFirst && exactCompletion != null && exactCompletion.CompareTo(completion) == 0)
                    {
                        continue;
                    }

                    yield return completion;
                }
            }
        }
    }

    private sealed class CompletionState
    {
        internal FST.Arc<object> arc;
        internal int outputLength;

        internal CompletionState(FST<object> automaton, FST.Arc<object> arc, int outputLength, FST.BytesReader fstReader)
        {
            this.arc = automaton.ReadFirstTargetArc(arc, new FST.Arc<object>(), fstReader);
            this.outputLength = outputLength;
        }
    }

    /// <summary>
    /// Return a stream of all completions starting from the provided arc.
    /// </summary>
    private IEnumerable<Completion> CompletionStream(BytesRef output, int bucket, FST.Arc<object> fromArc)
    {
        FST.BytesReader fstReader = automaton.GetBytesReader();

        ArrayDeque<CompletionState> states = new ArrayDeque<CompletionState>();
        states.AddLast(new CompletionState(automaton, fromArc, output.Length, fstReader));

        while (!states.IsEmpty)
        {
            var state = states.Last;
            output.Length = state.outputLength;
            var arc = state.arc;
            var arcLabel = arc.Label;

            if (arcLabel == Lucene.Util.Fst.FST.EndLabel)
            {
                Completion completion = new Completion(output, bucket);

                if (arc.IsLast)
                {
                    states.RemoveLast();
                }
                else
                {
                    automaton.ReadNextArc(arc, fstReader);
                }

                yield return completion;
            }
            else
            {
                if (Asserts.Enabled && !(output.Offset == 0))
                    throw new InvalidOperationException("output.Offset==0");
                if (output.Length == output.Bytes.Length)
                {
                    output.Bytes = ArrayUtil.Grow(output.Bytes);
                }

                output.Bytes[output.Length++] = (byte)arcLabel;

                CompletionState newState = new CompletionState(automaton, arc, output.Length, fstReader);

                if (arc.IsLast)
                {
                    states.RemoveLast();
                }
                else
                {
                    automaton.ReadNextArc(arc, fstReader);
                }

                states.AddLast(newState);
            }
        }
    }

    /// <summary>
    /// Descend along the path starting at <c>arc</c> and going through bytes in the argument.
    /// </summary>
    /// <param name="arc">The starting arc. This argument is modified in-place.</param>
    /// <param name="utf8">The term to descend along.</param>
    /// <returns>If <c>true</c>, <c>arc</c> will be set to the arc matching last byte of
    ///     <c>term</c>. <c>false</c> is returned if no such prefix exists.</returns>
    private bool DescendWithPrefix(FST.Arc<object> arc, BytesRef utf8)
    {
        int max = utf8.Offset + utf8.Length;
        // Cannot save as instance var since multiple threads
        // can use FSTCompletion at once...
        FST.BytesReader fstReader = automaton.GetBytesReader();
        for (int i = utf8.Offset; i < max; i++)
        {
            if (automaton.FindTargetArc(utf8.Bytes[i] & 0xff, arc, arc, fstReader) == null)
            {
                // No matching prefixes, return an empty result.
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the bucket count (discretization thresholds).
    /// </summary>
    public virtual int BucketCount => rootArcs.Length;

    /// <summary>
    /// Returns the bucket assigned to a given key (if found) or <c>-1</c> if no exact match
    /// exists.
    /// </summary>
    public virtual int GetBucket(string key)
    {
        return GetExactMatchStartingFromRootArc(0, new BytesRef(key));
    }

    /// <summary>
    /// Returns the internal automaton.
    /// </summary>
    public virtual FST<object> FST => automaton;
}
