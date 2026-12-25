using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.Lucene103.BlockTree;

/// <summary>
/// Iterates through terms in this field.
/// </summary>
internal sealed class SegmentTermsEnum : BaseTermsEnum
{
    // Lazy init:
    internal IndexInput @in;
    private SegmentTermsEnumFrame[] stack = new SegmentTermsEnumFrame[0];
    private readonly SegmentTermsEnumFrame staticFrame;
    internal SegmentTermsEnumFrame currentFrame;
    internal bool termExists;
    internal readonly FieldReader fr;
    private int targetBeforeCurrentLength;
    // static boolean DEBUG = BlockTreeTermsWriter.DEBUG;
    // What prefix of the current term was present in the index; when we only next() through the
    // index, this stays at 0.  It's only set when
    // we seekCeil/Exact:
    private int validIndexPrefix;
    // assert only:
    private bool eof;
    internal readonly BytesRefBuilder term = new BytesRefBuilder();
    private readonly TrieReader trieReader;
    private TrieReader.Node[] nodes = new TrieReader.Node[1];
    public SegmentTermsEnum(FieldReader fr, TrieReader reader)
    {
        this.fr = fr;
        // Used to hold seek by TermState, or cached seek
        staticFrame = new SegmentTermsEnumFrame(this, -1);
        trieReader = reader;
        currentFrame = staticFrame;
        nodes[0] = trieReader.root;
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
        Stats stats = new Stats(fr.parent.segment, fr.fieldInfo.Name);
        currentFrame = staticFrame;
        TrieReader.Node node = nodes[0] = trieReader.root;
        // Empty string prefix must have an output in the
        // index!
        currentFrame = PushFrame(node, 0);
        currentFrame.fpOrig = currentFrame.fp;
        currentFrame.LoadBlock();
        validIndexPrefix = 0;
        stats.StartBlock(currentFrame, !currentFrame.isLastInFloor);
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
                        goto allTerms;
                    }

