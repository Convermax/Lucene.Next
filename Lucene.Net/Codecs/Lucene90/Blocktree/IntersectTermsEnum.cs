using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
using Org.Apache.Lucene.Util.Fst;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
internal sealed class IntersectTermsEnum : BaseTermsEnum
{
    internal readonly IndexInput @in;
    internal IntersectTermsEnumFrame[] stack;
    private FST.Arc<BytesRef>[] arcs = new FST.Arc[5];
    internal readonly ByteRunnable runAutomaton;
    internal readonly TransitionAccessor automaton;
    internal readonly BytesRef commonSuffix;
    private IntersectTermsEnumFrame currentFrame;
    private Transition currentTransition;
    private readonly BytesRef term = new BytesRef();
    private readonly FST.BytesReader fstReader;
    internal readonly FieldReader fr;
    private BytesRef savedStartTerm;
    private readonly SegmentTermsEnum.OutputAccumulator outputAccumulator = new SegmentTermsEnum.OutputAccumulator();
    // TODO: in some cases we can filter by length?  eg
    // regexp foo*bar must be at least length 6 bytes
    public IntersectTermsEnum(FieldReader fr, TransitionAccessor automaton, ByteRunnable runAutomaton, BytesRef commonSuffix, BytesRef startTerm)
    {
        this.fr = fr;
        if (!(automaton != null))
            Debug.Fail("automaton!=null");
        if (!(runAutomaton != null))
            Debug.Fail("runAutomaton!=null");
        this.runAutomaton = runAutomaton;
        this.automaton = automaton;
        this.commonSuffix = commonSuffix;
        @in = fr.parent.termsIn.Clone();
        stack = new IntersectTermsEnumFrame[5];
        for (int idx = 0; idx < stack.Length; idx++)
        {
            stack[idx] = new IntersectTermsEnumFrame(this, idx);
        }

        for (int arcIdx = 0; arcIdx < arcs.Length; arcIdx++)
        {
            arcs[arcIdx] = new FST.Arc();
        }

        fstReader = fr.index.GetBytesReader();
        FST.Arc<BytesRef> arc = fr.index.GetFirstArc(arcs[0]);
        // Empty string prefix must have an output in the index!
        if (!(arc.IsFinal()))
            Debug.Fail("arc.IsFinal()");
        // Special pushFrame since it's the first one:
        IntersectTermsEnumFrame f = stack[0];
        f.fp = f.fpOrig = fr.rootBlockFP;
        f.prefix = 0;
        f.SetState(0);
        f.arc = arc;
        f.Load(fr.rootCode);
        // for assert:
        if (!(SetSavedStartTerm(startTerm)))
            Debug.Fail("SetSavedStartTerm(startTerm)");
        currentFrame = f;
        outputAccumulator.Push(currentFrame.arc.Output());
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

    public override TermState TermState()
    {
        currentFrame.DecodeMetaData();
        return currentFrame.termState.Clone();
    }

    private IntersectTermsEnumFrame GetFrame(int ord)
    {
        if (ord >= stack.Length)
        {
            IntersectTermsEnumFrame[] next = new IntersectTermsEnumFrame[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(stack, 0, next, 0, stack.Length);
            for (int stackOrd = stack.Length; stackOrd < next.Length; stackOrd++)
            {
                next[stackOrd] = new IntersectTermsEnumFrame(this, stackOrd);
            }

            stack = next;
        }

        if (!(stack[ord].ord == ord))
            Debug.Fail("stack[ord].ord==ord");
        return stack[ord];
    }

    private FST.Arc<BytesRef> GetArc(int ord)
    {
        if (ord >= arcs.Length)
        {
            FST.Arc<BytesRef>[] next = new FST.Arc[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(arcs, 0, next, 0, arcs.Length);
            for (int arcOrd = arcs.Length; arcOrd < next.Length; arcOrd++)
            {
                next[arcOrd] = new FST.Arc();
            }

            arcs = next;
        }

        return arcs[ord];
    }

    private IntersectTermsEnumFrame PushFrame(int state)
    {
        if (!(currentFrame != null))
            Debug.Fail("currentFrame!=null");
        IntersectTermsEnumFrame f = GetFrame(currentFrame == null ? 0 : 1 + currentFrame.ord);
        f.fp = f.fpOrig = currentFrame.lastSubFP;
        f.prefix = currentFrame.prefix + currentFrame.suffix;
        f.SetState(state);
        // Walk the arc through the index -- we only
        // "bother" with this so we can get the floor data
        // from the index and skip floor blocks when
        // possible:
        FST.Arc<BytesRef> arc = currentFrame.arc;
        int idx = currentFrame.prefix;
        if (!(currentFrame.suffix > 0))
            Debug.Fail("currentFrame.suffix>0");
        int initOutputCount = outputAccumulator.OutputCount();
        while (idx < f.prefix)
        {
            int target = term.bytes[idx] & 0xff;
            // TODO: we could be more efficient for the next()
            // case by using current arc as starting point,
            // passed to findTargetArc
            arc = fr.index.FindTargetArc(target, arc, GetArc(1 + idx), fstReader);
            if (!(arc != null))
                Debug.Fail("arc!=null");
            outputAccumulator.Push(arc.Output());
            idx++;
        }

        f.arc = arc;
        f.outputNum = outputAccumulator.OutputCount() - initOutputCount;
        if (!(arc.IsFinal()))
            Debug.Fail("arc.IsFinal()");
        outputAccumulator.Push(arc.NextFinalOutput());
        f.Load(outputAccumulator);
        outputAccumulator.Pop(arc.NextFinalOutput());
        return f;
    }

    public override BytesRef Term()
    {
        return term;
    }

    public override int DocFreq()
    {
        currentFrame.DecodeMetaData();
        return currentFrame.termState.docFreq;
    }

    public override long TotalTermFreq()
    {
        currentFrame.DecodeMetaData();
        return currentFrame.termState.totalTermFreq;
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        currentFrame.DecodeMetaData();
        return fr.parent.postingsReader.Postings(fr.fieldInfo, currentFrame.termState, reuse, flags);
    }

    public override ImpactsEnum Impacts(int flags)
    {
        currentFrame.DecodeMetaData();
        return fr.parent.postingsReader.Impacts(fr.fieldInfo, currentFrame.termState, flags);
    }

    private int GetState()
    {
        int state = currentFrame.state;
        for (int idx = 0; idx < currentFrame.suffix; idx++)
        {
            state = runAutomaton.Step(state, currentFrame.suffixBytes[currentFrame.startBytePos + idx] & 0xff);
            if (!(state != -1))
                Debug.Fail("state!=-1");
        }

        return state;
    }

    // NOTE: specialized to only doing the first-time
    // seek, but we could generalize it to allow
    // arbitrary seekExact/Ceil.  Note that this is a
    // seekFloor!
    private void SeekToStartTerm(BytesRef target)
    {
        if (!(currentFrame.ord == 0))
            Debug.Fail("currentFrame.ord==0");
        if (term.length < target.length)
        {
            term.bytes = ArrayUtil.Grow(term.bytes, target.length);
        }

        FST.Arc<BytesRef> arc = arcs[0];
        if (!(arc == currentFrame.arc))
            Debug.Fail("arc==currentFrame.arc");
        for (int idx = 0; idx <= target.length; idx++)
        {
            while (true)
            {
                int savNextEnt = currentFrame.nextEnt;
                int savePos = currentFrame.suffixesReader.GetPosition();
                int saveLengthPos = currentFrame.suffixLengthsReader.GetPosition();
                int saveStartBytePos = currentFrame.startBytePos;
                int saveSuffix = currentFrame.suffix;
                long saveLastSubFP = currentFrame.lastSubFP;
                int saveTermBlockOrd = currentFrame.termState.termBlockOrd;
                bool isSubBlock = currentFrame.Next();
                term.length = currentFrame.prefix + currentFrame.suffix;
                if (term.bytes.Length < term.length)
                {
                    term.bytes = ArrayUtil.Grow(term.bytes, term.length);
                }

                Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.bytes, currentFrame.prefix, currentFrame.suffix);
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
                        currentFrame.suffix = saveSuffix;
                        currentFrame.suffixesReader.SetPosition(savePos);
                        currentFrame.suffixLengthsReader.SetPosition(saveLengthPos);
                        currentFrame.termState.termBlockOrd = saveTermBlockOrd;
                        Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.bytes, currentFrame.prefix, currentFrame.suffix);
                        term.length = currentFrame.prefix + currentFrame.suffix;
                        // If the last entry was a block we don't
                        // need to bother recursing and pushing to
                        // the last term under it because the first
                        // next() will simply skip the frame anyway
                        return;
                    }
                }
            }
        }

