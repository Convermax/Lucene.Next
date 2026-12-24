using J2N;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;

namespace Lucene.Codecs.Blocktreeords;

public sealed class OrdsSegmentTermsEnum : BaseTermsEnum
{
    // Lazy init:
    internal IndexInput @in;
    private OrdsSegmentTermsEnumFrame[] stack;
    private readonly OrdsSegmentTermsEnumFrame staticFrame;
    internal OrdsSegmentTermsEnumFrame currentFrame;
    internal bool termExists;
    internal readonly OrdsFieldReader fr;
    private int targetBeforeCurrentLength;
    private readonly ByteArrayDataInput scratchReader = new ByteArrayDataInput();
    // What prefix of the current term was present in the index:
    private int validIndexPrefix;
    // assert only:
    private bool eof;
    internal readonly BytesRefBuilder term = new BytesRefBuilder();
    private readonly FST.BytesReader fstReader;
    private FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output>[] arcs = new FST.Arc<Output>[1];
    internal bool positioned;
    internal OrdsSegmentTermsEnum(OrdsFieldReader fr)
    {
        this.fr = fr;
        // if (DEBUG) System.out.println("BTTR.init seg=" + segment);
        stack = new OrdsSegmentTermsEnumFrame[0];
        // Used to hold seek by TermState, or cached seek
        staticFrame = new OrdsSegmentTermsEnumFrame(this, -1);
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
            arcs[arcIdx] = new FST.Arc<Output>();
        }

