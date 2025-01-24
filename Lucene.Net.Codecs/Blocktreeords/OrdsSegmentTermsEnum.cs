using Org.Apache.Lucene.Codecs;
using static Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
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
    private FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output>[] arcs = new FST.Arc[1];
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

        // not (and need not) have been loaded
        for (int arcIdx = 0; arcIdx < arcs.Length; arcIdx++)
        {
            arcs[arcIdx] = new FST.Arc();
        }

        currentFrame = staticFrame;
        FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
        if (fr.index != null)
        {
            arc = fr.index.GetFirstArc(arcs[0]);
            // Empty string prefix must have an output in the index!
            if (!(arc.IsFinal()))
                throw new InvalidOperationException();
        }
        else
        {
            arc = null;
        }

        // currentFrame.loadBlock();
        validIndexPrefix = 0;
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

    // Pushes a frame we seek'd to
    internal OrdsSegmentTermsEnumFrame PushFrame(FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc, Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output frameData, int length)
    {
        scratchReader.Reset(frameData.Bytes().bytes, frameData.Bytes().offset, frameData.Bytes().length);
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
            f.termOrdOrig = frameData.StartOrd();
            f.SetFloorData(scratchReader, frameData.Bytes());
        }

        PushFrame(arc, fpSeek, length, frameData.StartOrd());
        return f;
    }

    // lazy-load the frame only when needed
    internal OrdsSegmentTermsEnumFrame PushFrame(FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc, long fp, int length, long termOrd)
    {
        OrdsSegmentTermsEnumFrame f = GetFrame(1 + currentFrame.ord);
        f.arc = arc;
        // " nextEnt=" + f.nextEnt);
        if (f.fpOrig == fp && f.nextEnt != -1)
        {
            // term.length + " vs prefix=" + f.prefix);
            if (f.prefix > targetBeforeCurrentLength)
            {
                // System.out.println("        do rewind!");
                f.Rewind();
            }
            else
            {
            }

            if (!(length == f.prefix))
                throw new InvalidOperationException();
            if (!(termOrd == f.termOrdOrig))
                throw new InvalidOperationException();
        }
        else
        {
            f.nextEnt = -1;
            f.prefix = length;
            f.state.termBlockOrd = 0;
            f.termOrdOrig = termOrd;
            // System.out.println("set termOrdOrig=" + termOrd);
            f.termOrd = termOrd;
            f.fpOrig = f.fp = fp;
            f.lastSubFP = -1;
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
        if (!(ClearEOF()))
            throw new InvalidOperationException();
        FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
        int targetUpto;
        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output;
        targetBeforeCurrentLength = currentFrame.ord;
        if (positioned && currentFrame != staticFrame)
        {
            arc = arcs[0];
            if (!(arc.IsFinal()))
                throw new InvalidOperationException();
            output = arc.Output();
            targetUpto = 0;
            OrdsSegmentTermsEnumFrame lastFrame = stack[0];
            if (!(validIndexPrefix <= term.Length()))
                throw new InvalidOperationException();
            int targetLimit = Math.Min(target.length, validIndexPrefix);
            int cmp = 0;
            // First compare up to valid seek frames:
            while (targetUpto < targetLimit)
            {
                cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.bytes[target.offset + targetUpto] & 0xFF);
                // }
                if (cmp != 0)
                {
                    break;
                }

                arc = arcs[1 + targetUpto];
                if (!(arc.Label() == (target.bytes[target.offset + targetUpto] & 0xFF)))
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
                int targetUptoMid = targetUpto;
                // equal or after the current term
                int targetLimit2 = Math.Min(target.length, term.Length());
                while (targetUpto < targetLimit2)
                {
                    cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.bytes[target.offset + targetUpto] & 0xFF);
                    // }
                    if (cmp != 0)
                    {
                        break;
                    }

                    targetUpto++;
                }

                if (cmp == 0)
                {
                    cmp = term.Length() - target.length;
                }

                targetUpto = targetUptoMid;
            }

            if (cmp < 0)
            {
                // }
                currentFrame = lastFrame;
            }
            else if (cmp > 0)
            {
                // (so we scan from the start)
                targetBeforeCurrentLength = lastFrame.ord;
                // }
                currentFrame = lastFrame;
                currentFrame.Rewind();
            }
            else
            {
                // Target is exactly the same as current term
                if (!(term.Length() == target.length))
                    throw new InvalidOperationException();
                if (termExists)
                {
                    // }
                    return true;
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
                throw new InvalidOperationException();
            if (!(arc.Output() != null))
                throw new InvalidOperationException();
            output = arc.Output();
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), 0);
        }

        positioned = true;
        // seek'd; now continue walking the index:
        while (targetUpto < target.length)
        {
            int targetLabel = target.bytes[target.offset + targetUpto] & 0xFF;
            FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> nextArc = fr.index.FindTargetArc(targetLabel, arc, GetArc(1 + targetUpto), fstReader);
            if (nextArc == null)
            {
                validIndexPrefix = currentFrame.prefix;
                currentFrame.ScanToFloorFrame(target);
                if (!currentFrame.hasTerms)
                {
                    termExists = false;
                    term.SetByteAt(targetUpto, (byte)(targetLabel));
                    term.SetLength(1 + targetUpto);
                    // }
                    return false;
                }

                currentFrame.LoadBlock();
                Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, true);
                if (result == SeekStatus.FOUND)
                {
                    // }
                    return true;
                }
                else
                {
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
                if (!(arc.Output() != null))
                    throw new InvalidOperationException();
                if (arc.Output() != OrdsBlockTreeTermsWriter.NO_OUTPUT)
                {
                    output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                }

                // }
                targetUpto++;
                if (arc.IsFinal())
                {
                    // if (DEBUG) System.out.println("    arc is final!");
                    currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), targetUpto);
                }
            }
        }

        // validIndexPrefix = targetUpto;
        validIndexPrefix = currentFrame.prefix;
        currentFrame.ScanToFloorFrame(target);
        // Target term is entirely contained in the index:
        if (!currentFrame.hasTerms)
        {
            termExists = false;
            term.SetLength(targetUpto);
            // }
            return false;
        }

        currentFrame.LoadBlock();
        Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, true);
        if (result == SeekStatus.FOUND)
        {
            // }
            return true;
        }
        else
        {
            return false;
        }
    }

    public override Org.Apache.Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef target)
    {
        if (fr.index == null)
        {
            throw new InvalidOperationException("terms index was not loaded");
        }

        term.Grow(1 + target.length);
        if (!(ClearEOF()))
            throw new InvalidOperationException();
        FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
        int targetUpto;
        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output;
        targetBeforeCurrentLength = currentFrame.ord;
        if (positioned && currentFrame != staticFrame)
        {
            arc = arcs[0];
            if (!(arc.IsFinal()))
                throw new InvalidOperationException();
            output = arc.Output();
            targetUpto = 0;
            OrdsSegmentTermsEnumFrame lastFrame = stack[0];
            if (!(validIndexPrefix <= term.Length()))
                throw new InvalidOperationException();
            int targetLimit = Math.Min(target.length, validIndexPrefix);
            int cmp = 0;
            // First compare up to valid seek frames:
            while (targetUpto < targetLimit)
            {
                cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.bytes[target.offset + targetUpto] & 0xFF);
                // }
                if (cmp != 0)
                {
                    break;
                }

                arc = arcs[1 + targetUpto];
                if (!(arc.Label() == (target.bytes[target.offset + targetUpto] & 0xFF)))
                    throw new InvalidOperationException("arc.label=" + (char)(arc.Label()) + " targetLabel=" + (char)((target.bytes[target.offset + targetUpto] & 0xFF)));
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
                int targetUptoMid = targetUpto;
                // don't save arc/output/frame:
                int targetLimit2 = Math.Min(target.length, term.Length());
                while (targetUpto < targetLimit2)
                {
                    cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.bytes[target.offset + targetUpto] & 0xFF);
                    // }
                    if (cmp != 0)
                    {
                        break;
                    }

                    targetUpto++;
                }

                if (cmp == 0)
                {
                    cmp = term.Length() - target.length;
                }

                targetUpto = targetUptoMid;
            }

            if (cmp < 0)
            {
                // }
                currentFrame = lastFrame;
            }
            else if (cmp > 0)
            {
                // (so we scan from the start)
                targetBeforeCurrentLength = 0;
                // }
                currentFrame = lastFrame;
                currentFrame.Rewind();
            }
            else
            {
                // Target is exactly the same as current term
                if (!(term.Length() == target.length))
                    throw new InvalidOperationException();
                if (termExists)
                {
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
                throw new InvalidOperationException();
            if (!(arc.Output() != null))
                throw new InvalidOperationException();
            output = arc.Output();
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), 0);
        }

        positioned = true;
        // seek'd; now continue walking the index:
        while (targetUpto < target.length)
        {
            int targetLabel = target.bytes[target.offset + targetUpto] & 0xFF;
            FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> nextArc = fr.index.FindTargetArc(targetLabel, arc, GetArc(1 + targetUpto), fstReader);
            if (nextArc == null)
            {
                validIndexPrefix = currentFrame.prefix;
                currentFrame.ScanToFloorFrame(target);
                currentFrame.LoadBlock();
                Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, false);
                if (result == SeekStatus.END)
                {
                    term.CopyBytes(target);
                    termExists = false;
                    if (Next() != null)
                    {
                        // }
                        return SeekStatus.NOT_FOUND;
                    }
                    else
                    {
                        // }
                        return SeekStatus.END;
                    }
                }
                else
                {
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
                    throw new InvalidOperationException();
                if (arc.Output() != OrdsBlockTreeTermsWriter.NO_OUTPUT)
                {
                    output = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                }

                // }
                targetUpto++;
                if (arc.IsFinal())
                {
                    // if (DEBUG) System.out.println("    arc is final!");
                    currentFrame = PushFrame(arc, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput()), targetUpto);
                }
            }
        }

        // validIndexPrefix = targetUpto;
        validIndexPrefix = currentFrame.prefix;
        currentFrame.ScanToFloorFrame(target);
        currentFrame.LoadBlock();
        Org.Apache.Lucene.Index.TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, false);
        if (result == SeekStatus.END)
        {
            term.CopyBytes(target);
            termExists = false;
            if (Next() != null)
            {
                // }
                return SeekStatus.NOT_FOUND;
            }
            else
            {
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
                if (!(f != null))
                    throw new InvalidOperationException();
                BytesRef prefix = new BytesRef(term.Bytes(), 0, f.prefix);
                if (f.nextEnt == -1)
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek)" : "(next)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefix + " prefix=" + ToStringUtils.BytesRefToString(prefix) + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " code=" + ((f.fp << OrdsBlockTreeTermsWriter.OUTPUT_FLAGS_NUM_BITS) + (f.hasTerms ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_HAS_TERMS : 0) + (f.isFloor ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_IS_FLOOR : 0)) + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.GetTermBlockOrd() + " termOrd=" + f.termOrd);
                }
                else
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek, loaded)" : "(next, loaded)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefix + " prefix=" + ToStringUtils.BytesRefToString(prefix) + " nextEnt=" + f.nextEnt + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " code=" + ((f.fp << OrdsBlockTreeTermsWriter.OUTPUT_FLAGS_NUM_BITS) + (f.hasTerms ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_HAS_TERMS : 0) + (f.isFloor ? OrdsBlockTreeTermsWriter.OUTPUT_FLAG_IS_FLOOR : 0)) + " lastSubFP=" + f.lastSubFP + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.GetTermBlockOrd() + " termOrd=" + f.termOrd);
                }

                if (fr.index != null)
                {
                    if (!(!isSeekFrame || f.arc != null))
                        throw new InvalidOperationException("isSeekFrame=" + isSeekFrame + " f.arc=" + f.arc);
                    if (f.prefix > 0 && isSeekFrame && f.arc.Label() != (term.ByteAt(f.prefix - 1) & 0xFF))
                    {
                        @out.Println("      broken seek state: arc.label=" + (char)(f.arc.Label()) + " vs term byte=" + (char)((term.ByteAt(f.prefix - 1) & 0xFF)));
                        throw new Exception("seek state is broken");
                    }

                    Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output = Util.Get(fr.index, prefix);
                    if (output == null)
                    {
                        @out.Println("      broken seek state: prefix is not final in index");
                        throw new Exception("seek state is broken");
                    }
                    else if (isSeekFrame && !f.isFloor)
                    {
                        ByteArrayDataInput reader = new ByteArrayDataInput(output.Bytes().bytes, output.Bytes().offset, output.Bytes().length);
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

                if (f.prefix == validIndexPrefix)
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
            FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc;
            if (fr.index != null)
            {
                arc = fr.index.GetFirstArc(arcs[0]);
                // Empty string prefix must have an output in the index!
                if (!(arc.IsFinal()))
                    throw new InvalidOperationException();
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
        if (!(!eof))
            throw new InvalidOperationException();
        if (currentFrame == staticFrame || positioned == false)
        {
            // term);
            bool result = SeekExact(term.Get());
            if (!(result))
                throw new InvalidOperationException();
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
                    if (!(SetEOF()))
                        throw new InvalidOperationException();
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
                    // yet or not scan'd to the right entry
                    currentFrame.ScanToFloorFrame(term.Get());
                    currentFrame.LoadBlock();
                    currentFrame.ScanToSubBlock(lastFP);
                }

                // invalidated beyond this depth
                validIndexPrefix = Math.Min(validIndexPrefix, currentFrame.prefix);
            }
        }

        while (true)
        {
            long prevTermOrd = currentFrame.termOrd;
            if (currentFrame.Next())
            {
                // if (DEBUG) System.out.println("  push frame");
                currentFrame = PushFrame(null, currentFrame.lastSubFP, term.Length(), prevTermOrd);
                // try to scan to the right floor frame:
                currentFrame.isFloor = false;
                // currentFrame.hasTerms = true;
                currentFrame.LoadBlock();
            }
            else
            {
                // " currentFrame.ord=" + currentFrame.ord);
                positioned = true;
                return term.Get();
            }
        }
    }

    public override BytesRef Term()
    {
        if (!(!eof))
            throw new InvalidOperationException();
        return term.Get();
    }

    public override long Ord()
    {
        if (!(!eof))
            throw new InvalidOperationException();
        if (!(currentFrame.termOrd > 0))
            throw new InvalidOperationException();
        return currentFrame.termOrd - 1;
    }

    public override int DocFreq()
    {
        if (!(!eof))
            throw new InvalidOperationException();
        // if (DEBUG) System.out.println("BTR.docFreq");
        currentFrame.DecodeMetaData();
        // if (DEBUG) System.out.println("  return " + currentFrame.state.docFreq);
        return currentFrame.state.docFreq;
    }

    public override long TotalTermFreq()
    {
        if (!(!eof))
            throw new InvalidOperationException();
        currentFrame.DecodeMetaData();
        return currentFrame.state.totalTermFreq;
    }

    public override PostingsEnum Postings(PostingsEnum reuse, int flags)
    {
        if (!(!eof))
            throw new InvalidOperationException();
        // }
        currentFrame.DecodeMetaData();
        // }
        return fr.parent.postingsReader.Postings(fr.fieldInfo, currentFrame.state, reuse, flags);
    }

    public override ImpactsEnum Impacts(int flags)
    {
        if (!(!eof))
            throw new InvalidOperationException();
        // }
        currentFrame.DecodeMetaData();
        // }
        return fr.parent.postingsReader.Impacts(fr.fieldInfo, currentFrame.state, flags);
    }

    public override void SeekExact(BytesRef target, TermState otherState)
    {
        // }
        if (!(ClearEOF()))
            throw new InvalidOperationException();
        if (target.CompareTo(term.Get()) != 0 || !termExists)
        {
            if (!(otherState != null && otherState is BlockTermState))
                throw new InvalidOperationException();
            BlockTermState blockState = (BlockTermState)(otherState);
            currentFrame = staticFrame;
            currentFrame.state.CopyFrom(otherState);
            term.CopyBytes(target);
            currentFrame.metaDataUpto = currentFrame.GetTermBlockOrd();
            currentFrame.termOrd = blockState.ord + 1;
            if (!(currentFrame.metaDataUpto > 0))
                throw new InvalidOperationException();
            validIndexPrefix = 0;
        }
        else
        {
        }

        positioned = true;
    }

    public override TermState TermState()
    {
        if (!(!eof))
            throw new InvalidOperationException();
        currentFrame.DecodeMetaData();
        BlockTermState ts = (BlockTermState)(currentFrame.state.Clone());
        if (!(currentFrame.termOrd > 0))
            throw new InvalidOperationException();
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

        if (!(ClearEOF()))
            throw new InvalidOperationException();
        // First do reverse lookup in the index to find the block that holds this term:
        InputOutput io = GetByOutput(targetOrd);
        term.Grow(io.input.length);
        Util.ToBytesRef(io.input, term);
        if (io.input.length == 0)
        {
            currentFrame = staticFrame;
        }
        else
        {
            currentFrame = GetFrame(io.input.length - 1);
        }

        FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = GetArc(io.input.length);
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

        if (!(currentFrame.termOrd == targetOrd + 1))
            throw new InvalidOperationException("currentFrame.termOrd=" + currentFrame.termOrd + " vs ord=" + targetOrd);
        if (!(termExists))
            throw new InvalidOperationException();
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
        public Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output;
        public override string ToString()
        {
            return "InputOutput(input=" + input + " output=" + output + ")";
        }
    }

    private readonly FST.Arc<Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output> arc = new FST.Arc();
    /// <summary>
    /// Specialized getByOutput that can understand the ranges (startOrd to endOrd) we use here, not
    /// just startOrd.
    /// </summary>
    private InputOutput GetByOutput(long targetOrd)
    {
        IntsRefBuilder result = new IntsRefBuilder();
        fr.index.GetFirstArc(arc);
        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output output = arc.Output();
        int upto = 0;
        int bestUpto = 0;
        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output bestOutput = null;
        while (true)
        {
            // arc.isFinal());
            if (arc.IsFinal())
            {
                Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output finalOutput = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.NextFinalOutput());
                // (long.MaxValue-finalOutput.endOrd));
                if (targetOrd >= finalOutput.StartOrd() && targetOrd <= long.MaxValue - finalOutput.EndOrd())
                {
                    // assert bestOutput == null;
                    bestOutput = finalOutput;
                    bestUpto = upto;
                }
            }

            if (FST.TargetHasArcs(arc))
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
                    // " output=" + output);
                    bool found = false;
                    while (low <= high)
                    {
                        mid = (low + high) >>> 1;
                        fstReader.SetPosition(arc.PosArcsStart());
                        fstReader.SkipBytes(arc.BytesPerArc() * (long)(mid));
                        byte flags = fstReader.ReadByte();
                        fr.index.ReadLabel(fstReader);
                        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output minArcOutput;
                        if ((flags & FST.BIT_ARC_HAS_OUTPUT) != 0)
                        {
                            minArcOutput = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, OrdsBlockTreeTermsWriter.FST_OUTPUTS.Read(fstReader));
                        }
                        else
                        {
                            minArcOutput = output;
                        }

                        // minArcOutput.startOrd + "-" + (long.MaxValue-minArcOutput.endOrd));
                        if (targetOrd > long.MaxValue - minArcOutput.EndOrd())
                        {
                            low = mid + 1;
                        }
                        else if (targetOrd < minArcOutput.StartOrd())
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
                        // this arc:
                        Org.Apache.Lucene.Codecs.Blocktreeords.FSTOrdsOutputs.Output minArcOutput = OrdsBlockTreeTermsWriter.FST_OUTPUTS.Add(output, arc.Output());
                        long endOrd = long.MaxValue - minArcOutput.EndOrd();
                        if (targetOrd >= minArcOutput.StartOrd() && targetOrd <= endOrd)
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
                            if (!(bestOutput != null))
                                throw new InvalidOperationException();
                            io.output = bestOutput;
                            // System.out.println("  ret2=" + io);
                            return io;
                        }
                        else
                        {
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