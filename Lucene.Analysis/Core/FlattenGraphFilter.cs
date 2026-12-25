using Lucene.Analysis.TokenAttributes;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Analysis.Core;

/// <summary>
/// <para>
/// Converts an incoming graph token stream, such as one from <see cref="Lucene.Analysis.Synonym.SynonymGraphFilter"/>, into a flat
/// form so that all nodes form a single linear chain with no side paths. Every path through the
/// graph touches every node. This is necessary when indexing a graph token stream, because the index
/// does not save <see cref="IPositionLengthAttribute"/> and so it cannot preserve the graph structure.
/// However, at search time, query parsers can correctly handle the graph and this token filter
/// should <b>not</b> be used.
/// </para>
/// <para>
/// If the graph was not already flat to start, this is likely a lossy process, i.e. it will often
/// cause the graph to accept token sequences it should not, and to reject token sequences it should
/// not.
/// </para>
/// <para>
/// However, when applying synonyms during indexing, this is necessary because Lucene already does
/// not index a graph and so the indexing process is already lossy (it ignores the <see cref="IPositionLengthAttribute"/>).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FlattenGraphFilter : TokenFilter
{
    /// <summary>
    /// Holds all tokens leaving a given input position.
    /// </summary>
    private sealed class InputNode : RollingBuffer.IResettable
    {
        internal readonly IList<AttributeSource.State> tokens = new List<AttributeSource.State>();
        /// <summary>
        /// Our input node, or -1 if we haven't been assigned yet
        /// </summary>
        internal int node = -1;
        /// <summary>
        /// Maximum to input node for all tokens leaving here; we use this to know when we can freeze.
        /// </summary>
        internal int maxToNode = -1;
        /// <summary>
        /// Minimum to input node for all tokens leaving here; we use this to check if holes exist.
        /// </summary>
        internal int minToNode = int.MaxValue;
        /// <summary>
        /// Where we currently map to; this changes (can only increase as we see more input tokens),
        /// until we are finished with this position.
        /// </summary>
        internal int outputNode = -1;
        /// <summary>
        /// Which token (index into <c>Tokens</c>) we will next output.
        /// </summary>
        internal int nextOut;
        public void Reset()
        {
            tokens.Clear();
            node = -1;
            outputNode = -1;
            maxToNode = -1;
            minToNode = int.MaxValue;
            nextOut = 0;
        }
    }

    /// <summary>
    /// Gathers merged input positions into a single output position, only for the current "frontier"
    /// of nodes we've seen but can't yet output because they are not frozen.
    /// </summary>
    private sealed class OutputNode : RollingBuffer.IResettable
    {
        internal readonly IntArrayList inputNodes = new IntArrayList();
        /// <summary>
        /// Node ID for this output, or -1 if we haven't been assigned yet.
        /// </summary>
        internal int node = -1;
        /// <summary>
        /// Which input node (index into <c>InputNodes</c>) we will next output.
        /// </summary>
        internal int nextOut;
        /// <summary>
        /// Start offset of tokens leaving this node.
        /// </summary>
        internal int startOffset = -1;
        /// <summary>
        /// End offset of tokens arriving to this node.
        /// </summary>
        internal int endOffset = -1;
        public void Reset()
        {
            inputNodes.Clear();
            node = -1;
            nextOut = 0;
            startOffset = -1;
            endOffset = -1;
        }
    }

    private readonly RollingBuffer<InputNode> inputNodes = new AnonymousRollingBuffer();
    private sealed class AnonymousRollingBuffer : RollingBuffer<InputNode>
    {
        public AnonymousRollingBuffer() : base(NewInstance)
        {
        }

        internal static new InputNode NewInstance()
        {
            return new InputNode();
        }
    }

    private readonly RollingBuffer<OutputNode> outputNodes = new AnonymousRollingBuffer1();
    private sealed class AnonymousRollingBuffer1 : RollingBuffer<OutputNode>
    {
        public AnonymousRollingBuffer1() : base(NewInstance)
        {
        }

        internal static new OutputNode NewInstance()
        {
            return new OutputNode();
        }
    }

    private readonly IPositionIncrementAttribute posIncAtt;
    private readonly IPositionLengthAttribute posLenAtt;
    private readonly IOffsetAttribute offsetAtt;
    /// <summary>
    /// Which input node the last seen token leaves from
    /// </summary>
    private int inputFrom;
    /// <summary>
    /// We are currently releasing tokens leaving from this output node
    /// </summary>
    private int outputFrom;
    private bool done;
    private int lastOutputFrom;
    private int finalOffset;
    private int finalPosInc;
    private int maxLookaheadUsed;
    private int lastStartOffset;
    public FlattenGraphFilter(TokenStream @in) : base(@in)
    {
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAtt = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
    }

    private bool ReleaseBufferedToken()
    {
        // We only need the while loop (retry) if we have a hole (an output node that has no tokens
        // leaving):
        while (outputFrom < outputNodes.GetMaxPos())
        {
            OutputNode output = outputNodes[outputFrom];
            if (output.inputNodes.IsEmpty())
            {
                // No tokens arrived to this node, which happens for the first node
                // after a hole:
                // System.out.println("    skip empty outputFrom=" + outputFrom);
                outputFrom++;
                continue;
            }

            int maxToNode = -1;
            foreach (IntCursor inputNodeID in output.inputNodes)
            {
                InputNode inputNode = inputNodes[inputNodeID.value];
                if (Asserts.Enabled && !(inputNode.outputNode == outputFrom))
                    throw new InvalidOperationException("inputNode.outputNode==outputFrom");
                maxToNode = Math.Max(maxToNode, inputNode.maxToNode);
            }

            // System.out.println("  release maxToNode=" + maxToNode + " vs inputFrom=" + inputFrom);
            // TODO: we could shrink the frontier here somewhat if we
            // always output posLen=1 as part of our "sausagizing":
            if (maxToNode <= inputFrom || done)
            {
                // System.out.println("  output node merged these inputs: " + output.inputNodes);
                // These tokens are now frozen
                if (Asserts.Enabled && !(output.nextOut < output.inputNodes.Size()))
                    throw new InvalidOperationException("output.nextOut=" + output.nextOut + " vs output.inputNodes.size()=" + output.inputNodes.Size());
                InputNode inputNode = inputNodes[output.inputNodes[output.nextOut]];
                if (done && inputNode.tokens.IsEmpty() && outputFrom >= outputNodes.GetMaxPos())
                {
                    return false;
                }

                if (inputNode.tokens.IsEmpty())
                {
                    if (Asserts.Enabled && !(inputNode.nextOut == 0))
                        throw new InvalidOperationException("inputNode.nextOut==0");
                    // Hole dest nodes should never be merged since 1) we always
                    // assign them to a new output position, and 2) since they never
                    // have arriving tokens they cannot be pushed. Skip them but don't free
                    // input until all are checked.
                    // Related tests testAltPathLastStepLongHole, testAltPathLastStepHoleFollowedByHole,
                    // testAltPathLastStepHoleWithoutEndToken
                    if (output.inputNodes.Size() > 1)
                    {
                        output.nextOut++;
                        if (output.nextOut < output.inputNodes.Size())
                        {
                            continue;
                        }
                    }

                    // Don't free from a hole src. Since no edge leaves here bookkeeping may be incorrect.
                    // Later output nodes may point to earlier input nodes. So we don't want to free them yet.
                    FreeBefore(output);
                    continue;
                }

                if (Asserts.Enabled && !(inputNode.nextOut < inputNode.tokens.Count))
                    throw new InvalidOperationException("inputNode.nextOut<inputNode.tokens.Count");
                RestoreState(inputNode.tokens[inputNode.nextOut]);
                // Correct posInc
                if (Asserts.Enabled && !(outputFrom >= lastOutputFrom))
                    throw new InvalidOperationException("outputFrom>=lastOutputFrom");
                posIncAtt.SetPositionIncrement(outputFrom - lastOutputFrom);
                int toInputNodeID = inputNode.node + posLenAtt.GetPositionLength();
                InputNode toInputNode = inputNodes[toInputNodeID];
                // Correct posLen
                if (Asserts.Enabled && !(toInputNode.outputNode > outputFrom))
                    throw new InvalidOperationException("toInputNode.outputNode>outputFrom");
                posLenAtt.SetPositionLength(toInputNode.outputNode - outputFrom);
                lastOutputFrom = outputFrom;
                inputNode.nextOut++;
                OutputNode outputEndNode = outputNodes[toInputNode.outputNode];
                // Correct offsets
                // This is a bit messy; we must do this so offset don't go backwards,
                // which would otherwise happen if the replacement has more tokens
                // than the input:
                int startOffset = Math.Max(lastStartOffset, output.startOffset);
                // We must do this in case the incoming tokens have broken offsets:
                int endOffset = Math.Max(startOffset, outputEndNode.endOffset);
                offsetAtt.SetOffset(startOffset, endOffset);
                lastStartOffset = startOffset;
                if (inputNode.nextOut == inputNode.tokens.Count)
                {
                    output.nextOut++;
                    if (output.nextOut == output.inputNodes.Size())
                    {
                        FreeBefore(output);
                    }
                }

                return true;
            }
            else
            {
                return false;
            }
        }

        // System.out.println("    break false");
        return false;
    }

    /// <summary>
    /// Free inputs nodes before the minimum input node for the given output.
    /// </summary>
    /// <param name = "output">target output node</param>
    private void FreeBefore(OutputNode output)
    {
        /* We've released all the tokens that end at the current output, so free all output nodes before this.
         Input nodes are more complex. The second shingled tokens with alternate paths can appear later in the output graph
         than some of their alternate path tokens. Because of this case we can only free from the minimum because
         the minimum node will have come from before the second shingled token.
         This means we have to hold onto input nodes whose tokens get stacked on previous nodes until
         we've completely passed those inputs.
         Related tests testShingledGap, testShingledGapWithHoles
         */
        outputFrom++;
        int freeBefore = output.inputNodes.Stream().Min().OrElseThrow();
        // This will catch a node being freed early if it is input to the next output.
        // Could a freed early node be input to a later output?
        if (Asserts.Enabled && !outputNodes[outputFrom].inputNodes.Stream().NoneMatch((n) => freeBefore > n))
            throw new InvalidOperationException("FreeBefore " + freeBefore + " will free in use nodes");
        inputNodes.FreeBefore(freeBefore);
        outputNodes.FreeBefore(outputFrom);
    }

    public override bool IncrementToken()
    {
        while (true)
        {
            if (ReleaseBufferedToken())
            {
                // retOutputFrom += posIncAtt.getPositionIncrement();
                // System.out.println("    return buffered: " + termAtt + " " + retOutputFrom + "-" +
                // (retOutputFrom + posLenAtt.getPositionLength()));
                // printStates();
                return true;
            }
            else if (done)
            {
                // System.out.println("    done, return false");
                return false;
            }

            if (input.IncrementToken())
            {
                // Input node this token leaves from:
                int positionIncrement = posIncAtt.GetPositionIncrement();
                inputFrom += positionIncrement;
                int startOffset = offsetAtt.StartOffset();
                int endOffset = offsetAtt.EndOffset();
                // Input node this token goes to:
                int inputTo = inputFrom + posLenAtt.GetPositionLength();
                InputNode src = inputNodes[inputFrom];
                if (src.node == -1)
                {
                    RecoverFromHole(src, startOffset, positionIncrement);
                }
                else
                {
                    OutputNode outSrc = outputNodes[src.outputNode];
                    /* If positionIncrement > 1 and the position we're incrementing from doesn't come to the current node we've crossed a hole.
                     * The long edge will point too far back and not account for the holes unless it gets fixed.
                     * example:
                     *  _____abc______
                     * |              |
                     * |              V
                     * O-a->O- ->O- ->O-d->O
                     *
                     * A long edge may have already made this fix though, if src is more than 1 position ahead in the output there's no additional work to do
                     * example:
                     *  _____abc______
                     * |    ....bc....|
                     * |    .        VV
                     * O-a->O- ->O- ->O-d->O
                     */
                    if (positionIncrement > 1 && src.outputNode - inputNodes[inputFrom - positionIncrement].outputNode <= 1 && inputNodes[inputFrom - positionIncrement].minToNode != inputFrom)
                    {
                        /* If there was a hole at the end of an alternate path then the input and output nodes
                         * have been created,
                         * but the offsets and increments have not been maintained correctly. Here we go back
                         * and fix them.
                         * Related test testAltPathLastStepHole
                         * The last node in the alt path didn't arrive to remove this reference.
                         */
                        if (Asserts.Enabled && !inputNodes[inputFrom].tokens.IsEmpty())
                            throw new InvalidOperationException("about to remove non empty edge");
                        outSrc.inputNodes.RemoveElement(inputFrom);
                        src.outputNode = -1;
                        int prevEndOffset = outSrc.endOffset;
                        outSrc = RecoverFromHole(src, startOffset, positionIncrement);
                        outSrc.endOffset = prevEndOffset;
                    }

                    if (outSrc.startOffset == -1 || startOffset > outSrc.startOffset)
                    {
                        // "shrink wrap" the offsets so the original tokens (with most
                        // restrictive offsets) win:
                        outSrc.startOffset = Math.Max(startOffset, outSrc.startOffset);
                    }
                }

                // Buffer this token:
                src.tokens.Add(CaptureState());
                src.maxToNode = Math.Max(src.maxToNode, inputTo);
                src.minToNode = Math.Min(src.minToNode, inputTo);
                maxLookaheadUsed = Math.Max(maxLookaheadUsed, inputNodes.GetBufferSize());
                InputNode dest = inputNodes[inputTo];
                if (dest.node == -1)
                {
                    // Common case: first time a token is arriving to this input position:
                    dest.node = inputTo;
                }

                // Always number output nodes sequentially:
                int outputEndNode = src.outputNode + 1;
                if (outputEndNode > dest.outputNode)
                {
                    if (dest.outputNode != -1)
                    {
                        bool removed = outputNodes[dest.outputNode].inputNodes.RemoveElement(inputTo);
                        if (Asserts.Enabled && !removed)
                            throw new InvalidOperationException("removed");
                    }

                    // System.out.println("    increase output node: " + dest.outputNode + " vs " +
                    // outputEndNode);
                    outputNodes[outputEndNode].inputNodes.Add(inputTo);
                    dest.outputNode = outputEndNode;
                    // Since all we ever do is merge incoming nodes together, and then renumber
                    // the merged nodes sequentially, we should only ever assign smaller node
                    // numbers:
                    if (Asserts.Enabled && !(outputEndNode <= inputTo))
                        throw new InvalidOperationException("outputEndNode=" + outputEndNode + " vs inputTo=" + inputTo);
                }

                OutputNode outDest = outputNodes[dest.outputNode];
                // "shrink wrap" the offsets so the original tokens (with most
                // restrictive offsets) win:
                if (outDest.endOffset == -1 || endOffset < outDest.endOffset)
                {
                    outDest.endOffset = endOffset;
                }
            }
            else
            {
                // System.out.println("  got false from input");
                input.End();
                finalPosInc = posIncAtt.GetPositionIncrement();
                finalOffset = offsetAtt.EndOffset();
                done = true; // Don't return false here: we need to force release any buffered tokens now
            }
        }
    }

    private OutputNode RecoverFromHole(InputNode src, int startOffset, int posinc)
    {
        // This means the "from" node of this token was never seen as a "to" node,
        // which should only happen if we just crossed a hole.  This is a challenging
        // case for us because we normally rely on the full dependencies expressed
        // by the arcs to assign outgoing node IDs.  It would be better if tokens
        // were never dropped but instead just marked deleted with a new
        // TermDeletedAttribute (boolean valued) ... but until that future, we have
        // a hack here to forcefully jump the output node ID:
        if (Asserts.Enabled && !(src.outputNode == -1))
            throw new InvalidOperationException("src.outputNode==-1");
        src.node = inputFrom;
        int outIndex;
        int previousInputFrom = inputFrom - posinc;
        if (previousInputFrom >= 0)
        {
            InputNode offsetSrc = inputNodes[previousInputFrom];
            /* Select output src node. Need to make sure the new output node isn't placed too far ahead.
             * If a disconnected node is placed at the end of the output graph that may place it after output nodes that map to input nodes that are after src in the input.
             * Since it is disconnected there is no path to it, and there could be holes after meaning no paths to following nodes. This "floating" edge will cause problems in FreeBefore.
             * In the following section make sure the edge connects to something.
             * Related test testLongHole testAltPathLastStepHoleFollowedByHole, testAltPathFirstStepHole, testShingledGapWithHoles
             */
            if (offsetSrc.minToNode < inputFrom)
            {
                // There is a possible path to this node.
                // place this node one position off from the possible path keeping a 1 inc gap.
                // Can't be larger than 1 inc or risk getting disconnected.
                outIndex = inputNodes[offsetSrc.minToNode].outputNode + 1;
            }
            else
            {
                // no information about how the current node was previously connected.
                // Connect it to the end.
                outIndex = outputNodes.GetMaxPos();
            }
        }
        else
        {
            // in case the first token in the stream is a hole we have no input node to increment from.
            outIndex = outputNodes.GetMaxPos() + 1;
        }

        OutputNode outSrc = outputNodes[outIndex];
        src.outputNode = outIndex;
        // OutSrc may have other inputs
        if (outSrc.node == -1)
        {
            outSrc.node = src.outputNode;
            outSrc.startOffset = startOffset;
        }
        else
        {
            outSrc.startOffset = Math.Max(startOffset, outSrc.startOffset);
        }

        outSrc.inputNodes.Add(inputFrom);
        return outSrc;
    }

    public override void End()
    {
        if (done == false)
        {
            base.End();
        }
        else
        {
        }

        ClearAttributes();
        if (done)
        {
            // On exc, done is false, and we will not have set these:
            posIncAtt.SetPositionIncrement(finalPosInc);
            offsetAtt.SetOffset(finalOffset, finalOffset);
        }
        else
        {
            base.End();
        }
    }

    public override void Reset()
    {
        // System.out.println("F: reset");
        base.Reset();
        inputFrom = -1;
        inputNodes.Reset();
        InputNode @in = inputNodes[0];
        @in.node = 0;
        @in.outputNode = 0;
        outputNodes.Reset();
        OutputNode @out = outputNodes[0];
        @out.node = 0;
        @out.inputNodes.Add(0);
        @out.startOffset = 0;
        outputFrom = 0;
        // retOutputFrom = -1;
        lastOutputFrom = -1;
        done = false;
        finalPosInc = -1;
        finalOffset = -1;
        lastStartOffset = 0;
        maxLookaheadUsed = 0;
    }

    /// <summary>
    /// For testing
    /// </summary>
    public int GetMaxLookaheadUsed()
    {
        return maxLookaheadUsed;
    }
}
