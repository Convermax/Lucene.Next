using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
using static Lucene.Codecs.BlockTreeOrds.FSTOrdsOutputs;

namespace Lucene.Codecs.BlockTreeOrds;

internal sealed class OrdsIntersectTermsEnum : BaseTermsEnum
{
    internal readonly IndexInput @in;
    private OrdsIntersectTermsEnumFrame[] stack;
    private FST.Arc<FSTOrdsOutputs.Output>[] arcs = new FST.Arc<Output>[5];
    internal readonly IByteRunnable byteRunnable;
    internal readonly ITransitionAccessor transitionAccessor;
    private readonly BytesRef commonSuffixRef;
    private OrdsIntersectTermsEnumFrame currentFrame;
    private readonly BytesRef term = new BytesRef();
    private readonly FST.BytesReader fstReader;
    internal readonly OrdsFieldReader fr;
    private BytesRef savedStartTerm;
    // TODO: in some cases we can filter by length?  eg
    // regexp foo*bar must be at least length 6 bytes
    public OrdsIntersectTermsEnum(OrdsFieldReader fr, CompiledAutomaton compiled, BytesRef startTerm)
    {
        // if (DEBUG) {
        //   System.out.println("\nintEnum.init seg=" + segment + " commonSuffix=" +
        // ToStringUtils.bytesRefToString(compiled.commonSuffixRef));
        // }
        this.fr = fr;
        this.byteRunnable = compiled.ByteRunnable;
        this.transitionAccessor = compiled.TransitionAccessor;
        commonSuffixRef = compiled.CommonSuffixRef;
        @in = fr.parent.@in.Clone();
        stack = new OrdsIntersectTermsEnumFrame[5];
        for (int idx = 0; idx < stack.Length; idx++)
        {
            stack[idx] = new OrdsIntersectTermsEnumFrame(this, idx);
        }

        for (int arcIdx = 0; arcIdx < arcs.Length; arcIdx++)
        {
            arcs[arcIdx] = new FST.Arc<Output>();
        }

        if (fr.index == null)
        {
            fstReader = null;
        }
        else
        {
            fstReader = fr.index.GetBytesReader();
        }

        FST.Arc<FSTOrdsOutputs.Output> arc = fr.index.GetFirstArc(arcs[0]);
        // Empty string prefix must have an output in the index!
        if (Asserts.Enabled && !arc.IsFinal)
            throw new InvalidOperationException("arc.IsFinal()");
        // Special pushFrame since it's the first one:
        OrdsIntersectTermsEnumFrame f = stack[0];
        f.fp = f.fpOrig = fr.rootBlockFP;
        f.prefix = 0;
        f.SetState(0);
        f.arc = arc;
        f.outputPrefix = arc.Output;
        f.Load(fr.rootCode);
        // for assert:
        if (Asserts.Enabled && !SetSavedStartTerm(startTerm))
            throw new InvalidOperationException("SetSavedStartTerm(startTerm)");
        currentFrame = f;
        if (startTerm != null)
        {
            SeekToStartTerm(startTerm);
        }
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

    private OrdsIntersectTermsEnumFrame GetFrame(int ord)
    {
        if (ord >= stack.Length)
        {
            OrdsIntersectTermsEnumFrame[] next = new OrdsIntersectTermsEnumFrame[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NumBytesObjectRef)];
            Array.Copy(stack, 0, next, 0, stack.Length);
            for (int stackOrd = stack.Length; stackOrd < next.Length; stackOrd++)
            {
                next[stackOrd] = new OrdsIntersectTermsEnumFrame(this, stackOrd);
            }

            stack = next;
        }

        if (Asserts.Enabled && !(stack[ord].ord == ord))
            throw new InvalidOperationException("stack[ord].ord==ord");
        return stack[ord];
    }

    private FST.Arc<FSTOrdsOutputs.Output> GetArc(int ord)
    {
        if (ord >= arcs.Length)
        {
            FST.Arc<FSTOrdsOutputs.Output>[] next = new FST.Arc<Output>[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NumBytesObjectRef)];
            Array.Copy(arcs, 0, next, 0, arcs.Length);
            for (int arcOrd = arcs.Length; arcOrd < next.Length; arcOrd++)
            {
                next[arcOrd] = new FST.Arc<Output>();
            }

            arcs = next;
        }

