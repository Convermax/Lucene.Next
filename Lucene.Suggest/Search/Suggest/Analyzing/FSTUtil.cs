using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;

namespace Lucene.Search.Suggest.Analyzing;

// TODO: move to core?  nobody else uses it yet though...

/// <summary>
/// Exposes a utility method to enumerate all paths intersecting an <see cref="Automaton"/> with an <see cref="FST"/>.
/// </summary>
public class FSTUtil
{
    private FSTUtil()
    {
    }

    /// <summary>
    /// Holds a pair (automaton, fst) of states and accumulated output in the intersected machine.
    /// </summary>
    /// <param name="State">Node in the automaton where path ends:</param>
    /// <param name="FstNode">Node in the FST where path ends:</param>
    /// <param name="Output">Output of the path so far:</param>
    /// <param name="Input">Input of the path so far:</param>
    public record Path<T>(int State, FST.Arc<T> FstNode, T Output, IntsRefBuilder Input)
        where T : class
    {
    }

    /// <summary>
    /// Enumerates all minimal prefix paths in the automaton that also intersect the FST, accumulating
    /// the FST end node and output for each path.
    /// </summary>
    public static IList<Path<T>> IntersectPrefixPaths<T>(Automaton a, FST<T> fst)
        where T : class
    {
        if (Asserts.Enabled && !a.IsDeterministic)
            throw new InvalidOperationException("a.IsDeterministic");
        IList<Path<T>> queue = new List<Path<T>>();
        IList<Path<T>> endNodes = new List<Path<T>>();
        if (a.NumStates == 0)
        {
            return endNodes;
        }

        queue.Add(new Path<T>(0, fst.GetFirstArc(new FST.Arc<T>()), fst.Outputs.NoOutput, new IntsRefBuilder()));
        FST.Arc<T> scratchArc = new FST.Arc<T>();
        FST.BytesReader fstReader = fst.GetBytesReader();

        Transition t = new Transition();

        while (queue.Count != 0)
        {
            Path<T> path = queue.Remove(queue.Count - 1);
            if (a.IsAccept(path.State))
            {
                endNodes.Add(path);
                // we can stop here if we accept this path,
                // we accept all further paths too
                continue;
            }

            IntsRefBuilder currentInput = path.Input;
            int count = a.InitTransition(path.State, t);
            for (int i = 0; i < count; i++)
            {
                a.GetNextTransition(t);
                int min = t.Min;
                int max = t.Max;
                if (min == max)
                {
                    FST.Arc<T> nextArc = fst.FindTargetArc(t.Min, path.FstNode, scratchArc, fstReader);
                    if (nextArc != null)
                    {
                        IntsRefBuilder newInput = new IntsRefBuilder();
                        newInput.CopyInts(currentInput.Get());
                        newInput.Append(t.Min);
                        queue.Add(new Path<T>(t.Dest, new FST.Arc<T>().CopyFrom(nextArc), fst.Outputs.Add(path.Output, nextArc.Output), newInput));
                    }
                }
                else
                {
                    // TODO: if this transition's TO state is accepting, and
                    // it accepts the entire range possible in the FST (ie. 0 to 255),
                    // we can simply use the prefix as the accepted state instead of
                    // looking up all the ranges and terminate early
                    // here.  This just shifts the work from one queue
                    // (this one) to another (the completion search
                    // done in AnalyzingSuggester).
                    FST.Arc<T> nextArc = Lucene.Util.Fst.Util.ReadCeilArc(min, fst, path.FstNode, scratchArc, fstReader);
                    while (nextArc != null && nextArc.Label <= max)
                    {
                        if (Asserts.Enabled && !(nextArc.Label <= max))
                            throw new InvalidOperationException("nextArc.Label<=max");
                        if (Asserts.Enabled && !(nextArc.Label >= min))
                            throw new InvalidOperationException(nextArc.Label + " " + min);
                        IntsRefBuilder newInput = new IntsRefBuilder();
                        newInput.CopyInts(currentInput.Get());
                        newInput.Append(nextArc.Label);
                        queue.Add(new Path<T>(t.Dest, new FST.Arc<T>().CopyFrom(nextArc), fst.Outputs.Add(path.Output, nextArc.Output), newInput));
                        int label = nextArc.Label; // used in assert
                        nextArc = nextArc.IsLast ? null : fst.ReadNextRealArc(nextArc, fstReader);
                        if (Asserts.Enabled && !(nextArc == null || label < nextArc.Label))
                            throw new InvalidOperationException("last: " + label + " next: " + nextArc.Label);
                    }
                }
            }
        }

        return endNodes;
    }
}