        currentFrame = staticFrame;
        FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
        if (fr.index != null)
        {
            arc = fr.index.GetFirstArc(arcs[0]);
            // Empty string prefix must have an output in the index!
            if (Asserts.Enabled && !(arc.IsFinal()))
                throw new InvalidOperationException("arc.IsFinal()");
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
            this.@in = fr.parent.@in.Clone();
        }
    }

    private OrdsSegmentTermsEnumFrame GetFrame(int ord)
    {
        if (ord >= stack.Length)
        {
            OrdsSegmentTermsEnumFrame[] next = new OrdsSegmentTermsEnumFrame[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(stack, 0, next, 0, stack.Length);
            for (int stackOrd = stack.Length; stackOrd < next.Length; stackOrd++)
            {
                next[stackOrd] = new OrdsSegmentTermsEnumFrame(this, stackOrd);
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

    // Pushes a frame we seek'd to
    internal OrdsSegmentTermsEnumFrame PushFrame(FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc, Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output frameData, int length)
    {
        scratchReader.Reset(frameData.bytes.bytes, frameData.bytes.offset, frameData.bytes.length);
        long code = scratchReader.ReadVLong();
        long fpSeek = code >>> OrdsBlockTreeTermsWriter.OUTPUT_FLAGS_NUM_BITS;
        // System.out.println("    fpSeek=" + fpSeek);
        OrdsSegmentTermsEnumFrame f = GetFrame(1 + currentFrame.ord);
        f.hasTerms = (code & OrdsBlockTreeTermsWriter.OUTPUT_FLAG_HAS_TERMS) != 0;
        f.hasTermsOrig = f.hasTerms;
        f.isFloor = (code & OrdsBlockTreeTermsWriter.OUTPUT_FLAG_IS_FLOOR) != 0;
        // Must setFloorData before pushFrame in case pushFrame tries to rewind:
        if (f.isFloor)
        {
            f.termOrdOrig = frameData.startOrd;
            f.SetFloorData(scratchReader, frameData.bytes);
        }

        PushFrame(arc, fpSeek, length, frameData.startOrd);
        return f;
    }

    // Pushes next'd frame or seek'd frame; we later
    // lazy-load the frame only when needed
    internal OrdsSegmentTermsEnumFrame PushFrame(FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc, long fp, int length, long termOrd)
    {
        OrdsSegmentTermsEnumFrame f = GetFrame(1 + currentFrame.ord);
        f.arc = arc;
        // System.out.println("pushFrame termOrd= " + termOrd + " fpOrig=" + f.fpOrig + " fp=" + fp +
        // " nextEnt=" + f.nextEnt);
        if (f.fpOrig == fp && f.nextEnt != -1)
        {
            // if (DEBUG) System.out.println("      push reused frame ord=" + f.ord + " fp=" + f.fp +
            // " isFloor?=" + f.isFloor + " hasTerms=" + f.hasTerms + " pref=" + term + " nextEnt=" +
            // f.nextEnt + " targetBeforeCurrentLength=" + targetBeforeCurrentLength + " term.length=" +
            // term.length + " vs prefix=" + f.prefix);
            if (f.prefixLength > targetBeforeCurrentLength)
            {
                // System.out.println("        do rewind!");
                f.Rewind();
            }
            else
            {
            }

            if (Asserts.Enabled && !(length == f.prefixLength))
                throw new InvalidOperationException("length==f.prefixLength");
            if (Asserts.Enabled && !(termOrd == f.termOrdOrig))
                throw new InvalidOperationException("termOrd==f.termOrdOrig");
        }
        else
        {
            f.nextEnt = -1;
            f.prefixLength = length;
            f.state.termBlockOrd = 0;
            f.termOrdOrig = termOrd;
            // System.out.println("set termOrdOrig=" + termOrd);
            f.termOrd = termOrd;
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

    public override bool SeekExact(BytesRef target)
    {
        if (fr.index == null)
        {
            throw new InvalidOperationException("terms index was not loaded");
        }

        term.Grow(1 + target.length);
        if (Asserts.Enabled && !(ClearEOF()))
            throw new InvalidOperationException("ClearEOF()");
        FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
        int targetUpto;
        Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output;
        targetBeforeCurrentLength = currentFrame.ord;
        if (positioned && currentFrame != staticFrame)
        {
            arc = arcs[0];
            if (Asserts.Enabled && !(arc.IsFinal()))
                throw new InvalidOperationException("arc.IsFinal()");
            output = arc.Output();
            targetUpto = 0;
            OrdsSegmentTermsEnumFrame lastFrame = stack[0];
            if (Asserts.Enabled && !(validIndexPrefix <= term.Length()))
                throw new InvalidOperationException("validIndexPrefix<=term.Length()");
            int targetLimit = Math.Min(target.length, validIndexPrefix);
            int cmp = 0;
            // TODO: reverse vLong byte order for better FST
            // prefix output sharing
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
                if (Asserts.Enabled && !(arc.Label() == (target.bytes[target.offset + targetUpto] & 0xFF)))
                    throw new InvalidOperationException("arc.label=" + (char)(arc.Label()) + " targetLabel=" + (char)((target.bytes[target.offset + targetUpto] & 0xFF)));
                if (arc.Output() != OrdsBlockTreeTermsWriter.NO_OUTPUT)
                {
                    output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                }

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
                if (Asserts.Enabled && !(term.Length() == target.length))
                    throw new InvalidOperationException("term.Length()==target.length");
                if (termExists)
                {
                    // if (DEBUG) {
                    //   System.out.println("  target is same as current; return true");
                    // }
                    return true;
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
            if (Asserts.Enabled && !(arc.IsFinal()))
                throw new InvalidOperationException("arc.IsFinal()");
            if (Asserts.Enabled && !(arc.Output() != null))
                throw new InvalidOperationException("arc.Output()!=null");
            output = arc.Output();
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), 0);
        }

        positioned = true;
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
            FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> nextArc = fr.index.FindTargetArc(targetLabel, arc, GetArc(1 + targetUpto), fstReader);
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
                    return false;
                }

                currentFrame.LoadBlock();
                Lucene.Index.TermsEnum.SeekStatus sresult = currentFrame.ScanToTerm(target, true);
                if (sresult == SeekStatus.FOUND)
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
            }
            else
            {
                // Follow this arc
                arc = nextArc;
                term.SetByteAt(targetUpto, (byte)(targetLabel));
                // Aggregate output as we go:
                if (Asserts.Enabled && !(arc.Output() != null))
                    throw new InvalidOperationException("arc.Output()!=null");
                if (arc.Output() != OrdsBlockTreeTermsWriter.NO_OUTPUT)
                {
                    output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                }

                // if (DEBUG) {
                //   System.out.println("    index: follow label=" + toHex(target.bytes[target.offset +
                // targetUpto]&0xff) + " arc.output=" + arc.output + " arc.nfo=" + arc.nextFinalOutput);
                // }
                targetUpto++;
                if (arc.IsFinal())
                {
                    // if (DEBUG) System.out.println("    arc is final!");
                    currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), targetUpto); // if (DEBUG) System.out.println("    curFrame.ord=" + currentFrame.ord + " hasTerms=" +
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
            return false;
        }

        currentFrame.LoadBlock();
        Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, true);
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
    }

    public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef target)
    {
        if (fr.index == null)
        {
            throw new InvalidOperationException("terms index was not loaded");
        }

        term.Grow(1 + target.length);
        if (Asserts.Enabled && !(ClearEOF()))
            throw new InvalidOperationException("ClearEOF()");
        FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
        int targetUpto;
        Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output;
        targetBeforeCurrentLength = currentFrame.ord;
        if (positioned && currentFrame != staticFrame)
        {
            arc = arcs[0];
            if (Asserts.Enabled && !(arc.IsFinal()))
                throw new InvalidOperationException("arc.IsFinal()");
            output = arc.Output();
            targetUpto = 0;
            OrdsSegmentTermsEnumFrame lastFrame = stack[0];
            if (Asserts.Enabled && !(validIndexPrefix <= term.Length()))
                throw new InvalidOperationException("validIndexPrefix<=term.Length()");
            int targetLimit = Math.Min(target.length, validIndexPrefix);
            int cmp = 0;
            // TODO: we should write our vLong backwards (MSB
            // first) to get better sharing from the FST
            // First compare up to valid seek frames:
            while (targetUpto < targetLimit)
            {
                cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.bytes[target.offset + targetUpto] & 0xFF);
                // if (DEBUG) {
                // System.out.println("    cycle targetUpto=" + targetUpto + " (vs limit=" + targetLimit +
                // ") cmp=" + cmp + " (targetLabel=" + (char) (target.bytes[target.offset + targetUpto]) +
                // " vs termLabel=" + (char) (term.bytes[targetUpto]) + ")"   + " arc.output=" + arc.output
                // + " output=" + output);
                // }
                if (cmp != 0)
                {
                    break;
                }

                arc = arcs[1 + targetUpto];
                if (Asserts.Enabled && !(arc.Label() == (target.bytes[target.offset + targetUpto] & 0xFF)))
                    throw new InvalidOperationException("arc.label=" + (char)(arc.Label()) + " targetLabel=" + (char)((target.bytes[target.offset + targetUpto] & 0xFF)));
                // TODO: we could save the outputs in local
                // byte[][] instead of making new objs ever
                // seek; but, often the FST doesn't have any
                // shared bytes (but this could change if we
                // reverse vLong byte order)
                if (arc.Output() != OrdsBlockTreeTermsWriter.NO_OUTPUT)
                {
                    output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                }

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
                if (Asserts.Enabled && !(term.Length() == target.length))
                    throw new InvalidOperationException("term.Length()==target.length");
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
            if (Asserts.Enabled && !(arc.IsFinal()))
                throw new InvalidOperationException("arc.IsFinal()");
            if (Asserts.Enabled && !(arc.Output() != null))
                throw new InvalidOperationException("arc.Output()!=null");
            output = arc.Output();
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), 0);
        }

        positioned = true;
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
            FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> nextArc = fr.index.FindTargetArc(targetLabel, arc, GetArc(1 + targetUpto), fstReader);
            if (nextArc == null)
            {
                validIndexPrefix = currentFrame.prefixLength;
                currentFrame.ScanToFloorFrame(target);
                currentFrame.LoadBlock();
                Lucene.Index.TermsEnum.SeekStatus sresult = currentFrame.ScanToTerm(target, false);
                if (sresult == SeekStatus.END)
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
                    return sresult;
                }
            }
            else
            {
                // Follow this arc
                term.SetByteAt(targetUpto, (byte)(targetLabel));
                arc = nextArc;
                // Aggregate output as we go:
                if (Asserts.Enabled && !(arc.Output() != null))
                    throw new InvalidOperationException("arc.Output()!=null");
                if (arc.Output() != OrdsBlockTreeTermsWriter.NO_OUTPUT)
                {
                    output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                }

                // if (DEBUG) {
                // System.out.println("    index: follow label=" + toHex(target.bytes[target.offset +
                // targetUpto]&0xff) + " arc.output=" + arc.output + " arc.nfo=" + arc.nextFinalOutput);
                // }
                targetUpto++;
                if (arc.IsFinal())
                {
                    // if (DEBUG) System.out.println("    arc is final!");
                    currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), targetUpto); // if (DEBUG) System.out.println("    curFrame.ord=" + currentFrame.ord + " hasTerms=" +
                                                                                                                                        // currentFrame.hasTerms);
                }
            }
        }

        // validIndexPrefix = targetUpto;
        validIndexPrefix = currentFrame.prefixLength;
        currentFrame.ScanToFloorFrame(target);
        currentFrame.LoadBlock();
        Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, false);
        if (result == SeekStatus.END)
        {
            term.CopyBytes(target);
            termExists = false;
            if (Next() != null)
            {
                // if (DEBUG) {
                // System.out.println("  return NOT_FOUND term=" + term.utf8ToString() + " " + term);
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
                OrdsSegmentTermsEnumFrame f = GetFrame(ord);
                if (Asserts.Enabled && !(f != null))
                    throw new InvalidOperationException("f!=null");
                BytesRef prefix = new BytesRef(term.Bytes(), 0, f.prefixLength);
                if (f.nextEnt == -1)
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek)" : "(next)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefixLength + " prefix=" + ToStringUtils.BytesRefToString(prefix) + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " code=" + ((f.fp << OrdsBlockTreeTermsWriter.OUTPUT_FLAGS_NUM_BITS) + (f.hasTerms ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_HAS_TERMS : 0) + (f.isFloor ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_IS_FLOOR : 0)) + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.GetTermBlockOrd() + " termOrd=" + f.termOrd);
                }
                else
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek, loaded)" : "(next, loaded)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefixLength + " prefix=" + ToStringUtils.BytesRefToString(prefix) + " nextEnt=" + f.nextEnt + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " code=" + ((f.fp << OrdsBlockTreeTermsWriter.OUTPUT_FLAGS_NUM_BITS) + (f.hasTerms ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_HAS_TERMS : 0) + (f.isFloor ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_IS_FLOOR : 0)) + " lastSubFP=" + f.lastSubFP + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.GetTermBlockOrd() + " termOrd=" + f.termOrd);
                }

                if (fr.index != null)
                {
                    if (Asserts.Enabled && !(!isSeekFrame || f.arc != null))
                        throw new InvalidOperationException("isSeekFrame=" + isSeekFrame + " f.arc=" + f.arc);
                    if (f.prefixLength > 0 && isSeekFrame && f.arc.Label() != (term.ByteAt(f.prefixLength - 1) & 0xFF))
                    {
                        @out.Println("      broken seek state: arc.label=" + (char)(f.arc.Label()) + " vs term byte=" + (char)((term.ByteAt(f.prefixLength - 1) & 0xFF)));
                        throw new Exception("seek state is broken");
                    }

                    Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output = Util.Fst.Util.Get(fr.index, prefix);
                    if (output == null)
                    {
                        @out.Println("      broken seek state: prefix is not final in index");
                        throw new Exception("seek state is broken");
                    }
                    else if (isSeekFrame && !f.isFloor)
                    {
                        ByteArrayDataInput reader = new ByteArrayDataInput(output.bytes.bytes, output.bytes.offset, output.bytes.length);
                        long codeOrig = reader.ReadVLong();
                        long code = (f.fp << OrdsBlockTreeTermsWriter.OUTPUT_FLAGS_NUM_BITS) | (f.hasTerms ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_HAS_TERMS : 0) | (f.isFloor ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_IS_FLOOR : 0);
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
            FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
            if (fr.index != null)
            {
                arc = fr.index.GetFirstArc(arcs[0]);
                // Empty string prefix must have an output in the index!
                if (Asserts.Enabled && !(arc.IsFinal()))
                    throw new InvalidOperationException("arc.IsFinal()");
            }
            else
            {
                arc = null;
            }

            currentFrame = PushFrame(arc, fr.rootCode, 0);
            currentFrame.LoadBlock();
            positioned = true;
        }

        targetBeforeCurrentLength = currentFrame.ord;
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
        if (currentFrame == staticFrame || positioned == false)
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
            if (Asserts.Enabled && !(result))
                throw new InvalidOperationException("result");
        }

        // Pop finished blocks
        while (currentFrame.nextEnt == currentFrame.entCount)
        {
            if (!currentFrame.isLastInFloor)
            {
                currentFrame.LoadNextFloorBlock();
            }
            else
            {
                // if (DEBUG) System.out.println("  pop frame");
                if (currentFrame.ord == 0)
                {
                    // if (DEBUG) System.out.println("  return null");
                    if (Asserts.Enabled && !(SetEOF()))
                        throw new InvalidOperationException("SetEOF()");
                    term.SetLength(0);
                    validIndexPrefix = 0;
                    currentFrame.Rewind();
                    termExists = false;
                    positioned = false;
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
            long prevTermOrd = currentFrame.termOrd;
            if (currentFrame.Next())
            {
                // Push to new block:
                // if (DEBUG) System.out.println("  push frame");
                currentFrame = PushFrame(null, currentFrame.lastSubFP, term.Length(), prevTermOrd);
                // This is a "next" frame -- even if it's
                // floor'd we must pretend it isn't so we don't
                // try to scan to the right floor frame:
                currentFrame.isFloor = false;
                // currentFrame.hasTerms = true;
                currentFrame.LoadBlock();
            }
            else
            {
                // if (DEBUG) System.out.println("  return term=" + term.utf8ToString() + " " + term +
                // " currentFrame.ord=" + currentFrame.ord);
                positioned = true;
                return term.Get();
            }
        }
    }

    public override BytesRef Term()
    {
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
        return term.Get();
    }

    public override long Ord()
    {
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
        if (Asserts.Enabled && !(currentFrame.termOrd > 0))
            throw new InvalidOperationException("currentFrame.termOrd>0");
        return currentFrame.termOrd - 1;
    }

    public override int DocFreq()
    {
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
        // if (DEBUG) System.out.println("BTR.docFreq");
        currentFrame.DecodeMetaData();
        // if (DEBUG) System.out.println("  return " + currentFrame.state.docFreq);
        return currentFrame.state.docFreq;
    }

    public override long TotalTermFreq()
    {
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
        currentFrame.DecodeMetaData();
        return currentFrame.state.totalTermFreq;
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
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
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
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
        if (Asserts.Enabled && !(ClearEOF()))
            throw new InvalidOperationException("ClearEOF()");
        if (target.CompareTo(term.Get()) != 0 || !termExists)
        {
            if (Asserts.Enabled && !(otherState != null && otherState is BlockTermState))
                throw new InvalidOperationException("otherState!=null&&otherStateisBlockTermState");
            BlockTermState blockState = (BlockTermState)(otherState);
            currentFrame = staticFrame;
            currentFrame.state.CopyFrom(otherState);
            term.CopyBytes(target);
            currentFrame.metaDataUpto = currentFrame.GetTermBlockOrd();
            currentFrame.termOrd = blockState.ord + 1;
            if (Asserts.Enabled && !(currentFrame.metaDataUpto > 0))
                throw new InvalidOperationException("currentFrame.metaDataUpto>0");
            validIndexPrefix = 0;
        }
        else
        {
        }

        positioned = true;
    }

    public override TermState TermState()
    {
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
        currentFrame.DecodeMetaData();
        BlockTermState ts = (BlockTermState)(currentFrame.state.Clone());
        if (Asserts.Enabled && !(currentFrame.termOrd > 0))
            throw new InvalidOperationException("currentFrame.termOrd>0");
        ts.ord = currentFrame.termOrd - 1;
        // if (DEBUG) System.out.println("BTTR.termState seg=" + segment + " state=" + ts);
        return ts;
    }

    public override void SeekExact(long targetOrd)
    {
        // System.out.println("seekExact targetOrd=" + targetOrd);
        if (targetOrd < 0 || targetOrd >= fr.numTerms)
        {
            throw new ArgumentException("targetOrd out of bounds (got: " + targetOrd + ", numTerms=" + fr.numTerms + ")");
        }

        if (Asserts.Enabled && !(ClearEOF()))
            throw new InvalidOperationException("ClearEOF()");
        // First do reverse lookup in the index to find the block that holds this term:
        InputOutput io = GetByOutput(targetOrd);
        term.Grow(io.input.length);
        Util.Fst.Util.ToBytesRef(io.input, term);
        if (io.input.length == 0)
        {
            currentFrame = staticFrame;
        }
        else
        {
            currentFrame = GetFrame(io.input.length - 1);
        }

        FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = GetArc(io.input.length);
        // Don't force rewind based on term length; we rewind below based on ord:
        targetBeforeCurrentLength = int.MaxValue;
        currentFrame = PushFrame(arc, io.output, io.input.length);
        if (currentFrame.termOrd > targetOrd)
        {
            // System.out.println("  do rewind: " + currentFrame.termOrd);
            currentFrame.Rewind();
        }

        currentFrame.ScanToFloorFrame(targetOrd);
        currentFrame.LoadBlock();
        while (currentFrame.termOrd <= targetOrd)
        {
            currentFrame.Next();
        }

        if (Asserts.Enabled && !(currentFrame.termOrd == targetOrd + 1))
            throw new InvalidOperationException("currentFrame.termOrd=" + currentFrame.termOrd + " vs ord=" + targetOrd);
        if (Asserts.Enabled && !(termExists))
            throw new InvalidOperationException("termExists");
        // Leave enum fully unpositioned, because we didn't set frames for each byte leading up to
        // current term:
        validIndexPrefix = 0;
        positioned = false;
    }

    public override string ToString()
    {
        return "OrdsSegmentTermsEnum(seg=" + fr.parent + ")";
    }

    /// <summary>
    /// Holds a single input (IntsRef) + output pair.
    /// </summary>
    private class InputOutput
    {
        public IntsRef input;
        public Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output;
        public override string ToString()
        {
            return "InputOutput(input=" + input + " output=" + output + ")";
        }
    }

    private readonly FST.Arc<Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = new FST.Arc<Output>();
    // TODO: this is similar to Util.getByOutput ... can we refactor/share?
    /// <summary>
    /// Specialized getByOutput that can understand the ranges (startOrd to endOrd) we use here, not
    /// just startOrd.
    /// </summary>
    private InputOutput GetByOutput(long targetOrd)
    {
        IntsRefBuilder result = new IntsRefBuilder();
        fr.index.GetFirstArc(arc);
        Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output = arc.Output();
        int upto = 0;
        int bestUpto = 0;
        Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output bestOutput = null;
        while (true)
        {
            // System.out.println("  loop: output=" + output.startOrd + "-" +
            // (long.MaxValue-output.endOrd) + " upto=" + upto + " arc=" + arc + " final?=" +
            // arc.isFinal());
            if (arc.IsFinal())
            {
                Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output finalOutput = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput());
                // System.out.println("  isFinal: " + finalOutput.startOrd + "-" +
                // (long.MaxValue-finalOutput.endOrd));
                if (targetOrd >= finalOutput.startOrd && targetOrd <= long.MaxValue - finalOutput.endOrd)
                {
                    // Only one range should match across all arc leaving this node
                    // assert bestOutput == null;
                    bestOutput = finalOutput;
                    bestUpto = upto;
                }
            }

            if (FST<Output>.TargetHasArcs(arc))
            {
                // System.out.println("  targetHasArcs");
                result.Grow(1 + upto);
                fr.index.ReadFirstRealTargetArc(arc.Target(), arc, fstReader);
                if (arc.BytesPerArc() != 0 && arc.NodeFlags() == FST.ARCS_FOR_BINARY_SEARCH)
                {
                    // System.out.println("  array arcs");
                    int low = 0;
                    int high = arc.NumArcs() - 1;
                    int mid = 0;
                    // System.out.println("bsearch: numArcs=" + arc.numArcs + " target=" + targetOutput +
                    // " output=" + output);
                    bool found = false;
                    while (low <= high)
                    {
                        mid = (low + high) >>> 1;
                        fstReader.SetPosition(arc.PosArcsStart());
                        fstReader.SkipBytes(arc.BytesPerArc() * (long)(mid));
                        byte flags = fstReader.ReadByte();
                        fr.index.ReadLabel(fstReader);
                        Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output minArcOutput;
                        if ((flags & FST.BIT_ARC_HAS_OUTPUT) != 0)
                        {
                            minArcOutput = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Read(fstReader));
                        }
                        else
                        {
                            minArcOutput = output;
                        }

                        // System.out.println("  cycle mid=" + mid + " targetOrd=" + targetOrd + " output=" +
                        // minArcOutput.startOrd + "-" + (long.MaxValue-minArcOutput.endOrd));
                        if (targetOrd > long.MaxValue - minArcOutput.endOrd)
                        {
                            low = mid + 1;
                        }
                        else if (targetOrd < minArcOutput.startOrd)
                        {
                            high = mid - 1;
                        }
                        else
                        {
                            // System.out.println("    found!!");
                            found = true;
                            break;
                        }
                    }

                    if (found == false)
                    {
                        result.SetLength(bestUpto);
                        InputOutput io = new InputOutput();
                        io.input = result.Get();
                        io.output = bestOutput;
                        // System.out.println("  ret0=" + io);
                        return io;
                    }

                    // Recurse on this arc:
                    fr.index.ReadArcByIndex(arc, fstReader, mid);
                    result.SetIntAt(upto++, arc.Label());
                    output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                }
                else
                {
                    while (true)
                    {
                        // System.out.println("    cycle label=" + arc.label + " output=" + arc.output);
                        // This is the min output we'd hit if we follow
                        // this arc:
                        Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output minArcOutput = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                        long endOrd = long.MaxValue - minArcOutput.endOrd;
                        if (targetOrd >= minArcOutput.startOrd && targetOrd <= endOrd)
                        {
                            // Recurse on this arc:
                            output = minArcOutput;
                            result.SetIntAt(upto++, arc.Label());
                            break;
                        }
                        else if (targetOrd < endOrd || arc.IsLast())
                        {
                            result.SetLength(bestUpto);
                            InputOutput io = new InputOutput();
                            io.input = result.Get();
                            if (Asserts.Enabled && !(bestOutput != null))
                                throw new InvalidOperationException("bestOutput!=null");
                            io.output = bestOutput;
                            // System.out.println("  ret2=" + io);
                            return io;
                        }
                        else
                        {
                            // System.out.println("  next arc");
                            // Read next arc in this node:
                            fr.index.ReadNextRealArc(arc, fstReader);
                        }
                    }
                }
            }
            else
            {
                result.SetLength(bestUpto);
                InputOutput io = new InputOutput();
                io.input = result.Get();
                io.output = bestOutput;
                // System.out.println("  ret3=" + io);
                return io;
            }
        }
    }
}
