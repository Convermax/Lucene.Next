using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
internal sealed class SegmentTermsEnum : BaseTermsEnum
{
    // Lazy init:
    internal IndexInput @in;
    private SegmentTermsEnumFrame[] stack;
    private readonly SegmentTermsEnumFrame staticFrame;
    internal SegmentTermsEnumFrame currentFrame;
    internal bool termExists;
    internal readonly FieldReader fr;
    private int targetBeforeCurrentLength;
    private readonly OutputAccumulator outputAccumulator = new OutputAccumulator();
    // What prefix of the current term was present in the index; when we only next() through the
    // index, this stays at 0.  It's only set when
    // we seekCeil/Exact:
    private int validIndexPrefix;
    // assert only:
    private bool eof;
    internal readonly BytesRefBuilder term = new BytesRefBuilder();
    private readonly FST.BytesReader fstReader;
    private FST.Arc<BytesRef>[] arcs = new FST.Arc[1];
    public SegmentTermsEnum(FieldReader fr)
    {
        this.fr = fr;
        // if (DEBUG) {
        //   System.out.println("BTTR.init seg=" + fr.parent.segment);
        // }
        stack = new SegmentTermsEnumFrame[0];
        // Used to hold seek by TermState, or cached seek
        staticFrame = new SegmentTermsEnumFrame(this, -1);
        if (fr.index == null)
        {
            fstReader = null;
        }
        else
        {
            fstReader = fr.index.GetBytesReader();
        }

        // Init w/ root block; don't use index since it may
        // not (and need not) have been loaded
        for (int arcIdx = 0; arcIdx < arcs.Length; arcIdx++)
        {
            arcs[arcIdx] = new FST.Arc();
        }

        currentFrame = staticFrame;
        FST.Arc<BytesRef> arc;
        if (fr.index != null)
        {
            arc = fr.index.GetFirstArc(arcs[0]);
            // Empty string prefix must have an output in the index!
            if (!(arc.IsFinal()))
                Debug.Fail("arc.IsFinal()");
        }
        else
        {
            arc = null;
        }

        // currentFrame = pushFrame(arc, rootCode, 0);
        // currentFrame.loadBlock();
        validIndexPrefix = 0; // if (DEBUG) {
    //   System.out.println("init frame state " + currentFrame.ord);
    //   printSeekState();
    // }
    // System.out.println();
    // computeBlockStats().print(System.out);
    }

    // Not private to avoid synthetic access$NNN methods
    internal void InitIndexInput()
    {
        if (this.@in == null)
        {
            this.@in = fr.parent.termsIn.Clone();
        }
    }

    /// <summary>
    /// Runs next() through the entire terms dict, computing aggregate statistics.
    /// </summary>
    public Stats ComputeBlockStats()
    {
        Stats stats = new Stats(fr.parent.segment, fr.fieldInfo.name);
        if (fr.index != null)
        {
            stats.indexNumBytes = fr.index.RamBytesUsed();
        }

        currentFrame = staticFrame;
        FST.Arc<BytesRef> arc;
        if (fr.index != null)
        {
            arc = fr.index.GetFirstArc(arcs[0]);
            // Empty string prefix must have an output in the index!
            if (!(arc.IsFinal()))
                Debug.Fail("arc.IsFinal()");
        }
        else
        {
            arc = null;
        }

        // Empty string prefix must have an output in the
        // index!
        currentFrame = PushFrame(arc, fr.rootCode, 0);
        currentFrame.fpOrig = currentFrame.fp;
        currentFrame.LoadBlock();
        validIndexPrefix = 0;
        stats.StartBlock(currentFrame, !currentFrame.isLastInFloor);
        allTerms:
            while (true)
            {
                // Pop finished blocks
                while (currentFrame.nextEnt == currentFrame.entCount)
                {
                    stats.EndBlock(currentFrame);
                    if (!currentFrame.isLastInFloor)
                    {
                        // Advance to next floor block
                        currentFrame.LoadNextFloorBlock();
                        stats.StartBlock(currentFrame, true);
                        break;
                    }
                    else
                    {
                        if (currentFrame.ord == 0)
                        {
                            break;
                        }

                        long lastFP = currentFrame.fpOrig;
                        currentFrame = stack[currentFrame.ord - 1];
                        if (!(lastFP == currentFrame.lastSubFP))
                            Debug.Fail("lastFP==currentFrame.lastSubFP"); // if (DEBUG) {
                    //   System.out.println("  reset validIndexPrefix=" + validIndexPrefix);
                    // }
                    }
                }

                while (true)
                {
                    if (currentFrame.Next())
                    {
                        // Push to new block:
                        currentFrame = PushFrame(null, currentFrame.lastSubFP, term.Length());
                        currentFrame.fpOrig = currentFrame.fp;
                        // This is a "next" frame -- even if it's
                        // floor'd we must pretend it isn't so we don't
                        // try to scan to the right floor frame:
                        currentFrame.LoadBlock();
                        stats.StartBlock(currentFrame, !currentFrame.isLastInFloor);
                    }
                    else
                    {
                        stats.Term(term.Get());
                        break;
                    }
                }
            }

        stats.Finish();
        // Put root frame back:
        currentFrame = staticFrame;
        if (fr.index != null)
        {
            arc = fr.index.GetFirstArc(arcs[0]);
            // Empty string prefix must have an output in the index!
            if (!(arc.IsFinal()))
                Debug.Fail("arc.IsFinal()");
        }
        else
        {
            arc = null;
        }

        currentFrame = PushFrame(arc, fr.rootCode, 0);
        currentFrame.Rewind();
        currentFrame.LoadBlock();
        validIndexPrefix = 0;
        term.Clear();
        return stats;
    }