                    long lastFP = currentFrame.fpOrig;
                    currentFrame = stack[currentFrame.ord - 1];
                    if (Asserts.Enabled && !(lastFP == currentFrame.lastSubFP))
                        throw new InvalidOperationException("lastFP==currentFrame.lastSubFP"); // if (DEBUG) {
                                                                                               //   System.out.println("  reset validIndexPrefix=" + validIndexPrefix);
                                                                                               // }
                }
            }

            while (true)
            {
                if (currentFrame.Next())
                {
                    // Push to new block:
                    currentFrame = PushFrame(null, currentFrame.lastSubFP, term.Length);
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
    allTerms:

        stats.Finish();
        // Put root frame back:
        currentFrame = staticFrame;
        node = nodes[0] = trieReader.root;
        // Empty string prefix must have an output in the index!
        if (Asserts.Enabled && !node.HasOutput)
            throw new InvalidOperationException("node.HasOutput()");
        currentFrame = PushFrame(node, 0);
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
            SegmentTermsEnumFrame[] next = new SegmentTermsEnumFrame[ArrayUtil.Oversize(1 + ord, RamUsageEstimator.NumBytesObjectRef)];
            Array.Copy(stack, 0, next, 0, stack.Length);
            for (int stackOrd = stack.Length; stackOrd < next.Length; stackOrd++)
            {
                next[stackOrd] = new SegmentTermsEnumFrame(this, stackOrd);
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

    // Pushes a frame we seek'd to
    internal SegmentTermsEnumFrame PushFrame(TrieReader.Node node, int length)
    {
        SegmentTermsEnumFrame f = GetFrame(1 + currentFrame.ord);
        f.hasTerms = node.hasTerms;
        f.hasTermsOrig = f.hasTerms;
        f.isFloor = node.IsFloor;
        if (f.isFloor)
        {
            f.SetFloorData(node.FloorData(trieReader));
        }

        PushFrame(node, node.outputFp, length);
        return f;
    }

    // Pushes next'd frame or seek'd frame; we later
    // lazy-load the frame only when needed
    internal SegmentTermsEnumFrame PushFrame(TrieReader.Node node, long fp, int length)
    {
        SegmentTermsEnumFrame f = GetFrame(1 + currentFrame.ord);
        f.node = node;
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

            if (Asserts.Enabled && !(length == f.prefixLength))
                throw new InvalidOperationException("length==f.prefixLength");
        }
        else
        {
            f.nextEnt = -1;
            f.prefixLength = length;
            f.state.TermBlockOrd = 0;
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
        if (fr.Count > 0 && (target.CompareTo(fr.Min) < 0 || target.CompareTo(fr.Max) > 0))
        {
            return null;
        }

        term.Grow(1 + target.Length);
        if (Asserts.Enabled && !ClearEOF())
            throw new InvalidOperationException("ClearEOF()");
        TrieReader.Node node;
        int targetUpto;
        targetBeforeCurrentLength = currentFrame.ord;
        if (currentFrame != staticFrame)
        {
            node = nodes[0];
            if (Asserts.Enabled && !node.HasOutput)
                throw new InvalidOperationException("node.HasOutput()");
            targetUpto = 0;
            SegmentTermsEnumFrame lastFrame = stack[0];
            if (Asserts.Enabled && !(validIndexPrefix <= term.Length))
                throw new InvalidOperationException("validIndexPrefix<=term.Length()");
            int targetLimit = Math.Min(target.Length, validIndexPrefix);
            int cmp = 0;
            // First compare up to valid seek frames:
            while (targetUpto < targetLimit)
            {
                cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.Bytes[target.Offset + targetUpto] & 0xFF);
                // if (DEBUG) {
                //    System.out.println("    cycle targetUpto=" + targetUpto + " (vs limit=" + targetLimit
                // + ") cmp=" + cmp + " (targetLabel=" + (char) (target.bytes[target.offset + targetUpto]) +
                // " vs termLabel=" + (char) (term.bytes[targetUpto]) + ")"   + " node.output=" +
                // node.output
                // + " output=" + output);
                // }
                if (cmp != 0)
                {
                    break;
                }

                node = nodes[1 + targetUpto];
                if (Asserts.Enabled && !(node.label == (target.Bytes[target.Offset + targetUpto] & 0xFF)))
                    throw new InvalidOperationException("node.label=" + (char)node.label + " targetLabel=" + (char)(target.Bytes[target.Offset + targetUpto] & 0xFF));
                if (node.HasOutput)
                {
                    lastFrame = stack[1 + lastFrame.ord];
                }

                targetUpto++;
            }

            if (cmp == 0)
            {
                // Second compare the rest of the term, but
                // don't save node/output/frame; we only do this
                // to find out if the target term is before,
                // equal or after the current term
                cmp = Arrays.CompareUnsigned(term.Bytes, targetUpto, term.Length, target.Bytes, target.Offset + targetUpto, target.Offset + target.Length);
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
                if (Asserts.Enabled && !(term.Length == target.Length))
                    throw new InvalidOperationException("term.Length()==target.length");
                if (termExists)
                {
                    // if (DEBUG) {
                    //   System.out.println("  target is same as current; return true");
                    // }
                    return IOBooleanSupplier.ToSupplier(() => true);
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
            node = trieReader.root;
            // Empty string prefix must have an output (block) in the index!
            if (Asserts.Enabled && !node.HasOutput)
                throw new InvalidOperationException("node.HasOutput()");
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            currentFrame = PushFrame(node, 0);
        }

        // if (DEBUG) {
        //   System.out.println("  start index loop targetUpto=" + targetUpto + " output=" + output +
        // " currentFrame.ord=" + currentFrame.ord + " targetBeforeCurrentLength=" +
        // targetBeforeCurrentLength);
        // }
        // We are done sharing the common prefix with the incoming target and where we are currently
        // seek'd; now continue walking the index:
        while (targetUpto < target.Length)
        {
            int targetLabel = target.Bytes[target.Offset + targetUpto] & 0xFF;
            TrieReader.Node nextNode = trieReader.LookupChild(targetLabel, node, GetNode(1 + targetUpto));
            if (nextNode == null)
            {
                validIndexPrefix = currentFrame.prefixLength;
                currentFrame.ScanToFloorFrame(target);
                if (!currentFrame.hasTerms)
                {
                    termExists = false;
                    term.SetByteAt(targetUpto, (byte)targetLabel);
                    term.Length = 1 + targetUpto;
                    // if (DEBUG) {
                    //   System.out.println("  FAST NotFound term=" + ToStringUtils.bytesRefToString(term));
                    // }
                    return null;
                }

                return GetIOBooleanSupplier(target, prefetch);
            }
            else
            {
                // Follow this node
                node = nextNode;
                term.SetByteAt(targetUpto, (byte)targetLabel);
                // Aggregate output as we go:
                // if (DEBUG) {
                //   System.out.println("    index: follow label=" + toHex(target.bytes[target.offset +
                // targetUpto]&0xff) + " node.output=" + node.output + " node.nfo=" + node.nextFinalOutput);
                // }
                targetUpto++;
                if (node.HasOutput)
                {
                    // if (DEBUG) System.out.println("    node is final!");
                    currentFrame = PushFrame(node, targetUpto); // if (DEBUG) System.out.println("    curFrame.ord=" + currentFrame.ord + " hasTerms=" +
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
            term.Length = targetUpto;
            // if (DEBUG) {
            //   System.out.println("  FAST NotFound term=" + ToStringUtils.bytesRefToString(term));
            // }
            return null;
        }

        return GetIOBooleanSupplier(target, prefetch);
    }

    private IOBooleanSupplier GetIOBooleanSupplier(BytesRef target, bool prefetch)
    {
        bool doDefer;
        if (prefetch)
        {
            doDefer = currentFrame.PrefetchBlock();
        }
        else
        {
            doDefer = false;
        }

        return new AnonymousIOBooleanSupplier(this, target, doDefer);
    }

    private sealed class AnonymousIOBooleanSupplier : IOBooleanSupplier
    {
        public bool Get()
        {
            this.pclass.currentFrame.LoadBlock();
            TermsEnum.SeekStatus result = this.pclass.currentFrame.ScanToTerm(target, true);
            if (result == SeekStatus.Found)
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

        public bool DoDefer()
        {
            return doDefer;
        }

        private readonly SegmentTermsEnum pclass;
        private readonly BytesRef target;
        private readonly bool doDefer;
        public AnonymousIOBooleanSupplier(SegmentTermsEnum pclass, BytesRef target, bool doDefer)
        {
            this.pclass = pclass;
            this.target = target;
            this.doDefer = doDefer;
        }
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

    public override TermsEnum.SeekStatus SeekCeil(BytesRef target)
    {
        term.Grow(1 + target.Length);
        if (Asserts.Enabled && !ClearEOF())
            throw new InvalidOperationException("ClearEOF()");
        TrieReader.Node node;
        int targetUpto;
        targetBeforeCurrentLength = currentFrame.ord;
        if (currentFrame != staticFrame)
        {
            node = nodes[0];
            if (Asserts.Enabled && !node.HasOutput)
                throw new InvalidOperationException("node.HasOutput()");
            targetUpto = 0;
            SegmentTermsEnumFrame lastFrame = stack[0];
            if (Asserts.Enabled && !(validIndexPrefix <= term.Length))
                throw new InvalidOperationException("validIndexPrefix<=term.Length()");
            int targetLimit = Math.Min(target.Length, validIndexPrefix);
            int cmp = 0;
            // First compare up to valid seek frames:
            while (targetUpto < targetLimit)
            {
                cmp = (term.ByteAt(targetUpto) & 0xFF) - (target.Bytes[target.Offset + targetUpto] & 0xFF);
                // if (DEBUG) {
                // System.out.println("    cycle targetUpto=" + targetUpto + " (vs limit=" + targetLimit +
                // ") cmp=" + cmp + " (targetLabel=" + (char) (target.bytes[target.offset + targetUpto]) +
                // " vs termLabel=" + (char) (term.byteAt(targetUpto)) + ")"   + " node.output=" +
                // node.output
                // + " output=" + output);
                // }
                if (cmp != 0)
                {
                    break;
                }

                node = nodes[1 + targetUpto];
                if (Asserts.Enabled && !(node.label == (target.Bytes[target.Offset + targetUpto] & 0xFF)))
                    throw new InvalidOperationException("node.label=" + (char)node.label + " targetLabel=" + (char)(target.Bytes[target.Offset + targetUpto] & 0xFF));
                if (node.HasOutput)
                {
                    lastFrame = stack[1 + lastFrame.ord];
                }

                targetUpto++;
            }

            if (cmp == 0)
            {
                // Second compare the rest of the term, but
                // don't save node/output/frame:
                cmp = Arrays.CompareUnsigned(term.Bytes, targetUpto, term.Length, target.Bytes, target.Offset + targetUpto, target.Offset + target.Length);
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
                if (Asserts.Enabled && !(term.Length == target.Length))
                    throw new InvalidOperationException("term.Length()==target.length");
                if (termExists)
                {
                    // if (DEBUG) {
                    // System.out.println("  target is same as current; return FOUND");
                    // }
                    return SeekStatus.Found;
                }
                else
                {
                }
            }
        }
        else
        {
            targetBeforeCurrentLength = -1;
            node = nodes[0] = trieReader.root;
            // Empty string prefix must have an output (block) in the index!
            if (Asserts.Enabled && !node.HasOutput)
                throw new InvalidOperationException("node.HasOutput()");
            currentFrame = staticFrame;
            // term.length = 0;
            targetUpto = 0;
            currentFrame = PushFrame(node, 0);
        }

        // if (DEBUG) {
        // System.out.println("  start index loop targetUpto=" + targetUpto + " output=" + output +
        // " currentFrame.ord+1=" + currentFrame.ord + " targetBeforeCurrentLength=" +
        // targetBeforeCurrentLength);
        // }
        // We are done sharing the common prefix with the incoming target and where we are currently
        // seek'd; now continue walking the index:
        while (targetUpto < target.Length)
        {
            int targetLabel = target.Bytes[target.Offset + targetUpto] & 0xFF;
            TrieReader.Node nextNode = trieReader.LookupChild(targetLabel, node, GetNode(1 + targetUpto));
            if (nextNode == null)
            {
                validIndexPrefix = currentFrame.prefixLength;
                currentFrame.ScanToFloorFrame(target);
                currentFrame.LoadBlock();
                // if (DEBUG) System.out.println("  now scanToTerm");
                TermsEnum.SeekStatus seekresult = currentFrame.ScanToTerm(target, false);
                if (seekresult == SeekStatus.End)
                {
                    term.CopyBytes(target);
                    termExists = false;
                    if (Next() != null)
                    {
                        // if (DEBUG) {
                        // System.out.println("  return NotFound term=" +
                        // ToStringUtils.bytesRefToString(term));
                        // }
                        return SeekStatus.NotFound;
                    }
                    else
                    {
                        // if (DEBUG) {
                        // System.out.println("  return END");
                        // }
                        return SeekStatus.End;
                    }
                }
                else
                {
                    // if (DEBUG) {
                    // System.out.println("  return " + result + " term=" +
                    // ToStringUtils.bytesRefToString(term));
                    // }
                    return seekresult;
                }
            }
            else
            {
                // Follow this node
                term.SetByteAt(targetUpto, (byte)targetLabel);
                node = nextNode;
                // if (DEBUG) {
                // System.out.println("    index: follow label=" + (target.bytes[target.offset +
                // targetUpto]&0xff) + " node.output=" + node.output + " node.nfo=" + node.nextFinalOutput);
                // }
                targetUpto++;
                if (node.HasOutput)
                {
                    // if (DEBUG) System.out.println("    node is final!");
                    currentFrame = PushFrame(node, targetUpto); // if (DEBUG) System.out.println("    curFrame.ord=" + currentFrame.ord + " hasTerms=" +
                                                                // currentFrame.hasTerms);
                }
            }
        }

        // validIndexPrefix = targetUpto;
        validIndexPrefix = currentFrame.prefixLength;
        currentFrame.ScanToFloorFrame(target);
        currentFrame.LoadBlock();
        TermsEnum.SeekStatus result = currentFrame.ScanToTerm(target, false);
        if (result == SeekStatus.End)
        {
            term.CopyBytes(target);
            termExists = false;
            if (Next() != null)
            {
                // if (DEBUG) {
                // System.out.println("  return NotFound term=" + term.get().utf8ToString() + " " + term);
                // }
                return SeekStatus.NotFound;
            }
            else
            {
                // if (DEBUG) {
                // System.out.println("  return END");
                // }
                return SeekStatus.End;
            }
        }
        else
        {
            return result;
        }
    }

    private void PrintSeekState(Stream @out)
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
                if (Asserts.Enabled && !(f != null))
                    throw new InvalidOperationException("f!=null");
                BytesRef prefix = new BytesRef(term.Get().Bytes, 0, f.prefixLength);
                if (f.nextEnt == -1)
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek)" : "(next)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefixLength + " prefix=" + prefix + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.TermBlockOrd);
                }
                else
                {
                    @out.Println("    frame " + (isSeekFrame ? "(seek, loaded)" : "(next, loaded)") + " ord=" + ord + " fp=" + f.fp + (f.isFloor ? (" (fpOrig=" + f.fpOrig + ")") : "") + " prefixLen=" + f.prefixLength + " prefix=" + prefix + " nextEnt=" + f.nextEnt + (f.nextEnt == -1 ? "" : (" (of " + f.entCount + ")")) + " hasTerms=" + f.hasTerms + " isFloor=" + f.isFloor + " lastSubFP=" + f.lastSubFP + " isLastInFloor=" + f.isLastInFloor + " mdUpto=" + f.metaDataUpto + " tbOrd=" + f.TermBlockOrd);
                }

                if (Asserts.Enabled && !(!isSeekFrame || f.node != null))
                    throw new InvalidOperationException("isSeekFrame=" + isSeekFrame + " f.node=" + f.node);
                if (f.prefixLength > 0 && isSeekFrame && f.node.label != (term.ByteAt(f.prefixLength - 1) & 0xFF))
                {
                    @out.Println("      broken seek state: node.label=" + (char)f.node.label + " vs term byte=" + (char)(term.ByteAt(f.prefixLength - 1) & 0xFF));
                    throw new Exception("seek state is broken");
                }

                TrieReader.Node node = trieReader.root;
                TrieReader.Node child = new TrieReader.Node();
                for (int i = 0; i < prefix.Length; i++)
                {
                    TrieReader.Node found = trieReader.LookupChild(prefix.Bytes[i + prefix.Offset] & 0xFF, node, child);
                    if (found == null)
                    {
                        throw new Exception("seek state is broken, prefix not exist in index");
                    }

                    node = child;
                    child = new TrieReader.Node();
                }

                if (!node.HasOutput)
                {
                    @out.Println("      broken seek state: prefix is not final in index");
                    throw new Exception("seek state is broken");
                }
                else if (isSeekFrame && !f.isFloor)
                {
                    if (f.fp != node.outputFp || f.hasTerms != node.hasTerms || f.isFloor != node.IsFloor)
                    {
                        @out.Println("      broken seek state: output fp=" + node.outputFp + ", hasTerms=" + node.hasTerms + ", isFloor=" + node.IsFloor + " doesn't match frame fp=" + f.fp + ", hasTerms=" + f.hasTerms + ", isFloor=" + f.isFloor);
                        throw new Exception("seek state is broken");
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
            TrieReader.Node node = nodes[0] = trieReader.root;
            currentFrame = PushFrame(node, 0);
            currentFrame.LoadBlock();
        }

        targetBeforeCurrentLength = currentFrame.ord;
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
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
            if (Asserts.Enabled && !result)
                throw new InvalidOperationException("result");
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
                    if (Asserts.Enabled && !SetEOF())
                        throw new InvalidOperationException("SetEOF()");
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
                currentFrame = PushFrame(null, currentFrame.lastSubFP, term.Length);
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

    public override BytesRef Term
    {
        get
        {
            if (Asserts.Enabled && !(!eof))
                throw new InvalidOperationException("!eof");
            return term.Get();
        }
    }

    public override int DocFreq
    {
        get
        {
            if (Asserts.Enabled && !(!eof))
                throw new InvalidOperationException("!eof");
            // if (DEBUG) System.out.println("BTR.docFreq");
            currentFrame.DecodeMetaData();
            // if (DEBUG) System.out.println("  return " + currentFrame.state.docFreq);
            return currentFrame.state.DocFreq;
        }
    }

    public override long TotalTermFreq
    {
        get
        {
            if (Asserts.Enabled && !(!eof))
                throw new InvalidOperationException("!eof");
            currentFrame.DecodeMetaData();
            return currentFrame.state.TotalTermFreq;
        }
    }

    public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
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
        return fr.parent.postingsReader.GetPostings(fr.fieldInfo, currentFrame.state, reuse, flags);
    }

    public override ImpactsEnum GetImpacts(int flags)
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
        return fr.parent.postingsReader.GetImpacts(fr.fieldInfo, currentFrame.state, flags);
    }

    public override void SeekExact(BytesRef target, TermState otherState)
    {
        // if (DEBUG) {
        //   System.out.println("BTTR.seekExact termState seg=" + segment + " target=" +
        // target.utf8ToString() + " " + target + " state=" + otherState);
        // }
        if (Asserts.Enabled && !ClearEOF())
            throw new InvalidOperationException("ClearEOF()");
        if (target.CompareTo(term.Get()) != 0 || !termExists)
        {
            if (Asserts.Enabled && !(otherState != null && otherState is BlockTermState))
                throw new InvalidOperationException("otherState!=null&&otherStateisBlockTermState");
            currentFrame = staticFrame;
            currentFrame.state.CopyFrom(otherState);
            term.CopyBytes(target);
            currentFrame.metaDataUpto = currentFrame.TermBlockOrd;
            if (Asserts.Enabled && !(currentFrame.metaDataUpto > 0))
                throw new InvalidOperationException("currentFrame.metaDataUpto>0");
            validIndexPrefix = 0;
        }
        else
        {
        }
    }

    public override TermState GetTermState()
    {
        if (Asserts.Enabled && !(!eof))
            throw new InvalidOperationException("!eof");
        currentFrame.DecodeMetaData();
        TermState ts = currentFrame.state.Clone();
        // if (DEBUG) System.out.println("BTTR.termState seg=" + segment + " state=" + ts);
        return ts;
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
}
