using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
using static Lucene.Index.ExitableDirectoryReader;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// This is used to implement efficient <c>Terms.Intersect</c> for block-tree. Note that it cannot
/// seek, except for the initial term on init. It just "nexts" through the intersection of the
/// automaton and the terms. It does not use the terms index at all: on init, it loads the root
/// block, and scans its way to the initial term. Likewise, in next it scans until it finds a term
/// that matches the current automaton transition.
/// </summary>
internal sealed class IntersectTermsEnum : BaseTermsEnum
{
    internal readonly IndexInput @in;
    internal IntersectTermsEnumFrame[] stack;
    private TrieReader.Node[] nodes = new TrieReader.Node[5];
    internal readonly IByteRunnable runAutomaton;
    internal readonly bool hasMatchAllSuffixStates;
    internal readonly ITransitionAccessor automaton;
    internal readonly BytesRef commonSuffix;
    private IntersectTermsEnumFrame currentFrame;
    private Transition currentTransition;
    private readonly BytesRef term = new BytesRef();
    internal readonly TrieReader trieReader;
    internal readonly FieldReader fr;
    private BytesRef savedStartTerm;

    // A single next() may scan many terms, so the timeout is checked every 512 scan steps.
    private readonly QueryTimeout queryTimeout;
    private static readonly int NumScanStepsPerTimeoutCheckMask = (1 << 9) - 1;
    private int scanSteps;

    // TODO: in some cases we can filter by length?  eg
    // regexp foo*bar must be at least length 6 bytes
    public IntersectTermsEnum(FieldReader fr, TrieReader trieReader, ITransitionAccessor automaton, IByteRunnable runAutomaton, BytesRef commonSuffix, BytesRef startTerm, QueryTimeout queryTimeout)
    {
        this.fr = fr;
        this.queryTimeout = queryTimeout;

        if (Asserts.Enabled && !(automaton != null))
            throw new InvalidOperationException("automaton!=null");
        if (Asserts.Enabled && !(runAutomaton != null))
            throw new InvalidOperationException("runAutomaton!=null");
        this.runAutomaton = runAutomaton;
        this.hasMatchAllSuffixStates = runAutomaton.HasMatchAllSuffixStates;
        this.automaton = automaton;
        this.commonSuffix = commonSuffix;
        @in = fr.parent.termsIn.Clone();
        stack = new IntersectTermsEnumFrame[5];
        for (int idx = 0; idx < stack.Length; idx++)
        {
            stack[idx] = new IntersectTermsEnumFrame(this, idx);
        }

        for (int nodeIdx = 1; nodeIdx < nodes.Length; nodeIdx++)
        {
            nodes[nodeIdx] = new TrieReader.Node();
        }

        this.trieReader = trieReader;
        TrieReader.Node node = nodes[0] = trieReader.root;
        // Empty string prefix must have an output in the index!
        if (Asserts.Enabled && !node.HasOutput)
            throw new InvalidOperationException("node.HasOutput()");
        // Special pushFrame since it's the first one:
        IntersectTermsEnumFrame f = stack[0];
        f.fp = f.fpOrig = trieReader.root.outputFp;
        f.prefixLength = 0;
        f.SetState(0);
        f.node = node;
        f.Load(node);
        // for assert:
        if (Asserts.Enabled && !SetSavedStartTerm(startTerm))
            throw new InvalidOperationException("SetSavedStartTerm(startTerm)");
        currentFrame = f;
        if (startTerm != null)
        {
            SeekToStartTerm(startTerm);
        }

        currentTransition = currentFrame.transition;
    }

    // only for assert:
    private bool SetSavedStartTerm(BytesRef startTerm)
    {
        savedStartTerm = startTerm == null ? null : BytesRef.DeepCopyOf(startTerm);
        return true;
    }

    public override TermState GetTermState()
    {
        currentFrame.DecodeMetaData();
        return currentFrame.termState.Clone();
    }

    private IntersectTermsEnumFrame GetFrame(int ord)
    {
        if (ord >= stack.Length)
        {
            IntersectTermsEnumFrame[] next = new IntersectTermsEnumFrame[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NumBytesObjectRef)];
            Array.Copy(stack, 0, next, 0, stack.Length);
            for (int stackOrd = stack.Length; stackOrd < next.Length; stackOrd++)
            {
                next[stackOrd] = new IntersectTermsEnumFrame(this, stackOrd);
            }

            stack = next;
        }