        return arcs[ord];
    }

    private OrdsIntersectTermsEnumFrame PushFrame(int state)
    {
        OrdsIntersectTermsEnumFrame f = GetFrame(currentFrame == null ? 0 : 1 + currentFrame.ord);
        f.fp = f.fpOrig = currentFrame.lastSubFP;
        f.prefix = currentFrame.prefix + currentFrame.suffix;
        // if (DEBUG) System.out.println("    pushFrame state=" + state + " prefix=" + f.prefix);
        f.SetState(state);
        // Walk the arc through the index -- we only
        // "bother" with this so we can get the floor data
        // from the index and skip floor blocks when
        // possible:
        FST.Arc<FSTOrdsOutputs.Output> arc = currentFrame.arc;
        int idx = currentFrame.prefix;
        if (Asserts.Enabled && !(currentFrame.suffix > 0))
            throw new InvalidOperationException("currentFrame.suffix>0");
        FSTOrdsOutputs.Output output = currentFrame.outputPrefix;
        while (idx < f.prefix)
        {
            int target = term.Bytes[idx] & 0xff;
            // TODO: we could be more efficient for the next()
            // case by using current arc as starting point,
            // passed to findTargetArc
            arc = fr.index.FindTargetArc(target, arc, GetArc(1 + idx), fstReader);
            if (Asserts.Enabled && !(arc != null))
                throw new InvalidOperationException("arc!=null");
            output = OrdsBlockTreeTermsWriter.FstOutputs.Add(output, arc.Output);
            idx++;
        }

        f.arc = arc;
        f.outputPrefix = output;
        if (Asserts.Enabled && !arc.IsFinal)
            throw new InvalidOperationException("arc.IsFinal()");
        f.Load(OrdsBlockTreeTermsWriter.FstOutputs.Add(output, arc.NextFinalOutput));
        return f;
    }

    public override BytesRef Term => term;

    public override int DocFreq
    {
        get
        {
            // if (DEBUG) System.out.println("BTIR.docFreq");
            currentFrame.DecodeMetaData();
            // if (DEBUG) System.out.println("  return " + currentFrame.termState.docFreq);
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
        for (int idx = 0; idx < currentFrame.suffix; idx++)
        {
            state = byteRunnable.Step(state, currentFrame.suffixBytes[currentFrame.startBytePos + idx] & 0xff);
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
        // if (DEBUG) System.out.println("seek to startTerm=" + target.utf8ToString());
        if (Asserts.Enabled && !(currentFrame.ord == 0))
            throw new InvalidOperationException("currentFrame.ord==0");
        if (term.Length < target.Length)
        {
            term.Bytes = ArrayUtil.Grow(term.Bytes, target.Length);
        }

        FST.Arc<FSTOrdsOutputs.Output> arc = arcs[0];
        if (Asserts.Enabled && !(arc == currentFrame.arc))
            throw new InvalidOperationException("arc==currentFrame.arc");
        for (int idx = 0; idx <= target.Length; idx++)
        {
            while (true)
            {
                int savePos = currentFrame.suffixesReader.Position;
                int saveStartBytePos = currentFrame.startBytePos;
                int saveSuffix = currentFrame.suffix;
                long saveLastSubFP = currentFrame.lastSubFP;
                int saveTermBlockOrd = currentFrame.termState.TermBlockOrd;
                bool isSubBlock = currentFrame.Next();
                // if (DEBUG) System.out.println("    cycle ent=" + currentFrame.nextEnt + " (of " +
                // currentFrame.entCount + ") prefix=" + currentFrame.prefix + " suffix=" +
                // currentFrame.suffix + " isBlock=" + isSubBlock + " firstLabel=" + (currentFrame.suffix ==
                // 0 ? "" : (currentFrame.suffixBytes[currentFrame.startBytePos])&0xff));
                term.Length = currentFrame.prefix + currentFrame.suffix;
                if (term.Bytes.Length < term.Length)
                {
                    term.Bytes = ArrayUtil.Grow(term.Bytes, term.Length);
                }

                Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.Bytes, currentFrame.prefix, currentFrame.suffix);
                if (isSubBlock && StringHelper.StartsWith(target, term))
                {
                    // Recurse
                    // if (DEBUG) System.out.println("      recurse!");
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
                                // if (DEBUG) System.out.println("  load floorBlock");
                                currentFrame.LoadNextFloorBlock();
                                continue;
                            }
                            else
                            {
                                // if (DEBUG) System.out.println("  return term=" +
                                // ToStringUtils.bytesRefToString(term));
                                return;
                            }
                        }

                        continue;
                    }
                    else if (cmp == 0)
                    {
                        // if (DEBUG) System.out.println("  return term=" +
                        // ToStringUtils.bytesRefToString(term));
                        return;
                    }
                    else
                    {
                        // Fallback to prior entry: the semantics of
                        // this method is that the first call to
                        // next() will return the term after the
                        // requested term
                        currentFrame.nextEnt--;
                        currentFrame.lastSubFP = saveLastSubFP;
                        currentFrame.startBytePos = saveStartBytePos;
                        currentFrame.suffix = saveSuffix;
                        currentFrame.suffixesReader.Position = savePos;
                        currentFrame.termState.TermBlockOrd = saveTermBlockOrd;
                        Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.Bytes, currentFrame.prefix, currentFrame.suffix);
                        term.Length = currentFrame.prefix + currentFrame.suffix;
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

    public override BytesRef Next()
    {
        while (true)
        {
        nextTerm:
            // Pop finished frames
            while (currentFrame.nextEnt == currentFrame.entCount)
            {
                if (!currentFrame.isLastInFloor)
                {
                    // if (DEBUG) System.out.println("    next-floor-block");
                    currentFrame.LoadNextFloorBlock(); // if (DEBUG) System.out.println("\n  frame ord=" + currentFrame.ord + " prefix=" +
                                                       // ToStringUtils.bytesRefToString(new BytesRef(term.bytes, term.offset,
                                                       // currentFrame.prefix)) +
                                                       // " state=" + currentFrame.state + " lastInFloor?=" + currentFrame.isLastInFloor +
                                                       // " fp=" + currentFrame.fp + " trans=" + (currentFrame.transitions.length == 0 ? "n/a" :
                                                       // currentFrame.transitions[currentFrame.transitionIndex]) + " outputPrefix=" +
                                                       // currentFrame.outputPrefix);
                }
                else
                {
                    // if (DEBUG) System.out.println("  pop frame");
                    if (currentFrame.ord == 0)
                    {
                        return null;
                    }

                    long lastFP = currentFrame.fpOrig;
                    currentFrame = stack[currentFrame.ord - 1];
                    if (Asserts.Enabled && !(currentFrame.lastSubFP == lastFP))
                        throw new InvalidOperationException("currentFrame.lastSubFP==lastFP"); // if (DEBUG) System.out.println("\n  frame ord=" + currentFrame.ord + " prefix=" +
                                                                                               // ToStringUtils.bytesRefToString(new BytesRef(term.bytes, term.offset,
                                                                                               // currentFrame.prefix)) +
                                                                                               // " state=" + currentFrame.state + " lastInFloor?=" + currentFrame.isLastInFloor +
                                                                                               // " fp=" + currentFrame.fp + " trans=" + (currentFrame.transitions.length == 0 ? "n/a" :
                                                                                               // currentFrame.transitions[currentFrame.transitionIndex]) + " outputPrefix=" +
                                                                                               // currentFrame.outputPrefix);
                }
            }

            bool isSubBlock = currentFrame.Next();
            if (currentFrame.suffix != 0)
            {
                int label = currentFrame.suffixBytes[currentFrame.startBytePos] & 0xff;
                while (label > currentFrame.curTransitionMax)
                {
                    if (currentFrame.transitionIndex >= currentFrame.transitionCount - 1)
                    {
                        // Stop processing this frame -- no further
                        // matches are possible because we've moved
                        // beyond what the max transition will allow
                        // if (DEBUG) System.out.println("      break: trans=" +
                        // (currentFrame.transitions.length == 0 ? "n/a" :
                        // currentFrame.transitions[currentFrame.transitionIndex]));
                        // sneaky!  forces a pop above
                        currentFrame.isLastInFloor = true;
                        currentFrame.nextEnt = currentFrame.entCount;
                        goto nextTerm;
                    }

                    currentFrame.transitionIndex++;
                    transitionAccessor.GetNextTransition(currentFrame.transition);
                    currentFrame.curTransitionMax = currentFrame.transition.Max; // if (DEBUG) System.out.println("      next trans=" +
                                                                                 // currentFrame.transitions[currentFrame.transitionIndex]);
                }
            }

            // First test the common suffix, if set:
            if (commonSuffixRef != null && !isSubBlock)
            {
                int termLen = currentFrame.prefix + currentFrame.suffix;
                if (termLen < commonSuffixRef.Length)
                {
                    // No match
                    // if (DEBUG) {
                    //   System.out.println("      skip: common suffix length");
                    // }
                    goto nextTerm;
                }

                byte[] suffixBytes = currentFrame.suffixBytes;
                byte[] commonSuffixBytes = commonSuffixRef.Bytes;
                int lenInPrefix = commonSuffixRef.Length - currentFrame.suffix;
                if (Asserts.Enabled && !(commonSuffixRef.Offset == 0))
                    throw new InvalidOperationException("commonSuffixRef.offset==0");
                int suffixBytesPos;
                int commonSuffixBytesPos = 0;
                if (lenInPrefix > 0)
                {
                    // A prefix of the common suffix overlaps with
                    // the suffix of the block prefix so we first
                    // test whether the prefix part matches:
                    byte[] termBytes = term.Bytes;
                    int termBytesPos = currentFrame.prefix - lenInPrefix;
                    if (Asserts.Enabled && !(termBytesPos >= 0))
                        throw new InvalidOperationException("termBytesPos>=0");
                    int termBytesPosEnd = currentFrame.prefix;
                    while (termBytesPos < termBytesPosEnd)
                    {
                        if (termBytes[termBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                        {
                            // if (DEBUG) {
                            //   System.out.println("      skip: common suffix mismatch (in prefix)");
                            // }
                            goto nextTerm;
                        }
                    }

                    suffixBytesPos = currentFrame.startBytePos;
                }
                else
                {
                    suffixBytesPos = currentFrame.startBytePos + currentFrame.suffix - commonSuffixRef.Length;
                }

                // Test overlapping suffix part:
                int commonSuffixBytesPosEnd = commonSuffixRef.Length;
                while (commonSuffixBytesPos < commonSuffixBytesPosEnd)
                {
                    if (suffixBytes[suffixBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                    {
                        // if (DEBUG) {
                        //   System.out.println("      skip: common suffix mismatch");
                        // }
                        goto nextTerm;
                    }
                }
            }

            // TODO: maybe we should do the same linear test
            // that AutomatonTermsEnum does, so that if we
            // reach a part of the automaton where .* is
            // "temporarily" accepted, we just blindly .next()
            // until the limit
            // See if the term prefix matches the automaton:
            int state = currentFrame.state;
            for (int idx = 0; idx < currentFrame.suffix; idx++)
            {
                state = byteRunnable.Step(state, currentFrame.suffixBytes[currentFrame.startBytePos + idx] & 0xff);
                if (state == -1)
                {
                    // No match
                    // System.out.println("    no s=" + state);
                    goto nextTerm;
                }
                else
                {
                }
            }

            if (isSubBlock)
            {
                // Match!  Recurse:
                // if (DEBUG) System.out.println("      sub-block match to state=" + state + "; recurse fp="
                // + currentFrame.lastSubFP);
                CopyTerm();
                currentFrame = PushFrame(state); // if (DEBUG) System.out.println("\n  frame ord=" + currentFrame.ord + " prefix=" +
                                                 // ToStringUtils.bytesRefToString(new BytesRef(term.bytes, term.offset,
                                                 // currentFrame.prefix)) +
                                                 // " state=" + currentFrame.state + " lastInFloor?=" + currentFrame.isLastInFloor + " fp=" +
                                                 // currentFrame.fp + " trans=" + (currentFrame.transitions.length == 0 ? "n/a" :
                                                 // currentFrame.transitions[currentFrame.transitionIndex]) + " outputPrefix=" +
                                                 // currentFrame.outputPrefix);
            }
            else if (byteRunnable.IsAccept(state))
            {
                CopyTerm();
                // if (DEBUG) System.out.println("      term match to state=" + state + "; return term=" +
                // ToStringUtils.bytesRefToString(term));
                if (Asserts.Enabled && !(savedStartTerm == null || term.CompareTo(savedStartTerm) > 0))
                    throw new InvalidOperationException("saveStartTerm=" + savedStartTerm.Utf8ToString() + " term=" + term.Utf8ToString());
                return term;
            }
            else
            {
            }
        }
    }

    private void CopyTerm()
    {
        // System.out.println("      copyTerm cur.prefix=" + currentFrame.prefix + " cur.suffix=" +
        // currentFrame.suffix + " first=" + (char)
        // currentFrame.suffixBytes[currentFrame.startBytePos]);
        int len = currentFrame.prefix + currentFrame.suffix;
        if (term.Bytes.Length < len)
        {
            term.Bytes = ArrayUtil.Grow(term.Bytes, len);
        }

        Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.Bytes, currentFrame.prefix, currentFrame.suffix);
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
