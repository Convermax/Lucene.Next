using static Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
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

namespace Lucene.Codecs.Blocktreeords;
internal sealed class OrdsIntersectTermsEnum : BaseTermsEnum
{
    internal readonly IndexInput @in;
    private OrdsIntersectTermsEnumFrame[] stack;
    private FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output>[] arcs = new FST.Arc<Output>[5];
    internal readonly ByteRunnable byteRunnable;
    internal readonly TransitionAccessor transitionAccessor;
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
        this.byteRunnable = compiled.GetByteRunnable();
        this.transitionAccessor = compiled.GetTransitionAccessor();
        commonSuffixRef = compiled.commonSuffixRef;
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

        FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = fr.index.GetFirstArc(arcs[0]);
        // Empty string prefix must have an output in the index!
        if (Asserts.Enabled && !(arc.IsFinal()))
            throw new InvalidOperationException("arc.IsFinal()");
        // Special pushFrame since it's the first one:
        OrdsIntersectTermsEnumFrame f = stack[0];
        f.fp = f.fpOrig = fr.rootBlockFP;
        f.prefix = 0;
        f.SetState(0);
        f.arc = arc;
        f.outputPrefix = arc.Output();
        f.Load(fr.rootCode);
        // for assert:
        if (Asserts.Enabled && !(SetSavedStartTerm(startTerm)))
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

    public override TermState TermState()
    {
        currentFrame.DecodeMetaData();
        return currentFrame.termState.Clone();
    }

    private OrdsIntersectTermsEnumFrame GetFrame(int ord)
    {
        if (ord >= stack.Length)
        {
            OrdsIntersectTermsEnumFrame[] next = new OrdsIntersectTermsEnumFrame[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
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

    private FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> GetArc(int ord)
    {
        if (ord >= arcs.Length)
        {
            FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output>[] next = new FST.Arc<Output>[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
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
        FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = currentFrame.arc;
        int idx = currentFrame.prefix;
        if (Asserts.Enabled && !(currentFrame.suffix > 0))
            throw new InvalidOperationException("currentFrame.suffix>0");
        Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output = currentFrame.outputPrefix;
        while (idx < f.prefix)
        {
            int target = term.bytes[idx] & 0xff;
            // TODO: we could be more efficient for the next()
            // case by using current arc as starting point,
            // passed to findTargetArc
            arc = fr.index.FindTargetArc(target, arc, GetArc(1 + idx), fstReader);
            if (Asserts.Enabled && !(arc != null))
                throw new InvalidOperationException("arc!=null");
            output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
            idx++;
        }

        f.arc = arc;
        f.outputPrefix = output;
        if (Asserts.Enabled && !(arc.IsFinal()))
            throw new InvalidOperationException("arc.IsFinal()");
        f.Load(OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()));
        return f;
    }

    public override BytesRef Term()
    {
        return term;
    }

    public override int DocFreq()
    {
        // if (DEBUG) System.out.println("BTIR.docFreq");
        currentFrame.DecodeMetaData();
        // if (DEBUG) System.out.println("  return " + currentFrame.termState.docFreq);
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
        if (term.length < target.length)
        {
            term.bytes = ArrayUtil.Grow(term.bytes, target.length);
        }

        FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = arcs[0];
        if (Asserts.Enabled && !(arc == currentFrame.arc))
            throw new InvalidOperationException("arc==currentFrame.arc");
        for (int idx = 0; idx <= target.length; idx++)
        {
            while (true)
            {
                int savePos = currentFrame.suffixesReader.GetPosition();
                int saveStartBytePos = currentFrame.startBytePos;
                int saveSuffix = currentFrame.suffix;
                long saveLastSubFP = currentFrame.lastSubFP;
                int saveTermBlockOrd = currentFrame.termState.termBlockOrd;
                bool isSubBlock = currentFrame.Next();
                // if (DEBUG) System.out.println("    cycle ent=" + currentFrame.nextEnt + " (of " +
                // currentFrame.entCount + ") prefix=" + currentFrame.prefix + " suffix=" +
                // currentFrame.suffix + " isBlock=" + isSubBlock + " firstLabel=" + (currentFrame.suffix ==
                // 0 ? "" : (currentFrame.suffixBytes[currentFrame.startBytePos])&0xff));
                term.length = currentFrame.prefix + currentFrame.suffix;
                if (term.bytes.Length < term.length)
                {
                    term.bytes = ArrayUtil.Grow(term.bytes, term.length);
                }

                Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.bytes, currentFrame.prefix, currentFrame.suffix);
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
                        currentFrame.suffixesReader.SetPosition(savePos);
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

        if (Asserts.Enabled && !(false))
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
                        currentFrame.curTransitionMax = currentFrame.transition.max; // if (DEBUG) System.out.println("      next trans=" +
                    // currentFrame.transitions[currentFrame.transitionIndex]);
                    }
                }

                // First test the common suffix, if set:
                if (commonSuffixRef != null && !isSubBlock)
                {
                    int termLen = currentFrame.prefix + currentFrame.suffix;
                    if (termLen < commonSuffixRef.length)
                    {
                        // No match
                        // if (DEBUG) {
                        //   System.out.println("      skip: common suffix length");
                        // }
                        goto nextTerm;
                    }

                    byte[] suffixBytes = currentFrame.suffixBytes;
                    byte[] commonSuffixBytes = commonSuffixRef.bytes;
                    int lenInPrefix = commonSuffixRef.length - currentFrame.suffix;
                    if (Asserts.Enabled && !(commonSuffixRef.offset == 0))
                        throw new InvalidOperationException("commonSuffixRef.offset==0");
                    int suffixBytesPos;
                    int commonSuffixBytesPos = 0;
                    if (lenInPrefix > 0)
                    {
                        // A prefix of the common suffix overlaps with
                        // the suffix of the block prefix so we first
                        // test whether the prefix part matches:
                        byte[] termBytes = term.bytes;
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
                        suffixBytesPos = currentFrame.startBytePos + currentFrame.suffix - commonSuffixRef.length;
                    }

                    // Test overlapping suffix part:
                    int commonSuffixBytesPosEnd = commonSuffixRef.length;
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

    public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        throw new NotSupportedException();
    }
}