        if (Asserts.Enabled && !(stack[ord].ord == ord))
            throw new InvalidOperationException("stack[ord].ord==ord");
        return stack[ord];
    }

    private TrieReader.Node GetNode(int ord)
    {
        if (ord >= nodes.Length)
        {
            TrieReader.Node[] next = new TrieReader.Node[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NumBytesObjectRef)];
            Array.Copy(nodes, 0, next, 0, nodes.Length);
            for (int nodeOrd = nodes.Length; nodeOrd < next.Length; nodeOrd++)
            {
                next[nodeOrd] = new TrieReader.Node();
            }

            nodes = next;
        }

        return nodes[ord];
    }

    private IntersectTermsEnumFrame PushFrame(int state)
    {
        if (Asserts.Enabled && !(currentFrame != null))
            throw new InvalidOperationException("currentFrame!=null");
        IntersectTermsEnumFrame f = GetFrame(currentFrame == null ? 0 : 1 + currentFrame.ord);
        f.fp = f.fpOrig = currentFrame.lastSubFP;
        f.prefixLength = currentFrame.prefixLength + currentFrame.suffixLength;
        f.SetState(state);
        f.matchAllSuffix = false;

        // Walk the node through the index -- we only
        // "bother" with this so we can get the floor data
        // from the index and skip floor blocks when
        // possible:
        TrieReader.Node node = currentFrame.node;
        int idx = currentFrame.prefixLength;
        if (Asserts.Enabled && !(currentFrame.suffixLength > 0))
            throw new InvalidOperationException("currentFrame.suffixLength>0");
        while (idx < f.prefixLength)
        {
            int target = term.Bytes[idx] & 0xff;
            // TODO: we could be more efficient for the next()
            // case by using current node as starting point,
            // passed to findTargetNode
            TrieReader.Node parent = node;
            node = trieReader.LookupChild(target, parent, GetNode(1 + idx));
            if (Asserts.Enabled && !(node != null))
                throw new InvalidOperationException("node!=null");
            idx++;
        }

        f.node = node;
        if (Asserts.Enabled && !node.HasOutput)
            throw new InvalidOperationException("node.HasOutput()");
        f.Load(node);
        return f;
    }

    public override BytesRef Term => term;

    public override int DocFreq
    {
        get
        {
            currentFrame.DecodeMetaData();
            return currentFrame.termState.DocFreq;
        }
    }

    public override long TotalTermFreq
    {
        get
        {
            currentFrame.DecodeMetaData();
            return currentFrame.termState.TotalTermFreq;
        }
    }

    public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
    {
        currentFrame.DecodeMetaData();
        return fr.parent.postingsReader.GetPostings(fr.fieldInfo, currentFrame.termState, reuse, flags);
    }

    public override ImpactsEnum GetImpacts(int flags)
    {
        currentFrame.DecodeMetaData();
        return fr.parent.postingsReader.GetImpacts(fr.fieldInfo, currentFrame.termState, flags);
    }

    private int GetState()
    {
        int state = currentFrame.state;
        for (int idx = 0; idx < currentFrame.suffixLength; idx++)
        {
            state = runAutomaton.Step(state, currentFrame.suffixBytes[currentFrame.startBytePos + idx] & 0xff);
            if (Asserts.Enabled && !(state != -1))
                throw new InvalidOperationException("state!=-1");
        }

        return state;
    }

    // NOTE: specialized to only doing the first-time
    // seek, but we could generalize it to allow
    // arbitrary seekExact/Ceil.  Note that this is a
    // seekFloor!
    private void SeekToStartTerm(BytesRef target)
    {
        if (Asserts.Enabled && !(currentFrame.ord == 0))
            throw new InvalidOperationException("currentFrame.ord==0");
        if (term.Length < target.Length)
        {
            term.Bytes = ArrayUtil.Grow(term.Bytes, target.Length);
        }

        TrieReader.Node node = nodes[0];
        if (Asserts.Enabled && !(node == currentFrame.node))
            throw new InvalidOperationException("node==currentFrame.node");
        for (int idx = 0; idx <= target.Length; idx++)
        {
            while (true)
            {
                int savNextEnt = currentFrame.nextEnt;
                int savePos = currentFrame.suffixesReader.Position;
                int saveLengthPos = currentFrame.suffixLengthsReader.Position;
                int saveStartBytePos = currentFrame.startBytePos;
                int saveSuffix = currentFrame.suffixLength;
                long saveLastSubFP = currentFrame.lastSubFP;
                int saveTermBlockOrd = currentFrame.termState.TermBlockOrd;
                bool isSubBlock = currentFrame.Next();
                term.Length = currentFrame.prefixLength + currentFrame.suffixLength;
                if (term.Bytes.Length < term.Length)
                {
                    term.Bytes = ArrayUtil.Grow(term.Bytes, term.Length);
                }

                Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.Bytes, currentFrame.prefixLength, currentFrame.suffixLength);
                if (isSubBlock && StringHelper.StartsWith(target, term))
                {
                    // Recurse
                    currentFrame = PushFrame(GetState());
                    break;
                }
                else
                {
                    int cmp = term.CompareTo(target);
                    if (cmp < 0)
                    {
                        if (currentFrame.nextEnt == currentFrame.entCount)
                        {
                            if (!currentFrame.isLastInFloor)
                            {
                                // Advance to next floor block
                                currentFrame.LoadNextFloorBlock();
                                continue;
                            }
                            else
                            {
                                return;
                            }
                        }

                        continue;
                    }
                    else if (cmp == 0)
                    {
                        return;
                    }
                    else
                    {
                        // Fallback to prior entry: the semantics of
                        // this method is that the first call to
                        // next() will return the term after the
                        // requested term
                        currentFrame.nextEnt = savNextEnt;
                        currentFrame.lastSubFP = saveLastSubFP;
                        currentFrame.startBytePos = saveStartBytePos;
                        currentFrame.suffixLength = saveSuffix;
                        currentFrame.suffixesReader.Position = savePos;
                        currentFrame.suffixLengthsReader.Position = saveLengthPos;
                        currentFrame.termState.TermBlockOrd = saveTermBlockOrd;
                        Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.Bytes, currentFrame.prefixLength, currentFrame.suffixLength);
                        term.Length = currentFrame.prefixLength + currentFrame.suffixLength;
                        // If the last entry was a block we don't
                        // need to bother recursing and pushing to
                        // the last term under it because the first
                        // next() will simply skip the frame anyway
                        return;
                    }
                }
            }
        }

        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("false");
    }

    private bool PopPushNext()
    {
        // Pop finished frames
        while (currentFrame.nextEnt == currentFrame.entCount)
        {
            if (!currentFrame.isLastInFloor)
            {
                // Advance to next floor block
                currentFrame.LoadNextFloorBlock();
                break;
            }
            else
            {
                if (currentFrame.ord == 0)
                {
                    throw NoMoreTermsException.Instance;
                }

                long lastFP = currentFrame.fpOrig;
                currentFrame = stack[currentFrame.ord - 1];
                currentTransition = currentFrame.transition;
                if (Asserts.Enabled && !(currentFrame.lastSubFP == lastFP))
                    throw new InvalidOperationException("currentFrame.lastSubFP==lastFP");
            }
        }

        return currentFrame.Next();
    }

    // Only used internally when there are no more terms in next():
    private sealed class NoMoreTermsException : Exception
    {
        // Only used internally when there are no more terms in next():
        public static readonly NoMoreTermsException Instance = new NoMoreTermsException();
        private NoMoreTermsException()
        {
        }

        public Exception FillInStackTrace()
        {
            // Do nothing:
            return this;
        }
    }

    public override BytesRef Next()
    {
        try
        {
            return hasMatchAllSuffixStates ? _nextWithMatchAllSuffix() : _next();
        }
        catch (NoMoreTermsException)
        {
            // Provoke NPE if we are (illegally!) called again:
            currentFrame = null;
            return null;
        }
    }

    private BytesRef _next()
    {
        bool isSubBlock = PopPushNext();
        while (true)
        {
            if (queryTimeout != null && (++scanSteps & NumScanStepsPerTimeoutCheckMask) == 0 && queryTimeout())
            {
                throw new ExitingReaderException("The request took too long to intersect terms. Timeout: " + queryTimeout);
            }

            if (Asserts.Enabled && !(currentFrame.transition == currentTransition))
                throw new InvalidOperationException("currentFrame.transition==currentTransition");
            int state;
            int lastState;
            // NOTE: suffix == 0 can only happen on the first term in a block, when
            // there is a term exactly matching a prefix in the index.  If we
            // could somehow re-org the code so we only checked this case immediately
            // after pushing a frame...
            if (currentFrame.suffixLength != 0)
            {
                byte[] suffixBytes = currentFrame.suffixBytes;
                // This is the first byte of the suffix of the term we are now on:
                int label = suffixBytes[currentFrame.startBytePos] & 0xff;
                if (label < currentTransition.Min)
                {
                    // Common case: we are scanning terms in this block to "catch up" to
                    // current transition in the automaton:
                    int minTrans = currentTransition.Min;
                    while (currentFrame.nextEnt < currentFrame.entCount)
                    {
                        isSubBlock = currentFrame.Next();
                        if ((suffixBytes[currentFrame.startBytePos] & 0xff) >= minTrans)
                        {
                            goto nextTerm;
                        }
                    }

                    // End of frame:
                    isSubBlock = PopPushNext();
                    goto nextTerm;
                }

                while (label > currentTransition.Max)
                {
                    if (currentFrame.transitionIndex >= currentFrame.transitionCount - 1)
                    {
                        // Pop this frame: no further matches are possible because
                        // we've moved beyond what the max transition will allow
                        if (currentFrame.ord == 0)
                        {
                            // Provoke NPE if we are (illegally!) called again:
                            currentFrame = null;
                            return null;
                        }

                        currentFrame = stack[currentFrame.ord - 1];
                        currentTransition = currentFrame.transition;
                        isSubBlock = PopPushNext();
                        goto nextTerm;
                    }

                    currentFrame.transitionIndex++;
                    automaton.GetNextTransition(currentTransition);
                    if (label < currentTransition.Min)
                    {
                        int minTrans = currentTransition.Min;
                        while (currentFrame.nextEnt < currentFrame.entCount)
                        {
                            isSubBlock = currentFrame.Next();
                            if ((suffixBytes[currentFrame.startBytePos] & 0xff) >= minTrans)
                            {
                                goto nextTerm;
                            }
                        }

                        // End of frame:
                        isSubBlock = PopPushNext();
                        goto nextTerm;
                    }
                }

                if (commonSuffix != null && !isSubBlock)
                {
                    int termLen = currentFrame.prefixLength + currentFrame.suffixLength;
                    if (termLen < commonSuffix.Length)
                    {
                        // No match
                        isSubBlock = PopPushNext();
                        goto nextTerm;
                    }

                    byte[] commonSuffixBytes = commonSuffix.Bytes;
                    int lenInPrefix = commonSuffix.Length - currentFrame.suffixLength;
                    if (Asserts.Enabled && !(commonSuffix.Offset == 0))
                        throw new InvalidOperationException("commonSuffix.offset==0");
                    int suffixBytesPos;
                    int commonSuffixBytesPos = 0;
                    if (lenInPrefix > 0)
                    {
                        // A prefix of the common suffix overlaps with
                        // the suffix of the block prefix so we first
                        // test whether the prefix part matches:
                        byte[] termBytes = term.Bytes;
                        int termBytesPos = currentFrame.prefixLength - lenInPrefix;
                        if (Asserts.Enabled && !(termBytesPos >= 0))
                            throw new InvalidOperationException("termBytesPos>=0");
                        int termBytesPosEnd = currentFrame.prefixLength;
                        while (termBytesPos < termBytesPosEnd)
                        {
                            if (termBytes[termBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                            {
                                isSubBlock = PopPushNext();
                                goto nextTerm;
                            }
                        }

                        suffixBytesPos = currentFrame.startBytePos;
                    }
                    else
                    {
                        suffixBytesPos = currentFrame.startBytePos + currentFrame.suffixLength - commonSuffix.Length;
                    }

                    // Test overlapping suffix part:
                    int commonSuffixBytesPosEnd = commonSuffix.Length;
                    while (commonSuffixBytesPos < commonSuffixBytesPosEnd)
                    {
                        if (suffixBytes[suffixBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                        {
                            isSubBlock = PopPushNext();
                            goto nextTerm;
                        }
                    }
                }

                // TODO: maybe we should do the same linear test
                // that AutomatonTermsEnum does, so that if we
                // reach a part of the automaton where .* is
                // "temporarily" accepted, we just blindly .next()
                // until the limit
                // See if the term suffix matches the automaton:
                // We know from above that the first byte in our suffix (label) matches
                // the current transition, so we step from the 2nd byte
                // in the suffix:
                lastState = currentFrame.state;
                state = currentTransition.Dest;
                int end = currentFrame.startBytePos + currentFrame.suffixLength;
                for (int idx = currentFrame.startBytePos + 1; idx < end; idx++)
                {
                    lastState = state;
                    state = runAutomaton.Step(state, suffixBytes[idx] & 0xff);
                    if (state == -1)
                    {
                        // No match
                        isSubBlock = PopPushNext();
                        goto nextTerm;
                    }
                }
            }
            else
            {
                state = currentFrame.state;
                lastState = currentFrame.lastState;
            }

            if (isSubBlock)
            {
                // Match!  Recurse:
                CopyTerm();
                currentFrame = PushFrame(state);
                currentTransition = currentFrame.transition;
                currentFrame.lastState = lastState;
            }
            else if (runAutomaton.IsAccept(state))
            {
                CopyTerm();
                if (Asserts.Enabled && !(savedStartTerm == null || term.CompareTo(savedStartTerm) > 0))
                    throw new InvalidOperationException("saveStartTerm=" + savedStartTerm.Utf8ToString() + " term=" + term.Utf8ToString());
                return term;
            }
            else
            {
            }

            isSubBlock = PopPushNext();
        nextTerm:;
        }
    }

    // Ahead of Java: #16564, below a state that accepts whatever follows, terms are taken without a look at them
    private BytesRef _nextWithMatchAllSuffix()
    {
        bool isSubBlock = PopPushNext();

    nextTerm:
        while (true)
        {
            // Match sub block's entry directly.
            if (currentFrame.matchAllSuffix)
            {
                while (true)
                {
                    // There is no need to set currentTransition, state, etc.
                    // It will be reset properly on the next recursion.
                    if (isSubBlock)
                    {
                        CopyTerm();
                        currentFrame = PushFrame(currentFrame.state);
                        currentFrame.matchAllSuffix = true;
                        isSubBlock = PopPushNext();
                        // popPushNext() should never pop back a parent frame(loaded) from sub block.
                        // So it is a new frame, and its matchAllSuffix is already set to true early.
                        if (Asserts.Enabled && !currentFrame.matchAllSuffix)
                            throw new InvalidOperationException("currentFrame.matchAllSuffix");
                    }
                    else
                    {
                        CopyTerm();
                        return term;
                    }
                }
            }

            if (Asserts.Enabled && !(currentFrame.transition == currentTransition))
                throw new InvalidOperationException("currentFrame.transition==currentTransition");

            int state;
            int lastState;
            bool matchAllSuffix = false;

            // NOTE: suffix == 0 can only happen on the first term in a block, when
            // there is a term exactly matching a prefix in the index.  If we
            // could somehow re-org the code so we only checked this case immediately
            // after pushing a frame...
            if (currentFrame.suffixLength != 0)
            {
                byte[] suffixBytes = currentFrame.suffixBytes;

                // This is the first byte of the suffix of the term we are now on:
                int label = suffixBytes[currentFrame.startBytePos] & 0xff;

                if (label < currentTransition.Min)
                {
                    // Common case: we are scanning terms in this block to "catch up" to
                    // current transition in the automaton:
                    int minTrans = currentTransition.Min;
                    while (currentFrame.nextEnt < currentFrame.entCount)
                    {
                        isSubBlock = currentFrame.Next();
                        if ((suffixBytes[currentFrame.startBytePos] & 0xff) >= minTrans)
                        {
                            continue nextTerm;
                        }
                    }

                    // End of frame:
                    isSubBlock = PopPushNext();
                    continue nextTerm;
                }

                // Advance where we are in the automaton to match this label:
                while (label > currentTransition.Max)
                {
                    if (currentFrame.transitionIndex >= currentFrame.transitionCount - 1)
                    {
                        // Pop this frame: no further matches are possible because
                        // we've moved beyond what the max transition will allow
                        if (currentFrame.ord == 0)
                        {
                            // Provoke NPE if we are (illegally!) called again:
                            currentFrame = null;
                            return null;
                        }

                        currentFrame = stack[currentFrame.ord - 1];
                        currentTransition = currentFrame.transition;
                        isSubBlock = PopPushNext();
                        continue nextTerm;
                    }

                    currentFrame.transitionIndex++;
                    automaton.GetNextTransition(currentTransition);

                    if (label < currentTransition.Min)
                    {
                        int minTrans = currentTransition.Min;
                        while (currentFrame.nextEnt < currentFrame.entCount)
                        {
                            isSubBlock = currentFrame.Next();
                            if ((suffixBytes[currentFrame.startBytePos] & 0xff) >= minTrans)
                            {
                                continue nextTerm;
                            }
                        }

                        // End of frame:
                        isSubBlock = PopPushNext();
                        continue nextTerm;
                    }
                }

                if (commonSuffix != null && !isSubBlock)
                {
                    int termLen = currentFrame.prefixLength + currentFrame.suffixLength;
                    if (termLen < commonSuffix.Length)
                    {
                        // No match
                        isSubBlock = PopPushNext();
                        continue nextTerm;
                    }

                    byte[] commonSuffixBytes = commonSuffix.Bytes;
                    int lenInPrefix = commonSuffix.Length - currentFrame.suffixLength;
                    if (Asserts.Enabled && !(commonSuffix.Offset == 0))
                        throw new InvalidOperationException("commonSuffix.offset==0");
                    int suffixBytesPos;
                    int commonSuffixBytesPos = 0;

                    if (lenInPrefix > 0)
                    {
                        // A prefix of the common suffix overlaps with
                        // the suffix of the block prefix so we first
                        // test whether the prefix part matches:
                        byte[] termBytes = term.Bytes;
                        int termBytesPos = currentFrame.prefixLength - lenInPrefix;
                        if (Asserts.Enabled && !(termBytesPos >= 0))
                            throw new InvalidOperationException("termBytesPos>=0");
                        int termBytesPosEnd = currentFrame.prefixLength;
                        while (termBytesPos < termBytesPosEnd)
                        {
                            if (termBytes[termBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                            {
                                isSubBlock = PopPushNext();
                                continue nextTerm;
                            }
                        }

                        suffixBytesPos = currentFrame.startBytePos;
                    }
                    else
                    {
                        suffixBytesPos = currentFrame.startBytePos + currentFrame.suffixLength - commonSuffix.Length;
                    }

                    // Test overlapping suffix part:
                    int commonSuffixBytesPosEnd = commonSuffix.Length;
                    while (commonSuffixBytesPos < commonSuffixBytesPosEnd)
                    {
                        if (suffixBytes[suffixBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                        {
                            isSubBlock = PopPushNext();
                            continue nextTerm;
                        }
                    }
                }

                // TODO: maybe we should do the same linear test
                // that AutomatonTermsEnum does, so that if we
                // reach a part of the automaton where .* is
                // "temporarily" accepted, we just blindly .next()
                // until the limit

                // See if the term suffix matches the automaton:

                // We know from above that the first byte in our suffix (label) matches
                // the current transition, so we step from the 2nd byte
                // in the suffix:
                lastState = currentFrame.state;
                state = currentTransition.Dest;

                int end = currentFrame.startBytePos + currentFrame.suffixLength;
                for (int idx = currentFrame.startBytePos + 1; idx < end; idx++)
                {
                    lastState = state;
                    state = runAutomaton.Step(state, suffixBytes[idx] & 0xff);
                    if (state == -1)
                    {
                        // No match
                        isSubBlock = PopPushNext();
                        continue nextTerm;
                    }
                    else if (runAutomaton.IsAccept(state) && runAutomaton.IsMatchAllSuffix(state))
                    {
                        matchAllSuffix = true;
                        break;
                    }
                }
            }
            else
            {
                state = currentFrame.state;
                lastState = currentFrame.lastState;
            }

            if (isSubBlock)
            {
                // Match!  Recurse:
                CopyTerm();
                currentFrame = PushFrame(state);
                currentFrame.matchAllSuffix = matchAllSuffix;
                currentTransition = currentFrame.transition;
                currentFrame.lastState = lastState;
            }
            else if (runAutomaton.IsAccept(state))
            {
                CopyTerm();
                if (Asserts.Enabled && !(savedStartTerm == null || term.CompareTo(savedStartTerm) > 0))
                    throw new InvalidOperationException("saveStartTerm=" + savedStartTerm.Utf8ToString() + " term=" + term.Utf8ToString());
                return term;
            }
            else
            {
                // This term is a prefix of a term accepted by the automaton, but is not itself accepted
            }

            isSubBlock = PopPushNext();
        }
    }

    private void CopyTerm()
    {
        int len = currentFrame.prefixLength + currentFrame.suffixLength;
        if (term.Bytes.Length < len)
        {
            term.Bytes = ArrayUtil.Grow(term.Bytes, len);
        }

        Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.Bytes, currentFrame.prefixLength, currentFrame.suffixLength);
        term.Length = len;
    }

    public override bool SeekExact(BytesRef text)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    public override long Ord
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        throw new NotSupportedException();
    }
}