    private SegmentTermsEnumFrame GetFrame(int ord)
    {
        if (ord >= stack.Length)
        {
            SegmentTermsEnumFrame[] next = new SegmentTermsEnumFrame[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(stack, 0, next, 0, stack.Length);
            for (int stackOrd = stack.Length; stackOrd < next.Length; stackOrd++)
            {
                next[stackOrd] = new SegmentTermsEnumFrame(this, stackOrd);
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

    internal SegmentTermsEnumFrame PushFrame(FST.Arc<BytesRef> arc, BytesRef frameData, int length)
    {
        outputAccumulator.Reset();
        outputAccumulator.Push(frameData);
        return PushFrame(arc, length);
    }

    // Pushes a frame we seek'd to
    internal SegmentTermsEnumFrame PushFrame(FST.Arc<BytesRef> arc, int length)
    {
        outputAccumulator.PrepareRead();
        long code = fr.ReadVLongOutput(outputAccumulator);
        long fpSeek = code >>> Lucene90BlockTreeTermsReader.OUTPUT_FLAGS_NUM_BITS;
        SegmentTermsEnumFrame f = GetFrame(1 + currentFrame.ord);
        f.hasTerms = (code & Lucene90BlockTreeTermsReader.OUTPUT_FLAG_HAS_TERMS) != 0;
        f.hasTermsOrig = f.hasTerms;
        f.isFloor = (code & Lucene90BlockTreeTermsReader.OUTPUT_FLAG_IS_FLOOR) != 0;
        if (f.isFloor)
        {
            f.SetFloorData(outputAccumulator);
        }

        PushFrame(arc, fpSeek, length);
        return f;
    }

    // Pushes next'd frame or seek'd frame; we later
    // lazy-load the frame only when needed
    internal SegmentTermsEnumFrame PushFrame(FST.Arc<BytesRef> arc, long fp, int length)
    {
        SegmentTermsEnumFrame f = GetFrame(1 + currentFrame.ord);
        f.arc = arc;
        if (f.fpOrig == fp && f.nextEnt != -1)
        {
            // if (DEBUG) System.out.println("      push reused frame ord=" + f.ord + " fp=" + f.fp +
            // " isFloor?=" + f.isFloor + " hasTerms=" + f.hasTerms + " pref=" + term + " nextEnt=" +
            // f.nextEnt + " targetBeforeCurrentLength=" + targetBeforeCurrentLength + " term.length=" +
            // term.length + " vs prefix=" + f.prefix);
            // if (f.prefix > targetBeforeCurrentLength) {
            if (f.ord > targetBeforeCurrentLength)
            {
                f.Rewind();
            }
            else
            {
            }

            if (!(length == f.prefixLength))
                Debug.Fail("length==f.prefixLength");
        }
        else
        {
            f.nextEnt = -1;
            f.prefixLength = length;
            f.state.termBlockOrd = 0;
            f.fpOrig = f.fp = fp;
            f.lastSubFP = -1; // if (DEBUG) {
        //   final int sav = term.length;
        //   term.length = length;
        //   System.out.println("      push new frame ord=" + f.ord + " fp=" + f.fp + " hasTerms=" +
        // f.hasTerms + " isFloor=" + f.isFloor + " pref=" + ToStringUtils.bytesRefToString(term));
        //   term.length = sav;
        // }
        }

        return f;
    }

    // asserts only
    private bool ClearEOF()
    {
        eof = false;
        return true;
    }

    // asserts only
    private bool SetEOF()
    {
        eof = true;
        return true;
    }

    private IOBooleanSupplier PrepareSeekExact(BytesRef target, bool prefetch)
    {
        if (fr.index == null)
        {
            throw new InvalidOperationException("terms index was not loaded");
        }

        if (fr.Count() > 0 && (target.CompareTo(fr.GetMin()) < 0 || target.CompareTo(fr.GetMax()) > 0))
        {
            return null;
        }

        term.Grow(1 + target.length);
        if (!(ClearEOF()))
            Debug.Fail("ClearEOF()");
        FST.Arc<BytesRef> arc;
        int targetUpto;
        targetBeforeCurrentLength = currentFrame.ord;
        outputAccumulator.Reset();
        if (currentFrame != staticFrame)
        {
            arc = arcs[0];
            if (!(arc.IsFinal()))
                Debug.Fail("arc.IsFinal()");
            outputAccumulator.Push(arc.Output());
            targetUpto = 0;
            SegmentTermsEnumFrame lastFrame = stack[0];
            if (!(validIndexPrefix <= term.Length()))
                Debug.Fail("validIndexPrefix<=term.Length()");
            int targetLimit = Math.Min(target.length, validIndexPrefix);
            int cmp = 0;
            // First compare up to valid seek frames:
            while (targetUpto < targetLimit)
            {
                cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.bytes[target.offset + targetUpto] & 0xFF);
                // if (DEBUG) {
                //    System.out.println("    cycle targetUpto=" + targetUpto + " (vs limit=" + targetLimit
                // + ") cmp=" + cmp + " (targetLabel=" + (char) (target.bytes[target.offset + targetUpto]) +
                // " vs termLabel=" + (char) (term.bytes[targetUpto]) + ")"   + " arc.output=" + arc.output
                // + " output=" + output);
                // }
                if (cmp != 0)
                {
                    break;
                }

                arc = arcs[1 + targetUpto];
                if (!(arc.Label() == (target.bytes[target.offset + targetUpto] & 0xFF)))
                    Debug.Fail("arc.label=" + (char)(arc.Label()) + " targetLabel=" + (char)((target.bytes[target.offset + targetUpto] & 0xFF)));
                outputAccumulator.Push(arc.Output());
                if (arc.IsFinal())
                {
                    lastFrame = stack[1 + lastFrame.ord];
                }

                targetUpto++;
            }

            if (cmp == 0)
            {
                // Second compare the rest of the term, but
                // don't save arc/output/frame; we only do this
                // to find out if the target term is before,
                // equal or after the current term
                cmp = DummyArrays.CompareUnsigned(term.Bytes(), targetUpto, term.Length(), target.bytes, target.offset + targetUpto, target.offset + target.length);
            }

            if (cmp < 0)
            {
                // Common case: target term is after current
                // term, ie, app is seeking multiple terms
                // in sorted order
                // if (DEBUG) {
                //   System.out.println("  target is after current (shares prefixLen=" + targetUpto + ");
                // frame.ord=" + lastFrame.ord);
                // }
                currentFrame = lastFrame;
            }
            else if (cmp > 0)
            {
                // Uncommon case: target term
                // is before current term; this means we can
                // keep the currentFrame but we must rewind it
                // (so we scan from the start)
                targetBeforeCurrentLength = lastFrame.ord;
                // if (DEBUG) {
                //   System.out.println("  target is before current (shares prefixLen=" + targetUpto + ");
                // rewind frame ord=" + lastFrame.ord);
                // }
                currentFrame = lastFrame;
                currentFrame.Rewind();
            }
            else
            {
                // Target is exactly the same as current term
                if (!(term.Length() == target.length))
                    Debug.Fail("term.Length()==target.length");
                if (termExists)
                {
                    // if (DEBUG) {
                    //   System.out.println("  target is same as current; return true");
                    // }
                    return (() => true);
                }
                else
                {
                } // validIndexPrefix = currentFrame.depth;
            // term.length = target.length;
            // return termExists;
            }
        }
        else
        {
            targetBeforeCurrentLength = -1;
            arc = fr.index.GetFirstArc(arcs[0]);
            // Empty string prefix must have an output (block) in the index!
            if (!(arc.IsFinal()))
                Debug.Fail("arc.IsFinal()");
            if (!(arc.Output() != null))
                Debug.Fail("arc.Output()!=null");
            outputAccumulator.Push(arc.Output());
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            outputAccumulator.Push(arc.NextFinalOutput());
            currentFrame = PushFrame(arc, 0);
            outputAccumulator.Pop(arc.NextFinalOutput());
        }

        // if (DEBUG) {
        //   System.out.println("  start index loop targetUpto=" + targetUpto + " output=" + output +
        // " currentFrame.ord=" + currentFrame.ord + " targetBeforeCurrentLength=" +
        // targetBeforeCurrentLength);
        // }
        // We are done sharing the common prefix with the incoming target and where we are currently
        // seek'd; now continue walking the index:
        while (targetUpto < target.length)
        {
            int targetLabel = target.bytes[target.offset + targetUpto] & 0xFF;
            FST.Arc<BytesRef> nextArc = fr.index.FindTargetArc(targetLabel, arc, GetArc(1 + targetUpto), fstReader);
            if (nextArc == null)
            {
                validIndexPrefix = currentFrame.prefixLength;
                currentFrame.ScanToFloorFrame(target);
                if (!currentFrame.hasTerms)
                {
                    termExists = false;
                    term.SetByteAt(targetUpto, (byte)(targetLabel));
                    term.SetLength(1 + targetUpto);
                    // if (DEBUG) {
                    //   System.out.println("  FAST NOT_FOUND term=" + ToStringUtils.bytesRefToString(term));
                    // }
                    return null;
                }

                if (prefetch)
                {
                    currentFrame.PrefetchBlock();
                }

                return (() =>
                {
                    currentFrame.LoadBlock();
                    Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, true);
                    if (result == SeekStatus.FOUND)
                    {
                        // if (DEBUG) {
                        //   System.out.println("  return FOUND term=" + term.utf8ToString() + " " + term);
                        // }
                        return true;
                    }
                    else
                    {
                        // if (DEBUG) {
                        //   System.out.println("  got " + result + "; return NOT_FOUND term=" +
                        // ToStringUtils.bytesRefToString(term));
                        // }
                        return false;
                    }
                });
            }
            else
            {
                // Follow this arc
                arc = nextArc;
                term.SetByteAt(targetUpto, (byte)(targetLabel));
                // Aggregate output as we go:
                if (!(arc.Output() != null))
                    Debug.Fail("arc.Output()!=null");
                outputAccumulator.Push(arc.Output());
                // if (DEBUG) {
                //   System.out.println("    index: follow label=" + toHex(target.bytes[target.offset +
                // targetUpto]&0xff) + " arc.output=" + arc.output + " arc.nfo=" + arc.nextFinalOutput);
                // }
                targetUpto++;
                if (arc.IsFinal())
                {
                    // if (DEBUG) System.out.println("    arc is final!");
                    outputAccumulator.Push(arc.NextFinalOutput());
                    currentFrame = PushFrame(arc, targetUpto);
                    outputAccumulator.Pop(arc.NextFinalOutput()); // if (DEBUG) System.out.println("    curFrame.ord=" + currentFrame.ord + " hasTerms=" +
                // currentFrame.hasTerms);
                }
            }
        }

        // validIndexPrefix = targetUpto;
        validIndexPrefix = currentFrame.prefixLength;
        currentFrame.ScanToFloorFrame(target);
        // Target term is entirely contained in the index:
        if (!currentFrame.hasTerms)
        {
            termExists = false;
            term.SetLength(targetUpto);
            // if (DEBUG) {
            //   System.out.println("  FAST NOT_FOUND term=" + ToStringUtils.bytesRefToString(term));
            // }
            return null;
        }

        if (prefetch)
        {
            currentFrame.PrefetchBlock();
        }

        return (() =>
        {
            currentFrame.LoadBlock();
            Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, true);
            if (result == SeekStatus.FOUND)
            {
                // if (DEBUG) {
                //   System.out.println("  return FOUND term=" + term.utf8ToString() + " " + term);
                // }
                return true;
            }
            else
            {
                return false;
            }
        });
    }

    public override IOBooleanSupplier PrepareSeekExact(BytesRef target)
    {
        return PrepareSeekExact(target, true);
    }

    public override bool SeekExact(BytesRef target)
    {
        IOBooleanSupplier termExistsSupplier = PrepareSeekExact(target, false);
        return termExistsSupplier != null && termExistsSupplier.Get();
    }

    public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef target)
    {
        if (fr.index == null)
        {
            throw new InvalidOperationException("terms index was not loaded");
        }

        term.Grow(1 + target.length);
        if (!(ClearEOF()))
            Debug.Fail("ClearEOF()");
        FST.Arc<BytesRef> arc;
        int targetUpto;
        targetBeforeCurrentLength = currentFrame.ord;
        outputAccumulator.Reset();
        if (currentFrame != staticFrame)
        {
            arc = arcs[0];
            if (!(arc.IsFinal()))
                Debug.Fail("arc.IsFinal()");
            outputAccumulator.Push(arc.Output());
            targetUpto = 0;
            SegmentTermsEnumFrame lastFrame = stack[0];
            if (!(validIndexPrefix <= term.Length()))
                Debug.Fail("validIndexPrefix<=term.Length()");
            int targetLimit = Math.Min(target.length, validIndexPrefix);
            int cmp = 0;
            // First compare up to valid seek frames:
            while (targetUpto < targetLimit)
            {
                cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.bytes[target.offset + targetUpto] & 0xFF);
                // if (DEBUG) {
                // System.out.println("    cycle targetUpto=" + targetUpto + " (vs limit=" + targetLimit +
                // ") cmp=" + cmp + " (targetLabel=" + (char) (target.bytes[target.offset + targetUpto]) +
                // " vs termLabel=" + (char) (term.byteAt(targetUpto)) + ")"   + " arc.output=" + arc.output
                // + " output=" + output);
                // }
                if (cmp != 0)
                {
                    break;
                }

                arc = arcs[1 + targetUpto];
                if (!(arc.Label() == (target.bytes[target.offset + targetUpto] & 0xFF)))
                    Debug.Fail("arc.label=" + (char)(arc.Label()) + " targetLabel=" + (char)((target.bytes[target.offset + targetUpto] & 0xFF)));
                outputAccumulator.Push(arc.Output());
                if (arc.IsFinal())
                {
                    lastFrame = stack[1 + lastFrame.ord];
                }

                targetUpto++;
            }

            if (cmp == 0)
            {
                // Second compare the rest of the term, but
                // don't save arc/output/frame:
                cmp = DummyArrays.CompareUnsigned(term.Bytes(), targetUpto, term.Length(), target.bytes, target.offset + targetUpto, target.offset + target.length);
            }

            if (cmp < 0)
            {
                // Common case: target term is after current
                // term, ie, app is seeking multiple terms
                // in sorted order
                // if (DEBUG) {
                // System.out.println("  target is after current (shares prefixLen=" + targetUpto + ");
                // clear frame.scanned ord=" + lastFrame.ord);
                // }
                currentFrame = lastFrame;
            }
            else if (cmp > 0)
            {
                // Uncommon case: target term
                // is before current term; this means we can
                // keep the currentFrame but we must rewind it
                // (so we scan from the start)
                targetBeforeCurrentLength = 0;
                // if (DEBUG) {
                // System.out.println("  target is before current (shares prefixLen=" + targetUpto + ");
                // rewind frame ord=" + lastFrame.ord);
                // }
                currentFrame = lastFrame;
                currentFrame.Rewind();
            }
            else
            {
                // Target is exactly the same as current term
                if (!(term.Length() == target.length))
                    Debug.Fail("term.Length()==target.length");
                if (termExists)
                {
                    // if (DEBUG) {
                    // System.out.println("  target is same as current; return FOUND");
                    // }
                    return SeekStatus.FOUND;
                }
                else
                {
                }
            }
        }
        else
        {
            targetBeforeCurrentLength = -1;
            arc = fr.index.GetFirstArc(arcs[0]);
            // Empty string prefix must have an output (block) in the index!
            if (!(arc.IsFinal()))
                Debug.Fail("arc.IsFinal()");
            if (!(arc.Output() != null))
                Debug.Fail("arc.Output()!=null");
            outputAccumulator.Push(arc.Output());
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            outputAccumulator.Push(arc.NextFinalOutput());
            currentFrame = PushFrame(arc, 0);
            outputAccumulator.Pop(arc.NextFinalOutput());
        }