        if (!(false))
            Debug.Fail("false");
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
                    throw NoMoreTermsException.INSTANCE;
                }

                long lastFP = currentFrame.fpOrig;
                outputAccumulator.Pop(currentFrame.outputNum);
                currentFrame = stack[currentFrame.ord - 1];
                currentTransition = currentFrame.transition;
                if (!(currentFrame.lastSubFP == lastFP))
                    Debug.Fail("currentFrame.lastSubFP==lastFP");
            }
        }

        return currentFrame.Next();
    }

    // Only used internally when there are no more terms in next():
    private sealed class NoMoreTermsException : Exception
    {
        // Only used internally when there are no more terms in next():
        public static readonly NoMoreTermsException INSTANCE = new NoMoreTermsException();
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
            return _next();
        }
        catch (NoMoreTermsException eoi)
        {
            // Provoke NPE if we are (illegally!) called again:
            currentFrame = null;
            return null;
        }
    }

    private BytesRef _next()
    {
        bool isSubBlock = PopPushNext();
        nextTerm:
            while (true)
            {
                if (!(currentFrame.transition == currentTransition))
                    Debug.Fail("currentFrame.transition==currentTransition");
                int state;
                int lastState;
                // NOTE: suffix == 0 can only happen on the first term in a block, when
                // there is a term exactly matching a prefix in the index.  If we
                // could somehow re-org the code so we only checked this case immediately
                // after pushing a frame...
                if (currentFrame.suffix != 0)
                {
                    byte[] suffixBytes = currentFrame.suffixBytes;
                    // This is the first byte of the suffix of the term we are now on:
                    int label = suffixBytes[currentFrame.startBytePos] & 0xff;
                    if (label < currentTransition.min)
                    {
                        // Common case: we are scanning terms in this block to "catch up" to
                        // current transition in the automaton:
                        int minTrans = currentTransition.min;
                        while (currentFrame.nextEnt < currentFrame.entCount)
                        {
                            isSubBlock = currentFrame.Next();
                            if ((suffixBytes[currentFrame.startBytePos] & 0xff) >= minTrans)
                            {
                                continue;
                            }
                        }

                        // End of frame:
                        isSubBlock = PopPushNext();
                        continue;
                    }

                    while (label > currentTransition.max)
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

                            outputAccumulator.Pop(currentFrame.outputNum);
                            currentFrame = stack[currentFrame.ord - 1];
                            currentTransition = currentFrame.transition;
                            isSubBlock = PopPushNext();
                            continue;
                        }

                        currentFrame.transitionIndex++;
                        automaton.GetNextTransition(currentTransition);
                        if (label < currentTransition.min)
                        {
                            int minTrans = currentTransition.min;
                            while (currentFrame.nextEnt < currentFrame.entCount)
                            {
                                isSubBlock = currentFrame.Next();
                                if ((suffixBytes[currentFrame.startBytePos] & 0xff) >= minTrans)
                                {
                                    continue;
                                }
                            }

                            // End of frame:
                            isSubBlock = PopPushNext();
                            continue;
                        }
                    }

                    if (commonSuffix != null && !isSubBlock)
                    {
                        int termLen = currentFrame.prefix + currentFrame.suffix;
                        if (termLen < commonSuffix.length)
                        {
                            // No match
                            isSubBlock = PopPushNext();
                            continue;
                        }

                        byte[] commonSuffixBytes = commonSuffix.bytes;
                        int lenInPrefix = commonSuffix.length - currentFrame.suffix;
                        if (!(commonSuffix.offset == 0))
                            Debug.Fail("commonSuffix.offset==0");
                        int suffixBytesPos;
                        int commonSuffixBytesPos = 0;
                        if (lenInPrefix > 0)
                        {
                            // A prefix of the common suffix overlaps with
                            // the suffix of the block prefix so we first
                            // test whether the prefix part matches:
                            byte[] termBytes = term.bytes;
                            int termBytesPos = currentFrame.prefix - lenInPrefix;
                            if (!(termBytesPos >= 0))
                                Debug.Fail("termBytesPos>=0");
                            int termBytesPosEnd = currentFrame.prefix;
                            while (termBytesPos < termBytesPosEnd)
                            {
                                if (termBytes[termBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                                {
                                    isSubBlock = PopPushNext();
                                    continue;
                                }
                            }

                            suffixBytesPos = currentFrame.startBytePos;
                        }
                        else
                        {
                            suffixBytesPos = currentFrame.startBytePos + currentFrame.suffix - commonSuffix.length;
                        }

                        // Test overlapping suffix part:
                        int commonSuffixBytesPosEnd = commonSuffix.length;
                        while (commonSuffixBytesPos < commonSuffixBytesPosEnd)
                        {
                            if (suffixBytes[suffixBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                            {
                                isSubBlock = PopPushNext();
                                continue;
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
                    state = currentTransition.dest;
                    int end = currentFrame.startBytePos + currentFrame.suffix;
                    for (int idx = currentFrame.startBytePos + 1; idx < end; idx++)
                    {
                        lastState = state;
                        state = runAutomaton.Step(state, suffixBytes[idx] & 0xff);
                        if (state == -1)
                        {
                            // No match
                            isSubBlock = PopPushNext();
                            continue;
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
                    if (!(savedStartTerm == null || term.CompareTo(savedStartTerm) > 0))
                        Debug.Fail("saveStartTerm=" + savedStartTerm.Utf8ToString() + " term=" + term.Utf8ToString());
                    return term;
                }
                else
                {
                }

                isSubBlock = PopPushNext();
            }
    }

    private void CopyTerm()
    {
        int len = currentFrame.prefix + currentFrame.suffix;
        if (term.bytes.Length < len)
        {
            term.bytes = ArrayUtil.Grow(term.bytes, len);
        }

        Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.bytes, currentFrame.prefix, currentFrame.suffix);
        term.length = len;
    }

    public override bool SeekExact(BytesRef text)
    {
        throw new NotSupportedException();
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    public override long Ord()
    {
        throw new NotSupportedException();
    }

    public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        throw new NotSupportedException();
    }
}