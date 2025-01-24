using static Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
internal sealed class OrdsIntersectTermsEnum : BaseTermsEnum
{
    internal readonly IndexInput @in;
    private OrdsIntersectTermsEnumFrame[] stack;
    private FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output>[] arcs = new FST.Arc[5];
    internal readonly ByteRunnable byteRunnable;
    protected readonly TransitionAccessor transitionAccessor;
    private readonly BytesRef commonSuffixRef;
    private OrdsIntersectTermsEnumFrame currentFrame;
    private readonly BytesRef term = new BytesRef();
    private readonly FST.BytesReader fstReader;
    internal readonly OrdsFieldReader fr;
    private BytesRef savedStartTerm;
    // regexp foo*bar must be at least length 6 bytes
    public OrdsIntersectTermsEnum(OrdsFieldReader fr, CompiledAutomaton compiled, BytesRef startTerm)
    {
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
            arcs[arcIdx] = new FST.Arc();
        }

        if (fr.index == null)
        {
            fstReader = null;
        }
        else
        {
            fstReader = fr.index.GetBytesReader();
        }

        FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = fr.index.GetFirstArc(arcs[0]);
        // Empty string prefix must have an output in the index!
        if (!(arc.IsFinal()))
            throw new InvalidOperationException();
        // Special pushFrame since it's the first one:
        OrdsIntersectTermsEnumFrame f = stack[0];
        f.fp = f.fpOrig = fr.rootBlockFP;
        f.prefix = 0;
        f.SetState(0);
        f.arc = arc;
        f.outputPrefix = arc.Output();
        f.Load(fr.rootCode);
        // for assert:
        if (!(SetSavedStartTerm(startTerm)))
            throw new InvalidOperationException();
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