        // if (DEBUG) {
        // System.out.println("  start index loop targetUpto=" + targetUpto + " output=" + output +
        // " currentFrame.ord+1=" + currentFrame.ord + " targetBeforeCurrentLength=" +
        // targetBeforeCurrentLength);
        // }
        // We are done sharing the common prefix with the incoming target and where we are currently
        // seek'd; now continue walking the index:
        while (targetUpto < target.length)
        {
            int targetLabel = target.bytes[target.offset + targetUpto] & 0xFF;
            FST.Arc<BytesRef> nextArc = fr.index.FindTargetArc(targetLabel, arc, GetArc(1 + targetUpto), fstReader);
            if (nextArc == null)
            {
                validIndexPrefix = currentFrame.prefixLength;
                currentFrame.ScanToFloorFrame(target);
                currentFrame.LoadBlock();
                // if (DEBUG) System.out.println("  now scanToTerm");
                Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, false);
                if (result == SeekStatus.END)
                {
                    term.CopyBytes(target);
                    termExists = false;
                    if (Next() != null)
                    {
                        // if (DEBUG) {
                        // System.out.println("  return NOT_FOUND term=" +
                        // ToStringUtils.bytesRefToString(term));
                        // }
                        return SeekStatus.NOT_FOUND;
                    }
                    else
                    {
                        // if (DEBUG) {
                        // System.out.println("  return END");
                        // }
                        return SeekStatus.END;
                    }
                }
                else
                {
                    // if (DEBUG) {
                    // System.out.println("  return " + result + " term=" +
                    // ToStringUtils.bytesRefToString(term));
                    // }
                    return result;
                }
            }
            else
            {
                // Follow this arc
                term.SetByteAt(targetUpto, (byte)(targetLabel));
                arc = nextArc;
                // Aggregate output as we go:
                if (!(arc.Output() != null))
                    Debug.Fail("arc.Output()!=null");
                outputAccumulator.Push(arc.Output());
                // if (DEBUG) {
                // System.out.println("    index: follow label=" + (target.bytes[target.offset +
                // targetUpto]&0xff) + " arc.output=" + arc.output + " arc.nfo=" + arc.nextFinalOutput);
                // }
                targetUpto++;
                if (arc.IsFinal())
                {
                    // if (DEBUG) System.out.println("    arc is final!");
                    outputAccumulator.Push(arc.NextFinalOutput());
                    currentFrame = PushFrame(arc, targetUpto);
                    outputAccumulator.Pop(arc.NextFinalOutput()); // if (DEBUG) System.out.println("    curFrame.ord=" + currentFrame.ord + " hasTerms=" +
                // currentFrame.hasTerms);
                }
            }
        }

        // validIndexPrefix = targetUpto;
        validIndexPrefix = currentFrame.prefixLength;
        currentFrame.ScanToFloorFrame(target);
        currentFrame.LoadBlock();
        Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, false);
        if (result == SeekStatus.END)
        {
            term.CopyBytes(target);
            termExists = false;
            if (Next() != null)
            {
                // if (DEBUG) {
                // System.out.println("  return NOT_FOUND term=" + term.get().utf8ToString() + " " + term);
                // }
                return SeekStatus.NOT_FOUND;
            }
            else
            {
                // if (DEBUG) {
                // System.out.println("  return END");
                // }
                return SeekStatus.END;
            }
        }
        else
        {
            return result;
        }
    }

    private void PrintSeekState(System.IO.Stream @out)
    {
        if (currentFrame == staticFrame)
        {
            @out.Println("  no prior seek");
        }
        else
        {
            @out.Println("  prior seek state:");
            int ord = 0;
            bool isSeekFrame = true;
            while (true)
            {
                SegmentTermsEnumFrame f = GetFrame(ord);
                if (!(f != null))
                    Debug.Fail("f!=null");
                BytesRef prefix = new BytesRef(term.Get().bytes, 0, f.prefixLength);
                if (f.nextEnt == -1)
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek)" : "(next)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefixLength + " prefix=" + prefix + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " code=" + ((f.fp << Lucene90BlockTreeTermsReader.OUTPUT_FLAGS_NUM_BITS) + (f.hasTerms ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_HAS_TERMS : 0) + (f.isFloor ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_IS_FLOOR : 0)) + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.GetTermBlockOrd());
                }
                else
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek, loaded)" : "(next, loaded)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefixLength + " prefix=" + prefix + " nextEnt=" + f.nextEnt + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " code=" + ((f.fp << Lucene90BlockTreeTermsReader.OUTPUT_FLAGS_NUM_BITS) + (f.hasTerms ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_HAS_TERMS : 0) + (f.isFloor ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_IS_FLOOR : 0)) + " lastSubFP=" + f.lastSubFP + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.GetTermBlockOrd());
                }

                if (fr.index != null)
                {
                    if (!(!isSeekFrame || f.arc != null))
                        Debug.Fail("isSeekFrame=" + isSeekFrame + " f.arc=" + f.arc);
                    if (f.prefixLength > 0 && isSeekFrame && f.arc.Label() != (term.ByteAt(f.prefixLength - 1) & 0xFF))
                    {
                        @out.Println("      broken seek state: arc.label=" + (char)(f.arc.Label()) + " vs term byte=" + (char)((term.ByteAt(f.prefixLength - 1) & 0xFF)));
                        throw new Exception("seek state is broken");
                    }

                    BytesRef output = Util.Get(fr.index, prefix);
                    if (output == null)
                    {
                        @out.Println("      broken seek state: prefix is not final in index");
                        throw new Exception("seek state is broken");
                    }
                    else if (isSeekFrame && !f.isFloor)
                    {
                        ByteArrayDataInput reader = new ByteArrayDataInput(output.bytes, output.offset, output.length);
                        long codeOrig = fr.ReadVLongOutput(reader);
                        long code = (f.fp << Lucene90BlockTreeTermsReader.OUTPUT_FLAGS_NUM_BITS) | (f.hasTerms ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_HAS_TERMS : 0) | (f.isFloor ? Lucene90BlockTreeTermsReader.OUTPUT_FLAG_IS_FLOOR : 0);
                        if (codeOrig != code)
                        {
                            @out.Println("      broken seek state: output code=" + codeOrig + " doesn't match frame code=" + code);
                            throw new Exception("seek state is broken");
                        }
                    }
                }

                if (f == currentFrame)
                {
                    break;
                }

                if (f.prefixLength == validIndexPrefix)
                {
                    isSeekFrame = false;
                }

                ord++;
            }
        }
    }

    /* Decodes only the term bytes of the next term.  If caller then asks for
     metadata, ie docFreq, totalTermFreq or pulls a D/&PEnum, we then (lazily)
     decode all metadata up to the current term. */
    public override BytesRef Next()
    {
        if (@in == null)
        {
            // Fresh TermsEnum; seek to first term:
            FST.Arc<BytesRef> arc;
            if (fr.index != null)
            {
                arc = fr.index.GetFirstArc(arcs[0]);
                // Empty string prefix must have an output in the index!
                if (!(arc.IsFinal()))
                    Debug.Fail("arc.IsFinal()");
            }
            else
            {
                arc = null;
            }

            currentFrame = PushFrame(arc, fr.rootCode, 0);
            currentFrame.LoadBlock();
        }

        targetBeforeCurrentLength = currentFrame.ord;
        if (!(!eof))
            Debug.Fail("!eof");
        if (currentFrame == staticFrame)
        {
            // If seek was previously called and the term was
            // cached, or seek(TermState) was called, usually
            // caller is just going to pull a D/&PEnum or get
            // docFreq, etc.  But, if they then call next(),
            // this method catches up all internal state so next()
            // works properly:
            // if (DEBUG) System.out.println("  re-seek to pending term=" + term.utf8ToString() + " " +
            // term);
            bool result = SeekExact(term.Get());
            if (!(result))
                Debug.Fail("result");
        }

        // Pop finished blocks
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
                // if (DEBUG) System.out.println("  pop frame");
                if (currentFrame.ord == 0)
                {
                    // if (DEBUG) System.out.println("  return null");
                    if (!(SetEOF()))
                        Debug.Fail("SetEOF()");
                    term.Clear();
                    validIndexPrefix = 0;
                    currentFrame.Rewind();
                    termExists = false;
                    return null;
                }

                long lastFP = currentFrame.fpOrig;
                currentFrame = stack[currentFrame.ord - 1];
                if (currentFrame.nextEnt == -1 || currentFrame.lastSubFP != lastFP)
                {
                    // We popped into a frame that's not loaded
                    // yet or not scan'd to the right entry
                    currentFrame.ScanToFloorFrame(term.Get());
                    currentFrame.LoadBlock();
                    currentFrame.ScanToSubBlock(lastFP);
                }

                // Note that the seek state (last seek) has been
                // invalidated beyond this depth
                validIndexPrefix = Math.Min(validIndexPrefix, currentFrame.prefixLength); // if (DEBUG) {
            // System.out.println("  reset validIndexPrefix=" + validIndexPrefix);
            // }
            }
        }

        while (true)
        {
            if (currentFrame.Next())
            {
                // Push to new block:
                // if (DEBUG) System.out.println("  push frame");
                currentFrame = PushFrame(null, currentFrame.lastSubFP, term.Length());
                // This is a "next" frame -- even if it's
                // floor'd we must pretend it isn't so we don't
                // try to scan to the right floor frame:
                currentFrame.LoadBlock();
            }
            else
            {
                // if (DEBUG) System.out.println("  return term=" + ToStringUtils.bytesRefToString(term) +
                // " currentFrame.ord=" + currentFrame.ord);
                return term.Get();
            }
        }
    }

    public override BytesRef Term()
    {
        if (!(!eof))
            Debug.Fail("!eof");
        return term.Get();
    }

    public override int DocFreq()
    {
        if (!(!eof))
            Debug.Fail("!eof");
        // if (DEBUG) System.out.println("BTR.docFreq");
        currentFrame.DecodeMetaData();
        // if (DEBUG) System.out.println("  return " + currentFrame.state.docFreq);
        return currentFrame.state.docFreq;
    }

    public override long TotalTermFreq()
    {
        if (!(!eof))
            Debug.Fail("!eof");
        currentFrame.DecodeMetaData();
        return currentFrame.state.totalTermFreq;
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        if (!(!eof))
            Debug.Fail("!eof");
        // if (DEBUG) {
        // System.out.println("BTTR.docs seg=" + segment);
        // }
        currentFrame.DecodeMetaData();
        // if (DEBUG) {
        // System.out.println("  state=" + currentFrame.state);
        // }
        return fr.parent.postingsReader.Postings(fr.fieldInfo, currentFrame.state, reuse, flags);
    }

    public override ImpactsEnum Impacts(int flags)
    {
        if (!(!eof))
            Debug.Fail("!eof");
        // if (DEBUG) {
        // System.out.println("BTTR.docs seg=" + segment);
        // }
        currentFrame.DecodeMetaData();
        // if (DEBUG) {
        // System.out.println("  state=" + currentFrame.state);
        // }
        return fr.parent.postingsReader.Impacts(fr.fieldInfo, currentFrame.state, flags);
    }

    public override void SeekExact(BytesRef target, TermState otherState)
    {
        // if (DEBUG) {
        //   System.out.println("BTTR.seekExact termState seg=" + segment + " target=" +
        // target.utf8ToString() + " " + target + " state=" + otherState);
        // }
        if (!(ClearEOF()))
            Debug.Fail("ClearEOF()");
        if (target.CompareTo(term.Get()) != 0 || !termExists)
        {
            if (!(otherState != null && otherState is BlockTermState))
                Debug.Fail("otherState!=null&&otherStateisBlockTermState");
            currentFrame = staticFrame;
            currentFrame.state.CopyFrom(otherState);
            term.CopyBytes(target);
            currentFrame.metaDataUpto = currentFrame.GetTermBlockOrd();
            if (!(currentFrame.metaDataUpto > 0))
                Debug.Fail("currentFrame.metaDataUpto>0");
            validIndexPrefix = 0;
        }
        else
        {
        }
    }

    public override TermState TermState()
    {
        if (!(!eof))
            Debug.Fail("!eof");
        currentFrame.DecodeMetaData();
        TermState ts = currentFrame.state.Clone();
        // if (DEBUG) System.out.println("BTTR.termState seg=" + segment + " state=" + ts);
        return ts;
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    public override long Ord()
    {
        throw new NotSupportedException();
    }

    internal class OutputAccumulator : Org.Apache.Lucene.Store.DataInput
    {
        internal BytesRef[] outputs = new BytesRef[16];
        internal BytesRef current;
        internal int num;
        internal int outputIndex;
        internal int index;
        internal virtual void Push(BytesRef output)
        {
            if (output != Lucene90BlockTreeTermsReader.NO_OUTPUT)
            {
                if (!(output.length > 0))
                    Debug.Fail("output.length>0");
                outputs = ArrayUtil.Grow(outputs, num + 1);
                outputs[num++] = output;
            }
        }

        internal virtual void Pop(BytesRef output)
        {
            if (output != Lucene90BlockTreeTermsReader.NO_OUTPUT)
            {
                if (!(num > 0))
                    Debug.Fail("num>0");
                if (!(outputs[num - 1] == output))
                    Debug.Fail("outputs[num-1]==output");
                num--;
            }
        }

        internal virtual void Pop(int cnt)
        {
            if (!(num >= cnt))
                Debug.Fail("num>=cnt");
            num -= cnt;
        }

        internal virtual int OutputCount()
        {
            return num;
        }

        internal virtual void Reset()
        {
            num = 0;
        }

        internal virtual void PrepareRead()
        {
            index = 0;
            outputIndex = 0;
            current = outputs[0];
        }

        /// <summary>
        /// Set the last arc as the source of the floorData. This won't change the reading position of
        /// this {@link OutputAccumulator}
        /// </summary>
        internal virtual void SetFloorData(ByteArrayDataInput floorData)
        {
            if (!(outputIndex == num - 1))
                Debug.Fail("floor data should be stored in last arc, get outputIndex: " + outputIndex + ", num: " + num);
            BytesRef output = outputs[outputIndex];
            floorData.Reset(output.bytes, output.offset + index, output.length - index);
        }

        public override byte ReadByte()
        {
            if (index >= current.length)
            {
                current = outputs[++outputIndex];
                index = 0;
            }

            return current.bytes[current.offset + index++];
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            throw new NotSupportedException();
        }

        public override void SkipBytes(long numBytes)
        {
            throw new NotSupportedException();
        }
    }
}
