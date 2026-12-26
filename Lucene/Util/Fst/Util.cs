using System.Collections;
using System.Globalization;
using Lucene.Internal.Hppc;

namespace Lucene.Util.Fst;

/// <summary>
/// Static helper methods.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Util
{
    private Util()
    {
    }

    /// <summary>
    /// Looks up the output for this input, or null if the input is not accepted.
    /// </summary>
    public static T Get<T>(FST<T> fst, IntsRef input)
        where T : class
    {
        // TODO: would be nice not to alloc this on every lookup
        FST.Arc<T> arc = fst.GetFirstArc(new FST.Arc<T>());
        FST.BytesReader fstReader = fst.GetBytesReader();
        // Accumulate output as we go
        T output = fst.Outputs.NoOutput;
        for (int i = 0; i < input.Length; i++)
        {
            if (fst.FindTargetArc(input.Ints[input.Offset + i], arc, arc, fstReader) == null)
            {
                return default(T);
            }

            output = fst.Outputs.Add(output, arc.Output);
        }

        if (arc.IsFinal)
        {
            return fst.Outputs.Add(output, arc.NextFinalOutput);
        }
        else
        {
            return default(T);
        }
    }

    // TODO: maybe a CharsRef version for BYTE2
    /// <summary>
    /// Looks up the output for this input, or null if the input is not accepted
    /// </summary>
    public static T Get<T>(FST<T> fst, BytesRef input)
        where T : class
    {
        if (Asserts.Enabled && !(fst.metadata.inputType == FST.InputType.Byte1))
            throw new InvalidOperationException("fst.metadata.inputType==FST.INPUT_TYPE.BYTE1");
        FST.BytesReader fstReader = fst.GetBytesReader();
        // TODO: would be nice not to alloc this on every lookup
        FST.Arc<T> arc = fst.GetFirstArc(new FST.Arc<T>());
        // Accumulate output as we go
        T output = fst.Outputs.NoOutput;
        for (int i = 0; i < input.Length; i++)
        {
            if (fst.FindTargetArc(input.Bytes[i + input.Offset] & 0xFF, arc, arc, fstReader) == null)
            {
                return default(T);
            }

            output = fst.Outputs.Add(output, arc.Output);
        }

        if (arc.IsFinal)
        {
            return fst.Outputs.Add(output, arc.NextFinalOutput);
        }
        else
        {
            return default(T);
        }
    }

    /// <summary>
    /// Represents a path in TopNSearcher.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class FSTPath<T>
         where T : class
    {
        /// <summary>
        /// Holds the last arc appended to this path
        /// </summary>
        public FST.Arc<T> Arc;
        /// <summary>
        /// Holds cost plus any usage-specific output:
        /// </summary>
        public T Output;
        public readonly IntsRefBuilder Input;
        public readonly float Boost;
        public readonly string Context;
        // Custom int payload for consumers; the NRT suggester uses this to record if this path has
        // already enumerated a surface form
        public int Payload;
        internal FSTPath(T output, FST.Arc<T> arc, IntsRefBuilder input, float boost, string context, int payload)
        {
            this.Arc = new FST.Arc<T>().CopyFrom(arc);
            this.Output = output;
            this.Input = input;
            this.Boost = boost;
            this.Context = context;
            this.Payload = payload;
        }

        internal virtual FSTPath<T> NewPath(T output, IntsRefBuilder input)
        {
            return new FSTPath<T>(output, this.Arc, input, this.Boost, this.Context, this.Payload);
        }

        public override string ToString()
        {
            return "input=" + Input.Get() + " output=" + Output + " context=" + Context + " boost=" + JavaText.Format(Boost) + " payload=" + Payload;
        }
    }

    /// <summary>
    /// Compares first by the provided comparator, and then tie breaks by path.input.
    /// </summary>
    private record TieBreakByInputComparator<T>(IComparer<T> Comparator) : IComparer<FSTPath<T>>
         where T : class
    {
        public virtual int Compare(FSTPath<T> a, FSTPath<T> b)
        {
            int cmp = Comparator.Compare(a.Output, b.Output);
            if (cmp == 0)
            {
                return a.Input.Get().CompareTo(b.Input.Get());
            }
            else
            {
                return cmp;
            }
        }
    }

    /// <summary>
    /// Utility class to find top N shortest paths from start point(s).
    /// </summary>
    public class TopNSearcher<T>
        where T : class
    {
        private readonly FST<T> fst;
        private readonly FST.BytesReader bytesReader;
        private readonly int topN;
        private readonly int maxQueueDepth;
        private readonly FST.Arc<T> scratchArc = new FST.Arc<T>();
        private readonly IComparer<T> comparator;
        private readonly IComparer<FSTPath<T>> pathComparator;
        private PathQueue queue;

        // The open paths, the best first. Java has a TreeSet. An array needs no node for each path, and gives away the first and the last
        // without comparing them with the others.
        private sealed class PathQueue(IComparer<FSTPath<T>> comparator)
        {
            private FSTPath<T>[] paths = new FSTPath<T>[16];
            private int first;

            internal int Count { get; private set; }

            internal FSTPath<T> Last => paths[first + Count - 1];

            // A path that compares equal to one in the queue is left out
            internal void Add(FSTPath<T> path)
            {
                int end = first + Count;
                int at = first;
                for (int high = end; at < high;)
                {
                    int mid = (at + high) >>> 1;
                    int cmp = comparator.Compare(path, paths[mid]);
                    if (cmp == 0)
                    {
                        return;
                    }
                    else if (cmp < 0)
                    {
                        high = mid;
                    }
                    else
                    {
                        at = mid + 1;
                    }
                }

                if (first > 0 && (at - first <= end - at || end == paths.Length))
                {
                    Array.Copy(paths, first, paths, first - 1, at - first);
                    first--;
                    at--;
                }
                else
                {
                    if (end == paths.Length)
                    {
                        Array.Resize(ref paths, 2 * end);
                    }

                    Array.Copy(paths, at, paths, at + 1, end - at);
                }

                paths[at] = path;
                Count++;
            }

            internal FSTPath<T> PollFirst()
            {
                if (Count == 0)
                {
                    return null;
                }

                FSTPath<T> path = paths[first];
                paths[first] = null;
                Count--;
                first = Count == 0 ? 0 : first + 1;
                return path;
            }

            internal void RemoveLast()
            {
                Count--;
                paths[first + Count] = null;
            }
        }

        /// <summary>
        /// Creates an unbounded TopNSearcher
        /// </summary>
        /// <param name="fst">the <c>lucene.util.FST&lt;T&gt;.FST</c> to search on</param>
        /// <param name="topN">the number of top scoring entries to retrieve</param>
        /// <param name="maxQueueDepth">the maximum size of the queue of possible top entries</param>
        /// <param name="comparator">the comparator to select the top N</param>
        public TopNSearcher(FST<T> fst, int topN, int maxQueueDepth, IComparer<T> comparator) : this(fst, topN, maxQueueDepth, comparator, new TieBreakByInputComparator<T>(comparator))
        {
        }

        public TopNSearcher(FST<T> fst, int topN, int maxQueueDepth, IComparer<T> comparator, IComparer<FSTPath<T>> pathComparator)
        {
            this.fst = fst;
            this.bytesReader = fst.GetBytesReader();
            this.topN = topN;
            this.maxQueueDepth = maxQueueDepth;
            this.comparator = comparator;
            this.pathComparator = pathComparator;
            queue = new PathQueue(pathComparator);
        }

        // If back plus this arc is competitive then add to queue:
        protected virtual void AddIfCompetitive(FSTPath<T> path)
        {
            if (Asserts.Enabled && !(queue != null))
                throw new InvalidOperationException("queue!=null");
            if (queue.Count == maxQueueDepth)
            {
                FSTPath<T> bottom = queue.Last;
                int comp = pathComparator.Compare(path, bottom);
                if (comp > 0)
                {
                    // Doesn't compete
                    return;
                }
                else if (comp == 0)
                {
                    // Tie break by alpha sort on the input:
                    path.Input.Append(path.Arc.Label);
                    int cmp = bottom.Input.Get().CompareTo(path.Input.Get());
                    path.Input.Length = path.Input.Length - 1;
                    // We should never see dups:
                    if (Asserts.Enabled && !(cmp != 0))
                        throw new InvalidOperationException("cmp!=0");
                    if (cmp < 0)
                    {
                        // Doesn't compete
                        return;
                    }
                } // Competes
            }

            // else ... Queue isn't full yet, so any path we hit competes:
            // copy over the current input to the new input
            // and add the arc.label to the end
            IntsRefBuilder newInput = new IntsRefBuilder();
            newInput.CopyInts(path.Input.Get());
            newInput.Append(path.Arc.Label);
            T output = fst.Outputs.Add(path.Output, path.Arc.Output);
            FSTPath<T> newPath = path.NewPath(output, newInput);
            if (AcceptPartialPath(newPath))
            {
                queue.Add(newPath);
                if (queue.Count == maxQueueDepth + 1)
                {
                    queue.RemoveLast();
                }
            }
        }

        public virtual void AddStartPaths(FST.Arc<T> node, T startOutput, bool allowEmptyString, IntsRefBuilder input)
        {
            AddStartPaths(node, startOutput, allowEmptyString, input, 0, null, -1);
        }

        /// <summary>
        /// Adds all leaving arcs, including 'finished' arc, if the node is final, from this node into
        /// the queue.
        /// </summary>
        public virtual void AddStartPaths(FST.Arc<T> node, T startOutput, bool allowEmptyString, IntsRefBuilder input, float boost, string context, int payload)
        {
            // De-dup noOutput since it must be a singleton:
            if (startOutput.Equals(fst.Outputs.NoOutput))
            {
                startOutput = fst.Outputs.NoOutput;
            }

            FSTPath<T> path = new FSTPath<T>(startOutput, node, input, boost, context, payload);
            fst.ReadFirstTargetArc(node, path.Arc, bytesReader);
            // Bootstrap: find the min starting arc
            while (true)
            {
                if (allowEmptyString || path.Arc.Label != FST.EndLabel)
                {
                    AddIfCompetitive(path);
                }

                if (path.Arc.IsLast)
                {
                    break;
                }

                fst.ReadNextArc(path.Arc, bytesReader);
            }
        }

        public virtual TopResults<T> Search()
        {
            IList<Result<T>> results = new List<Result<T>>();
            FST.BytesReader fstReader = fst.GetBytesReader();
            T NO_OUTPUT = fst.Outputs.NoOutput;
            // TODO: we could enable FST to sorting arcs by weight
            // as it freezes... can easily do this on first pass
            // (w/o requiring rewrite)
            // TODO: maybe we should make an FST.INPUT_TYPE.BYTE0.5!?
            // (nibbles)
            int rejectCount = 0;
            // For each top N path:
            while (results.Count < topN)
            {
                FSTPath<T> path;
                if (queue == null)
                {
                    // Ran out of paths
                    break;
                }

                // Remove top path since we are now going to
                // pursue it:
                path = queue.PollFirst();
                if (path == null)
                {
                    // There were less than topN paths available:
                    break;
                }

                if (AcceptPartialPath(path) == false)
                {
                    continue;
                }

                if (path.Arc.Label == FST.EndLabel)
                {
                    // Empty string!
                    path.Input.Length = path.Input.Length - 1;
                    results.Add(new Result<T>(path.Input.Get(), path.Output));
                    continue;
                }

                if (results.Count == topN - 1 && maxQueueDepth == topN)
                {
                    // Last path -- don't bother w/ queue anymore:
                    queue = null;
                }

                // We take path and find its "0 output completion",
                // ie, just keep traversing the first arc with
                // noOutput that we can find, since this must lead
                // to the minimum path that completes from
                // path.arc.
                // For each input letter:
                while (true)
                {
                    if (fst.ReadOnlyTargetArc(path.Arc, fstReader))
                    {
                        path.Input.Append(path.Arc.Label);
                        if (AcceptPartialPath(path) == false)
                        {
                            break;
                        }

                        continue;
                    }

                    fst.ReadFirstTargetArc(path.Arc, path.Arc, fstReader);
                    // For each arc leaving this node:
                    bool foundZero = false;
                    bool arcCopyIsPending = false;
                    while (true)
                    {
                        // tricky: instead of comparing output == 0, we must
                        // express it via the comparator compare(output, 0) == 0
                        if (path.Arc.Output == NO_OUTPUT || comparator.Compare(NO_OUTPUT, path.Arc.Output) == 0)
                        {
                            if (queue == null)
                            {
                                foundZero = true;
                                break;
                            }
                            else if (!foundZero)
                            {
                                arcCopyIsPending = true;
                                foundZero = true;
                            }
                            else
                            {
                                AddIfCompetitive(path);
                            }
                        }
                        else if (queue != null)
                        {
                            AddIfCompetitive(path);
                        }

                        if (path.Arc.IsLast)
                        {
                            break;
                        }

                        if (arcCopyIsPending)
                        {
                            scratchArc.CopyFrom(path.Arc);
                            arcCopyIsPending = false;
                        }

                        fst.ReadNextArc(path.Arc, fstReader);
                    }

                    if (Asserts.Enabled && !foundZero)
                        throw new InvalidOperationException("foundZero");
                    if (queue != null && !arcCopyIsPending)
                    {
                        path.Arc.CopyFrom(scratchArc);
                    }

                    if (path.Arc.Label == FST.EndLabel)
                    {
                        // Add final output:
                        path.Output = fst.Outputs.Add(path.Output, path.Arc.Output);
                        if (AcceptResult(path))
                        {
                            results.Add(new Result<T>(path.Input.Get(), path.Output));
                        }
                        else
                        {
                            rejectCount++;
                        }

                        break;
                    }
                    else
                    {
                        path.Input.Append(path.Arc.Label);
                        path.Output = fst.Outputs.Add(path.Output, path.Arc.Output);
                        if (AcceptPartialPath(path) == false)
                        {
                            break;
                        }
                    }
                }
            }

            return new TopResults<T>(rejectCount + topN <= maxQueueDepth, results);
        }

        protected virtual bool AcceptResult(FSTPath<T> path)
        {
            return AcceptResult(path.Input.Get(), path.Output);
        }

        /// <summary>
        /// Override this to prevent considering a path before it's complete
        /// </summary>
        protected virtual bool AcceptPartialPath(FSTPath<T> path)
        {
            return true;
        }

        protected virtual bool AcceptResult(IntsRef input, T output)
        {
            return true;
        }
    }

    /// <summary>
    /// Holds a single input (IntsRef) + output, returned by <see cref="ShortestPaths">shortestPaths()</see>.
    /// </summary>
    public record Result<T>(IntsRef Input, T Output)
    {
    }

    /// <summary>
    /// Holds the results for a top N search using <see cref="TopNSearcher{T}"/>
    /// </summary>
    public sealed class TopResults<T> : IEnumerable<Result<T>>
    {
        /// <summary>
        /// <c>true</c> iff this is a complete result ie. if the specified queue size was large
        /// enough to find the complete list of results. This might be <c>false</c> if the <see cref="Lucene.Util.Fst.Util.TopNSearcher{T}"/> rejected too many results.
        /// </summary>
        public readonly bool IsComplete;
        /// <summary>
        /// The top results
        /// </summary>
        public readonly IList<Result<T>> TopN;
        internal TopResults(bool isComplete, IList<Result<T>> topN)
        {
            this.TopN = topN;
            this.IsComplete = isComplete;
        }

        public IEnumerator<Result<T>> GetEnumerator()
        {
            return TopN.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    /// <summary>
    /// Starting from node, find the top N min cost completions to a final node.
    /// </summary>
    public static TopResults<T> ShortestPaths<T>(FST<T> fst, FST.Arc<T> fromNode, T startOutput, IComparer<T> comparator, int topN, bool allowEmptyString)
        where T : class
    {
        // All paths are kept, so we can pass topN for
        // maxQueueDepth and the pruning is admissible:
        TopNSearcher<T> searcher = new TopNSearcher<T>(fst, topN, topN, comparator);
        // since this search is initialized with a single start node
        // it is okay to start with an empty input path here
        searcher.AddStartPaths(fromNode, startOutput, allowEmptyString, new IntsRefBuilder());
        return searcher.Search();
    }

    /// <summary>
    /// <para>
    /// Dumps an <c>FST</c> to a GraphViz's <c>dot</c> language description for visualization.
    /// Example of use:
    /// </para>
    /// <code>
    /// PrintWriter pw = new PrintWriter(&quot;out.dot&quot;);
    /// Util.toDot(fst, pw, true, true);
    /// pw.close();
    /// </code>
    /// <para>
    /// and then, from command line:
    /// </para>
    /// <code>
    /// dot -Tpng -o out.png out.dot
    /// </code>
    /// <para>
    /// Note: larger FSTs (a few thousand nodes) won't even render, don't bother.
    /// </para>
    /// </summary>
    /// <param name="sameRank">If <c>true</c>, the resulting <c>dot</c> file will try to order
    ///     states in layers of breadth-first traversal. This may mess up arcs, but makes the output
    ///     FST's structure a bit clearer.</param>
    /// <param name="labelStates">If <c>true</c> states will have labels equal to their offsets in their
    ///     binary format. Expands the graph considerably.</param>
    /// <seealso href="http://www.graphviz.org/">graphviz project</seealso>
    public static void ToDot<T>(FST<T> fst, TextWriter @out, bool sameRank, bool labelStates)
        where T : class
    {
        string expandedNodeColor = "blue";
        // This is the start arc in the automaton (from the epsilon state to the first state
        // with outgoing transitions.
        FST.Arc<T> startArc = fst.GetFirstArc(new FST.Arc<T>());
        // A queue of transitions to consider for the next level.
        IList<FST.Arc<T>> thisLevelQueue = new List<FST.Arc<T>>();
        // A queue of transitions to consider when processing the next level.
        IList<FST.Arc<T>> nextLevelQueue = new List<FST.Arc<T>>();
        nextLevelQueue.Add(startArc);
        // System.out.println("toDot: startArc: " + startArc);
        // A list of states on the same level (for ranking).
        IntArrayList sameLevelStates = new IntArrayList();
        // A bitset of already seen states (target offset).
        JavaBitSet seen = new JavaBitSet();
        seen.Set((int)startArc.Target);
        // Shape for states.
        string stateShape = "circle";
        string finalStateShape = "doublecircle";
        // Emit DOT prologue.
        @out.Write("digraph FST {\n");
        @out.Write("  rankdir = LR; splines=true; concentrate=true; ordering=out; ranksep=2.5; \n");
        if (!labelStates)
        {
            @out.Write("  node [shape=circle, width=.2, height=.2, style=filled]\n");
        }

        EmitDotState(@out, "initial", "point", "white", "");
        T NO_OUTPUT = fst.Outputs.NoOutput;
        FST.BytesReader r = fst.GetBytesReader();
        {
            string stateColor;
            if (fst.IsExpandedTarget(startArc, r))
            {
                stateColor = expandedNodeColor;
            }
            else
            {
                stateColor = null;
            }

            bool isFinal;
            T finalOutput;
            if (startArc.IsFinal)
            {
                isFinal = true;
                finalOutput = startArc.NextFinalOutput == NO_OUTPUT ? default(T) : startArc.NextFinalOutput;
            }
            else
            {
                isFinal = false;
                finalOutput = default(T);
            }

            EmitDotState(@out, Convert.ToString(startArc.Target, CultureInfo.InvariantCulture), isFinal ? finalStateShape : stateShape, stateColor, finalOutput == null ? "" : fst.Outputs.OutputToString(finalOutput));
        }

        @out.Write("  initial -> " + startArc.Target + "\n");
        int level = 0;
        while (!nextLevelQueue.IsEmpty())
        {
            // we could double buffer here, but it doesn't matter probably.
            // System.out.println("next level=" + level);
            thisLevelQueue.AddAll(nextLevelQueue);
            nextLevelQueue.Clear();
            level++;
            @out.Write("\n  // Transitions and states at level: " + level + "\n");
            while (!thisLevelQueue.IsEmpty())
            {
                FST.Arc<T> arc = thisLevelQueue.Remove(thisLevelQueue.Count - 1);
                // System.out.println("  pop: " + arc);
                if (FST.TargetHasArcs(arc))
                {
                    long node = arc.Target;
                    fst.ReadFirstRealTargetArc(arc.Target, arc, r);
                    while (true)
                    {
                        // System.out.println("  cycle arc=" + arc);
                        // Emit the unseen state and add it to the queue for the next level.
                        if (arc.Target >= 0 && !seen[(int)arc.Target])
                        {
                            /*
                             boolean isFinal = false;
                             T finalOutput = null;
                             FST<T>.readFirstTargetArc(arc, scratchArc);
                             if (scratchArc.IsFinal && FST<T>.targetHasArcs(scratchArc)) {
                             // target is final
                             isFinal = true;
                             finalOutput = scratchArc.output == noOutput ? null : scratchArc.output;
                             System.out.println("dot hit final label=" + (char) scratchArc.label);
                             }
                             */
                            string stateColor;
                            if (fst.IsExpandedTarget(arc, r))
                            {
                                stateColor = expandedNodeColor;
                            }
                            else
                            {
                                stateColor = null;
                            }

                            string finalOutput;
                            if (arc.NextFinalOutput != null && arc.NextFinalOutput != NO_OUTPUT)
                            {
                                finalOutput = fst.Outputs.OutputToString(arc.NextFinalOutput);
                            }
                            else
                            {
                                finalOutput = "";
                            }

                            EmitDotState(@out, Convert.ToString(arc.Target, CultureInfo.InvariantCulture), stateShape, stateColor, finalOutput);
                            // To see the node address, use this instead:
                            // emitDotState(out, Integer.toString(arc.target), stateShape, stateColor,
                            // String.valueOf(arc.target));
                            seen.Set((int)arc.Target);
                            nextLevelQueue.Add(new FST.Arc<T>().CopyFrom(arc));
                            sameLevelStates.Add((int)arc.Target);
                        }

                        string outs;
                        if (arc.Output != NO_OUTPUT)
                        {
                            outs = "/" + fst.Outputs.OutputToString(arc.Output);
                        }
                        else
                        {
                            outs = "";
                        }

                        if (!FST.TargetHasArcs(arc) && arc.IsFinal && arc.NextFinalOutput != NO_OUTPUT)
                        {
                            // Tricky special case: sometimes, due to
                            // pruning, the builder can [sillily] produce
                            // an FST with an arc into the final end state
                            // (-1) but also with a next final output; in
                            // this case we pull that output up onto this
                            // arc
                            outs = outs + "/[" + fst.Outputs.OutputToString(arc.NextFinalOutput) + "]";
                        }

                        string arcColor;
                        if (arc.Flag(FST.BitTargetNext))
                        {
                            arcColor = "red";
                        }
                        else
                        {
                            arcColor = "black";
                        }

                        if (Asserts.Enabled && !(arc.Label != FST.EndLabel))
                            throw new InvalidOperationException("arc.Label()!=FST.END_LABEL");
                        @out.Write("  " + node + " -> " + arc.Target + " [label=\"" + PrintableLabel(arc.Label) + outs + "\"" + (arc.IsFinal ? " style=\"bold\"" : "") + " color=\"" + arcColor + "\"]\n");
                        // Break the loop if we're on the last arc of this state.
                        if (arc.IsLast)
                        {
                            // System.out.println("    break");
                            break;
                        }

                        fst.ReadNextRealArc(arc, r);
                    }
                }
            }

            // Emit state ranking information.
            if (sameRank && sameLevelStates.Count() > 1)
            {
                @out.Write("  {rank=same; ");
                foreach (IntCursor state in sameLevelStates)
                {
                    @out.Write(state.value + "; ");
                }

                @out.Write(" }\n");
            }

            sameLevelStates.Clear();
        }

        // Emit terminating state (always there anyway).
        @out.Write("  -1 [style=filled, color=black, shape=doublecircle, label=\"\"]\n\n");
        @out.Write("  {rank=sink; -1 }\n");
        @out.Write("}\n");
        @out.Flush();
    }

    /// <summary>
    /// Emit a single state in the <c>dot</c> language.
    /// </summary>
    private static void EmitDotState(TextWriter @out, string name, string shape, string color, string label)
    {
        @out.Write("  " + name + " [" + (shape != null ? "shape=" + shape : "") + " " + (color != null ? "color=" + color : "") + " " + (label != null ? "label=\"" + label + "\"" : "label=\"\"") + " " + "]\n");
    }

    /// <summary>
    /// Ensures an arc's label is indeed printable (dot uses US-ASCII).
    /// </summary>
    private static string PrintableLabel(int label)
    {
        // Any ordinary ascii character, except for " or \, are
        // printed as the character; else, as a hex string:
        if (label >= 0x20 && label <= 0x7d && label != 0x22 && label != 0x5c)
        {
            // " OR \
            return checked((char)label).ToString();
        }

        return "0x" + Integer.ToHexString(label);
    }

    /// <summary>
    /// Just maps each UTF16 unit (char) to the ints in an IntsRef.
    /// </summary>
    public static IntsRef ToUTF16(string s, IntsRefBuilder scratch)
    {
        int charLimit = s.Length;
        scratch.Length = charLimit;
        scratch.GrowNoCopy(charLimit);
        for (int idx = 0; idx < charLimit; idx++)
        {
            scratch.SetIntAt(idx, s.CharAt(idx));
        }

        return scratch.Get();
    }

    /// <summary>
    /// Decodes the Unicode codepoints from the provided characters and places them in the provided
    /// scratch IntsRef, which must not be null, returning it.
    /// </summary>
    public static IntsRef ToUTF32(ReadOnlySpan<char> s, IntsRefBuilder scratch)
    {
        int charIdx = 0;
        int intIdx = 0;
        int charLimit = s.Length;
        while (charIdx < charLimit)
        {
            scratch.Grow(intIdx + 1);
            int utf32 = Character.CodePointAt(s, charIdx);
            scratch.SetIntAt(intIdx, utf32);
            charIdx += Character.CharCount(utf32);
            intIdx++;
        }

        scratch.Length = intIdx;
        return scratch.Get();
    }

    /// <summary>
    /// Decodes the Unicode codepoints from the provided char[] and places them in the provided scratch
    /// IntsRef, which must not be null, returning it.
    /// </summary>
    public static IntsRef ToUTF32(char[] s, int offset, int length, IntsRefBuilder scratch)
    {
        int charIdx = offset;
        int intIdx = 0;
        int charLimit = offset + length;
        while (charIdx < charLimit)
        {
            scratch.Grow(intIdx + 1);
            int utf32 = Character.CodePointAt(s, charIdx, charLimit);
            scratch.SetIntAt(intIdx, utf32);
            charIdx += Character.CharCount(utf32);
            intIdx++;
        }

        scratch.Length = intIdx;
        return scratch.Get();
    }

    /// <summary>
    /// Just takes unsigned byte values from the BytesRef and converts into an IntsRef.
    /// </summary>
    public static IntsRef ToIntsRef(BytesRef input, IntsRefBuilder scratch)
    {
        scratch.GrowNoCopy(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            scratch.SetIntAt(i, input.Bytes[i + input.Offset] & 0xFF);
        }

        scratch.Length = input.Length;
        return scratch.Get();
    }

    /// <summary>
    /// Just converts IntsRef to BytesRef; you must ensure the int values fit into a byte.
    /// </summary>
    public static BytesRef ToBytesRef(IntsRef input, BytesRefBuilder scratch)
    {
        scratch.GrowNoCopy(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            int value = input.Ints[i + input.Offset];
            // NOTE: we allow -128 to 255
            if (Asserts.Enabled && !(value >= byte.MinValue && value <= 255))
                throw new InvalidOperationException("value " + value + " doesn't fit into byte");
            scratch.SetByteAt(i, (byte)value);
        }

        scratch.Length = input.Length;
        return scratch.Get();
    }

    // Uncomment for debugging:
    /*
     public static <T> void dotToFile(FST<T> fst, String filePath) throws IOException {
     Writer w = new OutputStreamWriter(new FileOutputStream(filePath));
     toDot(fst, w, true, true);
     w.close();
     }
     */
    /// <summary>
    /// Reads the first arc greater or equal than the given label into the provided arc in place and
    /// returns it iff found, otherwise return <c>null</c>.
    /// </summary>
    /// <param name="label">the label to ceil on</param>
    /// <param name="fst">the fst to operate on</param>
    /// <param name="follow">the arc to follow reading the label from</param>
    /// <param name="arc">the arc to read into in place</param>
    /// <param name="in">the fst's <see cref="Lucene.Util.Fst.FST.BytesReader"/></param>
    public static FST.Arc<T> ReadCeilArc<T>(int label, FST<T> fst, FST.Arc<T> follow, FST.Arc<T> arc, FST.BytesReader @in)
        where T : class
    {
        if (label == FST.EndLabel)
        {
            return FST<T>.ReadEndArc(follow, arc);
        }

        if (!FST.TargetHasArcs(follow))
        {
            return null;
        }

        fst.ReadFirstTargetArc(follow, arc, @in);
        if (arc.BytesPerArc != 0 && arc.Label != FST.EndLabel)
        {
            if (arc.NodeFlags == FST.ArcsForDirectAddressing)
            {
                // Fixed length arcs in a direct addressing node.
                int targetIndex = label - arc.Label;
                if (targetIndex >= arc.NumArcs)
                {
                    return null;
                }
                else if (targetIndex < 0)
                {
                    return arc;
                }
                else
                {
                    if (FST.Arc<T>.BitTable.IsBitSet(targetIndex, arc, @in))
                    {
                        fst.ReadArcByDirectAddressing(arc, @in, targetIndex);
                        if (Asserts.Enabled && !(arc.Label == label))
                            throw new InvalidOperationException("arc.Label()==label");
                    }
                    else
                    {
                        int ceilIndex = FST.Arc<T>.BitTable.NextBitSet(targetIndex, arc, @in);
                        if (Asserts.Enabled && !(ceilIndex != -1))
                            throw new InvalidOperationException("ceilIndex!=-1");
                        fst.ReadArcByDirectAddressing(arc, @in, ceilIndex);
                        if (Asserts.Enabled && !(arc.Label > label))
                            throw new InvalidOperationException("arc.Label()>label");
                    }

                    return arc;
                }
            }
            else if (arc.NodeFlags == FST.ArcsForContinuous)
            {
                int targetIndex = label - arc.Label;
                if (targetIndex >= arc.NumArcs)
                {
                    return null;
                }
                else if (targetIndex < 0)
                {
                    return arc;
                }
                else
                {
                    fst.ReadArcByContinuous(arc, @in, targetIndex);
                    if (Asserts.Enabled && !(arc.Label == label))
                        throw new InvalidOperationException("arc.Label()==label");
                    return arc;
                }
            }

            // Fixed length arcs in a binary search node.
            int idx = BinarySearch(fst, arc, label);
            if (idx >= 0)
            {
                return fst.ReadArcByIndex(arc, @in, idx);
            }

            idx = -1 - idx;
            if (idx == arc.NumArcs)
            {
                // DEAD END!
                return null;
            }

            return fst.ReadArcByIndex(arc, @in, idx);
        }

        // Variable length arcs in a linear scan list,
        // or special arc with label == FST<T>.EndLabel.
        fst.ReadFirstRealTargetArc(follow.Target, arc, @in);
        while (true)
        {
            // System.out.println("  non-bs cycle");
            if (arc.Label >= label)
            {
                // System.out.println("    found!");
                return arc;
            }
            else if (arc.IsLast)
            {
                return null;
            }
            else
            {
                fst.ReadNextRealArc(arc, @in);
            }
        }
    }

    /// <summary>
    /// Perform a binary search of Arcs encoded as a packed array
    /// </summary>
    /// <param name="fst">the FST from which to read</param>
    /// <param name="arc">the starting arc; sibling arcs greater than this will be searched. Usually the first
    ///     arc in the array.</param>
    /// <param name="targetLabel">the label to search for</param>
    /// <remarks>"&gt;the output type of the FST</remarks>
    /// <returns>the index of the Arc having the target label, or if no Arc has the matching label,
    ///     <c>-1 - idx)</c>, where <c>idx</c> is the index of the Arc with the next highest label,
    ///     or the total number of arcs if the target label exceeds the maximum.</returns>
    /// <exception cref="IOException">when the FST reader does</exception>
    internal static int BinarySearch<T>(FST<T> fst, FST.Arc<T> arc, int targetLabel)
        where T : class
    {
        if (Asserts.Enabled && !(arc.NodeFlags == FST.ArcsForBinarySearch))
            throw new InvalidOperationException("Arc is not encoded as packed array for binary search (nodeFlags=" + arc.NodeFlags + ")");
        FST.BytesReader @in = fst.GetBytesReader();
        int low = arc.ArcIdx;
        int mid;
        int high = arc.NumArcs - 1;
        while (low <= high)
        {
            mid = (low + high) >>> 1;
            @in.Position = arc.PosArcsStart;
            @in.SkipBytes((long)arc.BytesPerArc * mid + 1);
            int midLabel = fst.ReadLabel(@in);
            int cmp = midLabel - targetLabel;
            if (cmp < 0)
            {
                low = mid + 1;
            }
            else if (cmp > 0)
            {
                high = mid - 1;
            }
            else
            {
                return mid;
            }
        }

        return -1 - low;
    }
}