        if (!(stack[ord].ord == ord))
            throw new InvalidOperationException();
        return stack[ord];
    }

    private FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> GetArc(int ord)
    {
        if (ord >= arcs.Length)
        {
            FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output>[] next = new FST.Arc[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(arcs, 0, next, 0, arcs.Length);
            for (int arcOrd = arcs.Length; arcOrd < next.Length; arcOrd++)
            {
                next[arcOrd] = new FST.Arc();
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
        // possible:
        FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = currentFrame.arc;
        int idx = currentFrame.prefix;
        if (!(currentFrame.suffix > 0))
            throw new InvalidOperationException();
        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output = currentFrame.outputPrefix;
        while (idx < f.prefix)
        {
            int target = term.bytes[idx] & 0xff;
            // passed to findTargetArc
            arc = fr.index.FindTargetArc(target, arc, GetArc(1 + idx), fstReader);
            if (!(arc != null))
                throw new InvalidOperationException();
            output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
            idx++;
        }

        f.arc = arc;
        f.outputPrefix = output;
        if (!(arc.IsFinal()))
            throw new InvalidOperationException();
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
            if (!(state != -1))
                throw new InvalidOperationException();
        }

        return state;
    }

    // seekFloor!
    private void SeekToStartTerm(BytesRef target)
    {
        // if (DEBUG) System.out.println("seek to startTerm=" + target.utf8ToString());
        if (!(currentFrame.ord == 0))
            throw new InvalidOperationException();
        if (term.length < target.length)
        {
            term.bytes = ArrayUtil.Grow(term.bytes, target.length);
        }

        FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = arcs[0];
        if (!(arc == currentFrame.arc))
            throw new InvalidOperationException();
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
                // 0 ? "" : (currentFrame.suffixBytes[currentFrame.startBytePos])&0xff));
                term.length = currentFrame.prefix + currentFrame.suffix;
                if (term.bytes.Length < term.length)
                {
                    term.bytes = ArrayUtil.Grow(term.bytes, term.length);
                }

                Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.bytes, currentFrame.prefix, currentFrame.suffix);
                if (isSubBlock && StringHelper.StartsWith(target, term))
                {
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
                                // ToStringUtils.bytesRefToString(term));
                                return;
                            }
                        }

                        continue;
                    }
                    else if (cmp == 0)
                    {
                        // ToStringUtils.bytesRefToString(term));
                        return;
                    }
                    else
                    {
                        // requested term
                        currentFrame.nextEnt--;
                        currentFrame.lastSubFP = saveLastSubFP;
                        currentFrame.startBytePos = saveStartBytePos;
                        currentFrame.suffix = saveSuffix;
                        currentFrame.suffixesReader.SetPosition(savePos);
                        currentFrame.termState.termBlockOrd = saveTermBlockOrd;
                        Array.Copy(currentFrame.suffixBytes, currentFrame.startBytePos, term.bytes, currentFrame.prefix, currentFrame.suffix);
                        term.length = currentFrame.prefix + currentFrame.suffix;
                        // next() will simply skip the frame anyway
                        return;
                    }
                }
            }
        }

        if (!(false))
            throw new InvalidOperationException();
    }

    public override BytesRef Next()
    {
        nextTerm:
            while (true)
            {
                // Pop finished frames
                while (currentFrame.nextEnt == currentFrame.entCount)
                {
                    if (!currentFrame.isLastInFloor)
                    {
                        // if (DEBUG) System.out.println("    next-floor-block");
                        currentFrame.LoadNextFloorBlock();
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
                        if (!(currentFrame.lastSubFP == lastFP))
                            throw new InvalidOperationException();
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
                            // sneaky!  forces a pop above
                            currentFrame.isLastInFloor = true;
                            currentFrame.nextEnt = currentFrame.entCount;
                            continue;
                        }

                        currentFrame.transitionIndex++;
                        transitionAccessor.GetNextTransition(currentFrame.transition);
                        currentFrame.curTransitionMax = currentFrame.transition.max;
                    }
                }

                // First test the common suffix, if set:
                if (commonSuffixRef != null && !isSubBlock)
                {
                    int termLen = currentFrame.prefix + currentFrame.suffix;
                    if (termLen < commonSuffixRef.length)
                    {
                        // }
                        continue;
                    }

                    byte[] suffixBytes = currentFrame.suffixBytes;
                    byte[] commonSuffixBytes = commonSuffixRef.bytes;
                    int lenInPrefix = commonSuffixRef.length - currentFrame.suffix;
                    if (!(commonSuffixRef.offset == 0))
                        throw new InvalidOperationException();
                    int suffixBytesPos;
                    int commonSuffixBytesPos = 0;
                    if (lenInPrefix > 0)
                    {
                        // test whether the prefix part matches:
                        byte[] termBytes = term.bytes;
                        int termBytesPos = currentFrame.prefix - lenInPrefix;
                        if (!(termBytesPos >= 0))
                            throw new InvalidOperationException();
                        int termBytesPosEnd = currentFrame.prefix;
                        while (termBytesPos < termBytesPosEnd)
                        {
                            if (termBytes[termBytesPos++] != commonSuffixBytes[commonSuffixBytesPos++])
                            {
                                // }
                                continue;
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
                            // }
                            continue;
                        }
                    }
                }

                // See if the term prefix matches the automaton:
                int state = currentFrame.state;
                for (int idx = 0; idx < currentFrame.suffix; idx++)
                {
                    state = byteRunnable.Step(state, currentFrame.suffixBytes[currentFrame.startBytePos + idx] & 0xff);
                    if (state == -1)
                    {
                        // System.out.println("    no s=" + state);
                        continue;
                    }
                    else
                    {
                    }
                }

                if (isSubBlock)
                {
                    // + currentFrame.lastSubFP);
                    CopyTerm();
                    currentFrame = PushFrame(state);
                }
                else if (byteRunnable.IsAccept(state))
                {
                    CopyTerm();
                    // ToStringUtils.bytesRefToString(term));
                    if (!(savedStartTerm == null || term.CompareTo(savedStartTerm) > 0))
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

    public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
    {
        throw new NotSupportedException();
    }
}