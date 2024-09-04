using static Lucene.Util.Fst.FST<object>.Arc<object>;
using Lucene.Util;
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

namespace Lucene.Util.Fst;
internal abstract class FSTEnum<T>
{
    protected readonly FST<T> fst;
    protected FST<T>.Arc<T>[] arcs = new FST<T>.Arc<T>[10];
    // outputs are cumulative
    protected T[] output = (T[])(new T[10]);
    protected readonly T NO_OUTPUT;
    protected readonly FST<T>.BytesReader fstReader;
    protected int upto;
    internal int targetLength;
    /// <summary>
    /// doFloor controls the behavior of advance: if it's true doFloor is true, advance positions to
    /// the biggest term before target.
    /// </summary>
    internal FSTEnum(FST<T> fst)
    {
        this.fst = fst;
        fstReader = FST<T>.GetBytesReader();
        NO_OUTPUT = FST<T>.outputs.GetNoOutput();
        FST<T>.GetFirstArc(GetArc(0));
        output[0] = NO_OUTPUT;
    }

    protected abstract int GetTargetLabel();
    protected abstract int GetCurrentLabel();
    protected abstract void SetCurrentLabel(int label);
    protected abstract void Grow();
    /// <summary>
    /// Rewinds enum state to match the shared prefix between current term and target term
    /// </summary>
    private void RewindPrefix()
    {
        if (upto == 0)
        {
            // System.out.println("  init");
            upto = 1;
            FST<T>.ReadFirstTargetArc(GetArc(0), GetArc(1), fstReader);
            return;
        }

        int currentLimit = upto;
        upto = 1;
        while (upto < currentLimit && upto <= targetLength + 1)
        {
            int cmp = GetCurrentLabel() - GetTargetLabel();
            if (cmp < 0)
            {
                // seek forward
                // System.out.println("    seek fwd");
                break;
            }
            else if (cmp > 0)
            {
                // seek backwards -- reset this arc to the first arc
                FST<T>.Arc<T> arc = GetArc(upto);
                FST<T>.ReadFirstTargetArc(GetArc(upto - 1), arc, fstReader);
                // System.out.println("    seek first arc");
                break;
            }

            upto++;
        } // System.out.println("  fall through upto=" + upto);
    }

    protected virtual void DoNext()
    {
        // System.out.println("FE: next upto=" + upto);
        if (upto == 0)
        {
            // System.out.println("  init");
            upto = 1;
            FST<T>.ReadFirstTargetArc(GetArc(0), GetArc(1), fstReader);
        }
        else
        {
            // pop
            // System.out.println("  check pop curArc target=" + arcs[upto].target + " label=" +
            // arcs[upto].label + " isLast?=" + arcs[upto].isLast());
            while (arcs[upto].IsLast())
            {
                upto--;
                if (upto == 0)
                {
                    // System.out.println("  eof");
                    return;
                }
            }

            FST<T>.ReadNextArc(arcs[upto], fstReader);
        }

        PushFirst();
    }

    // TODO: should we return a status here (SEEK_FOUND / SEEK_NOT_FOUND /
    // SEEK_END)?  saves the eq check above?
    /// <summary>
    /// Seeks to smallest term that's &gt;= target.
    /// </summary>
    protected virtual void DoSeekCeil()
    {
        // System.out.println("    advance len=" + target.length + " curlen=" + current.length);
        // TODO: possibly caller could/should provide common
        // prefix length?  ie this work may be redundant if
        // caller is in fact intersecting against its own
        // automaton
        // System.out.println("FE.seekCeil upto=" + upto);
        // Save time by starting at the end of the shared prefix
        // b/w our current term & the target:
        RewindPrefix();
        FST<T>.Arc<T> arc = GetArc(upto);
        // System.out.println("  init targetLabel=" + targetLabel);
        // Now scan forward, matching the new suffix of the target
        while (arc != null)
        {
            int targetLabel = GetTargetLabel();
            // System.out.println("  cycle upto=" + upto + " arc.label=" + arc.label + " (" + (char)
            // arc.label + ") vs targetLabel=" + targetLabel);
            if (arc.BytesPerArc() != 0 && arc.Label() != FST<T>.END_LABEL)
            {
                // Arcs are in an array
                FST<T>.BytesReader @in = FST<T>.GetBytesReader();
                if (arc.NodeFlags() == FST<T>.ARCS_FOR_DIRECT_ADDRESSING)
                {
                    arc = DoSeekCeilArrayDirectAddressing(arc, targetLabel, @in);
                }
                else if (arc.NodeFlags() == FST<T>.ARCS_FOR_BINARY_SEARCH)
                {
                    arc = DoSeekCeilArrayPacked(arc, targetLabel, @in);
                }
                else
                {
                    if (!(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
                        Debug.Fail("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
                    arc = DoSeekCeilArrayContinuous(arc, targetLabel, @in);
                }
            }
            else
            {
                arc = DoSeekCeilList(arc, targetLabel);
            }
        }
    }

    private FST<T>.Arc<T> DoSeekCeilArrayContinuous(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        int targetIndex = targetLabel - arc.FirstLabel();
        if (targetIndex >= arc.NumArcs())
        {
            RollbackToLastForkThenPush();
            return null;
        }
        else
        {
            if (targetIndex < 0)
            {
                FST<T>.ReadArcByContinuous(arc, @in, 0);
                if (!(arc.Label() > targetLabel))
                    Debug.Fail("arc.Label()>targetLabel");
                PushFirst();
                return null;
            }
            else
            {
                FST<T>.ReadArcByContinuous(arc, @in, targetIndex);
                if (!(arc.Label() == targetLabel))
                    Debug.Fail("arc.Label()==targetLabel");
                // found -- copy pasta from below
                output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
                if (targetLabel == FST<T>.END_LABEL)
                {
                    return null;
                }

                SetCurrentLabel(arc.Label());
                Incr();
                return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
            }
        }
    }

    private FST<T>.Arc<T> DoSeekCeilArrayDirectAddressing(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        int targetIndex = targetLabel - arc.FirstLabel();
        if (targetIndex >= arc.NumArcs())
        {
            RollbackToLastForkThenPush();
            return null;
        }
        else
        {
            if (targetIndex < 0)
            {
                targetIndex = -1;
            }
            else if (BitTable.IsBitSet(targetIndex, arc, @in))
            {
                FST<T>.ReadArcByDirectAddressing(arc, @in, targetIndex);
                if (!(arc.Label() == targetLabel))
                    Debug.Fail("arc.Label()==targetLabel");
                // found -- copy pasta from below
                output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
                if (targetLabel == FST<T>.END_LABEL)
                {
                    return null;
                }

                SetCurrentLabel(arc.Label());
                Incr();
                return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
            }

            // Not found, return the next arc (ceil).
            int ceilIndex = BitTable.NextBitSet(targetIndex, arc, @in);
            if (!(ceilIndex != -1))
                Debug.Fail("ceilIndex!=-1");
            FST<T>.ReadArcByDirectAddressing(arc, @in, ceilIndex);
            if (!(arc.Label() > targetLabel))
                Debug.Fail("arc.Label()>targetLabel");
            PushFirst();
            return null;
        }
    }

    private FST<T>.Arc<T> DoSeekCeilArrayPacked(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        // The array is packed -- use binary search to find the target.
        int idx = Util.BinarySearch(fst, arc, targetLabel);
        if (idx >= 0)
        {
            // Match
            FST<T>.ReadArcByIndex(arc, @in, idx);
            if (!(arc.ArcIdx() == idx))
                Debug.Fail("arc.ArcIdx()==idx");
            if (!(arc.Label() == targetLabel))
                Debug.Fail("arc.label=" + arc.Label() + " vs targetLabel=" + targetLabel + " mid=" + idx);
            output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST<T>.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }

        idx = -1 - idx;
        if (idx == arc.NumArcs())
        {
            // Dead end
            FST<T>.ReadArcByIndex(arc, @in, idx - 1);
            if (!(arc.IsLast()))
                Debug.Fail("arc.IsLast()");
            // Dead end (target is after the last arc);
            // rollback to last fork then push
            upto--;
            while (true)
            {
                if (upto == 0)
                {
                    return null;
                }

                FST<T>.Arc<T> prevArc = GetArc(upto);
                // System.out.println("  rollback upto=" + upto + " arc.label=" + prevArc.label + "
                // isLast?=" + prevArc.isLast());
                if (!prevArc.IsLast())
                {
                    FST<T>.ReadNextArc(prevArc, fstReader);
                    PushFirst();
                    return null;
                }

                upto--;
            }
        }
        else
        {
            // Ceiling - arc with least higher label
            FST<T>.ReadArcByIndex(arc, @in, idx);
            if (!(arc.Label() > targetLabel))
                Debug.Fail("arc.Label()>targetLabel");
            PushFirst();
            return null;
        }
    }

    private FST<T>.Arc<T> DoSeekCeilList(FST<T>.Arc<T> arc, int targetLabel)
    {
        // Arcs are not array'd -- must do linear scan:
        if (arc.Label() == targetLabel)
        {
            // recurse
            output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST<T>.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }
        else if (arc.Label() > targetLabel)
        {
            PushFirst();
            return null;
        }
        else if (arc.IsLast())
        {
            // Dead end (target is after the last arc);
            // rollback to last fork then push
            upto--;
            while (true)
            {
                if (upto == 0)
                {
                    return null;
                }

                FST<T>.Arc<T> prevArc = GetArc(upto);
                // System.out.println("  rollback upto=" + upto + " arc.label=" + prevArc.label + "
                // isLast?=" + prevArc.isLast());
                if (!prevArc.IsLast())
                {
                    FST<T>.ReadNextArc(prevArc, fstReader);
                    PushFirst();
                    return null;
                }

                upto--;
            }
        }
        else
        {
            // keep scanning
            // System.out.println("    next scan");
            FST<T>.ReadNextArc(arc, fstReader);
        }

        return arc;
    }

    // Todo: should we return a status here (SEEK_FOUND / SEEK_NOT_FOUND /
    // SEEK_END)?  saves the eq check above?
    /// <summary>
    /// Seeks to largest term that's &lt;= target.
    /// </summary>
    internal virtual void DoSeekFloor()
    {
        // TODO: possibly caller could/should provide common
        // prefix length?  ie this work may be redundant if
        // caller is in fact intersecting against its own
        // automaton
        // System.out.println("FE: seek floor upto=" + upto);
        // Save CPU by starting at the end of the shared prefix
        // b/w our current term & the target:
        RewindPrefix();
        FST<T>.Arc<T> arc = GetArc(upto);
        // System.out.println("FE: init targetLabel=" + targetLabel);
        // Now scan forward, matching the new suffix of the target
        while (arc != null)
        {
            // System.out.println("  cycle upto=" + upto + " arc.label=" + arc.label + " (" + (char)
            // arc.label + ") targetLabel=" + targetLabel + " isLast?=" + arc.isLast() + " bba=" +
            // arc.bytesPerArc);
            int targetLabel = GetTargetLabel();
            if (arc.BytesPerArc() != 0 && arc.Label() != FST<T>.END_LABEL)
            {
                // Arcs are in an array
                FST<T>.BytesReader @in = FST<T>.GetBytesReader();
                if (arc.NodeFlags() == FST<T>.ARCS_FOR_DIRECT_ADDRESSING)
                {
                    arc = DoSeekFloorArrayDirectAddressing(arc, targetLabel, @in);
                }
                else if (arc.NodeFlags() == FST<T>.ARCS_FOR_BINARY_SEARCH)
                {
                    arc = DoSeekFloorArrayPacked(arc, targetLabel, @in);
                }
                else
                {
                    if (!(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
                        Debug.Fail("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
                    arc = DoSeekFloorContinuous(arc, targetLabel, @in);
                }
            }
            else
            {
                arc = DoSeekFloorList(arc, targetLabel);
            }
        }
    }

    private FST<T>.Arc<T> DoSeekFloorContinuous(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        int targetIndex = targetLabel - arc.FirstLabel();
        if (targetIndex < 0)
        {
            // Before first arc.
            return BacktrackToFloorArc(arc, targetLabel, @in);
        }
        else if (targetIndex >= arc.NumArcs())
        {
            // After last arc.
            FST<T>.ReadLastArcByContinuous(arc, @in);
            if (!(arc.Label() < targetLabel))
                Debug.Fail("arc.Label()<targetLabel");
            if (!(arc.IsLast()))
                Debug.Fail("arc.IsLast()");
            PushLast();
            return null;
        }
        else
        {
            // Within label range.
            FST<T>.ReadArcByContinuous(arc, @in, targetIndex);
            if (!(arc.Label() == targetLabel))
                Debug.Fail("arc.Label()==targetLabel");
            // found -- copy pasta from below
            output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST<T>.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }
    }

    private FST<T>.Arc<T> DoSeekFloorArrayDirectAddressing(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        int targetIndex = targetLabel - arc.FirstLabel();
        if (targetIndex < 0)
        {
            // Before first arc.
            return BacktrackToFloorArc(arc, targetLabel, @in);
        }
        else if (targetIndex >= arc.NumArcs())
        {
            // After last arc.
            FST<T>.ReadLastArcByDirectAddressing(arc, @in);
            if (!(arc.Label() < targetLabel))
                Debug.Fail("arc.Label()<targetLabel");
            if (!(arc.IsLast()))
                Debug.Fail("arc.IsLast()");
            PushLast();
            return null;
        }
        else
        {
            // Within label range.
            if (BitTable.IsBitSet(targetIndex, arc, @in))
            {
                FST<T>.ReadArcByDirectAddressing(arc, @in, targetIndex);
                if (!(arc.Label() == targetLabel))
                    Debug.Fail("arc.Label()==targetLabel");
                // found -- copy pasta from below
                output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
                if (targetLabel == FST<T>.END_LABEL)
                {
                    return null;
                }

                SetCurrentLabel(arc.Label());
                Incr();
                return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
            }

            // Scan backwards to find a floor arc.
            int floorIndex = BitTable.PreviousBitSet(targetIndex, arc, @in);
            if (!(floorIndex != -1))
                Debug.Fail("floorIndex!=-1");
            FST<T>.ReadArcByDirectAddressing(arc, @in, floorIndex);
            if (!(arc.Label() < targetLabel))
                Debug.Fail("arc.Label()<targetLabel");
            if (!(arc.IsLast() || fst.ReadNextArcLabel(arc, @in) > targetLabel))
                Debug.Fail("arc.IsLast()||fst.ReadNextArcLabel(arc,@in)>targetLabel");
            PushLast();
            return null;
        }
    }

    /// <summary>
    /// Target is beyond the last arc, out of label range. Dead end (target is after the last arc);
    /// rollback to last fork then push
    /// </summary>
    private void RollbackToLastForkThenPush()
    {
        upto--;
        while (true)
        {
            if (upto == 0)
            {
                return;
            }

            FST<T>.Arc<T> prevArc = GetArc(upto);
            // System.out.println("  rollback upto=" + upto + " arc.label=" + prevArc.label + "
            // isLast?=" + prevArc.isLast());
            if (!prevArc.IsLast())
            {
                FST<T>.ReadNextArc(prevArc, fstReader);
                PushFirst();
                return;
            }

            upto--;
        }
    }

    /// <summary>
    /// Backtracks until it finds a node which first arc is before our target label.` Then on the node,
    /// finds the arc just before the targetLabel.
    /// </summary>
    /// <returns>null to continue the seek floor recursion loop.</returns>
    private FST<T>.Arc<T> BacktrackToFloorArc(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        while (true)
        {
            // First, walk backwards until we find a node which first arc is before our target label.
            FST<T>.ReadFirstTargetArc(GetArc(upto - 1), arc, fstReader);
            if (arc.Label() < targetLabel)
            {
                // Then on this node, find the arc just before the targetLabel.
                if (!arc.IsLast())
                {
                    if (arc.BytesPerArc() != 0 && arc.Label() != FST<T>.END_LABEL)
                    {
                        if (arc.NodeFlags() == FST<T>.ARCS_FOR_BINARY_SEARCH)
                        {
                            FindNextFloorArcBinarySearch(arc, targetLabel, @in);
                        }
                        else if (arc.NodeFlags() == FST<T>.ARCS_FOR_DIRECT_ADDRESSING)
                        {
                            FindNextFloorArcDirectAddressing(arc, targetLabel, @in);
                        }
                        else
                        {
                            if (!(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
                                Debug.Fail("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
                            FindNextFloorArcContinuous(arc, targetLabel, @in);
                        }
                    }
                    else
                    {
                        while (!arc.IsLast() && FST<T>.ReadNextArcLabel(arc, @in) < targetLabel)
                        {
                            FST<T>.ReadNextArc(arc, fstReader);
                        }
                    }
                }

                if (!(arc.Label() < targetLabel))
                    Debug.Fail("arc.Label()<targetLabel");
                if (!(arc.IsLast() || fst.ReadNextArcLabel(arc, @in) >= targetLabel))
                    Debug.Fail("arc.IsLast()||fst.ReadNextArcLabel(arc,@in)>=targetLabel");
                PushLast();
                return null;
            }

            upto--;
            if (upto == 0)
            {
                return null;
            }

            targetLabel = GetTargetLabel();
            arc = GetArc(upto);
        }
    }

    /// <summary>
    /// Finds and reads an arc on the current node which label is strictly less than the given label.
    /// Skips the first arc, finds next floor arc; or none if the floor arc is the first arc itself (in
    /// this case it has already been read).
    /// 
    /// <p>Precondition: the given arc is the first arc of the node.
    /// </summary>
    private void FindNextFloorArcDirectAddressing(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        if (!(arc.NodeFlags() == FST.ARCS_FOR_DIRECT_ADDRESSING))
            Debug.Fail("arc.NodeFlags()==FST.ARCS_FOR_DIRECT_ADDRESSING");
        if (!(arc.Label() != FST.END_LABEL))
            Debug.Fail("arc.Label()!=FST.END_LABEL");
        if (!(arc.Label() == arc.FirstLabel()))
            Debug.Fail("arc.Label()==arc.FirstLabel()");
        if (arc.NumArcs() > 1)
        {
            int targetIndex = targetLabel - arc.FirstLabel();
            if (!(targetIndex >= 0))
                Debug.Fail("targetIndex>=0");
            if (targetIndex >= arc.NumArcs())
            {
                // Beyond last arc. Take last arc.
                FST<T>.ReadLastArcByDirectAddressing(arc, @in);
            }
            else
            {
                // Take the preceding arc, even if the target is present.
                int floorIndex = BitTable.PreviousBitSet(targetIndex, arc, @in);
                if (floorIndex > 0)
                {
                    FST<T>.ReadArcByDirectAddressing(arc, @in, floorIndex);
                }
            }
        }
    }

    /// <summary>
    /// Same as {@link #findNextFloorArcDirectAddressing} for continuous node.
    /// </summary>
    private void FindNextFloorArcContinuous(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        if (!(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
            Debug.Fail("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
        if (!(arc.Label() != FST.END_LABEL))
            Debug.Fail("arc.Label()!=FST.END_LABEL");
        if (!(arc.Label() == arc.FirstLabel()))
            Debug.Fail("arc.Label()==arc.FirstLabel()");
        if (arc.NumArcs() > 1)
        {
            int targetIndex = targetLabel - arc.FirstLabel();
            if (!(targetIndex >= 0))
                Debug.Fail("targetIndex>=0");
            if (targetIndex >= arc.NumArcs())
            {
                // Beyond last arc. Take last arc.
                FST<T>.ReadLastArcByContinuous(arc, @in);
            }
            else
            {
                FST<T>.ReadArcByContinuous(arc, @in, targetIndex - 1);
            }
        }
    }

    /// <summary>
    /// Same as {@link #findNextFloorArcDirectAddressing} for binary search node.
    /// </summary>
    private void FindNextFloorArcBinarySearch(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        if (!(arc.NodeFlags() == FST.ARCS_FOR_BINARY_SEARCH))
            Debug.Fail("arc.NodeFlags()==FST.ARCS_FOR_BINARY_SEARCH");
        if (!(arc.Label() != FST.END_LABEL))
            Debug.Fail("arc.Label()!=FST.END_LABEL");
        if (!(arc.ArcIdx() == 0))
            Debug.Fail("arc.ArcIdx()==0");
        if (arc.NumArcs() > 1)
        {
            int idx = Util.BinarySearch(fst, arc, targetLabel);
            if (!(idx != -1))
                Debug.Fail("idx!=-1");
            if (idx > 1)
            {
                FST<T>.ReadArcByIndex(arc, @in, idx - 1);
            }
            else if (idx < -2)
            {
                FST<T>.ReadArcByIndex(arc, @in, -2 - idx);
            }
        }
    }

    private FST<T>.Arc<T> DoSeekFloorArrayPacked(FST<T>.Arc<T> arc, int targetLabel, FST<T>.BytesReader @in)
    {
        // Arcs are fixed array -- use binary search to find the target.
        int idx = Util.BinarySearch(fst, arc, targetLabel);
        if (idx >= 0)
        {
            // Match -- recurse
            // System.out.println("  match!  arcIdx=" + idx);
            FST<T>.ReadArcByIndex(arc, @in, idx);
            if (!(arc.ArcIdx() == idx))
                Debug.Fail("arc.ArcIdx()==idx");
            if (!(arc.Label() == targetLabel))
                Debug.Fail("arc.label=" + arc.Label() + " vs targetLabel=" + targetLabel + " mid=" + idx);
            output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST<T>.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }
        else if (idx == -1)
        {
            // Before first arc.
            return BacktrackToFloorArc(arc, targetLabel, @in);
        }
        else
        {
            // There is a floor arc; idx will be (-1 - (floor + 1)).
            FST<T>.ReadArcByIndex(arc, @in, -2 - idx);
            if (!(arc.IsLast() || fst.ReadNextArcLabel(arc, @in) > targetLabel))
                Debug.Fail("arc.IsLast()||fst.ReadNextArcLabel(arc,@in)>targetLabel");
            if (!(arc.Label() < targetLabel))
                Debug.Fail("arc.label=" + arc.Label() + " vs targetLabel=" + targetLabel);
            PushLast();
            return null;
        }
    }

    private FST<T>.Arc<T> DoSeekFloorList(FST<T>.Arc<T> arc, int targetLabel)
    {
        if (arc.Label() == targetLabel)
        {
            // Match -- recurse
            output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST<T>.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }
        else if (arc.Label() > targetLabel)
        {
            // TODO: if each arc could somehow read the arc just
            // before, we can save this re-scan.  The ceil case
            // doesn't need this because it reads the next arc
            // instead:
            while (true)
            {
                // First, walk backwards until we find a first arc
                // that's before our target label:
                FST<T>.ReadFirstTargetArc(GetArc(upto - 1), arc, fstReader);
                if (arc.Label() < targetLabel)
                {
                    // Then, scan forwards to the arc just before
                    // the targetLabel:
                    while (!arc.IsLast() && FST<T>.ReadNextArcLabel(arc, fstReader) < targetLabel)
                    {
                        FST<T>.ReadNextArc(arc, fstReader);
                    }

                    PushLast();
                    return null;
                }

                upto--;
                if (upto == 0)
                {
                    return null;
                }

                targetLabel = GetTargetLabel();
                arc = GetArc(upto);
            }
        }
        else if (!arc.IsLast())
        {
            // System.out.println("  check next label=" + fst.readNextArcLabel(arc) + " (" + (char)
            // FST<T>.readNextArcLabel(arc) + ")");
            if (FST<T>.ReadNextArcLabel(arc, fstReader) > targetLabel)
            {
                PushLast();
                return null;
            }
            else
            {
                // keep scanning
                return FST<T>.ReadNextArc(arc, fstReader);
            }
        }
        else
        {
            PushLast();
            return null;
        }
    }

    /// <summary>
    /// Seeks to exactly target term.
    /// </summary>
    internal virtual bool DoSeekExact()
    {
        // TODO: possibly caller could/should provide common
        // prefix length?  ie this work may be redundant if
        // caller is in fact intersecting against its own
        // automaton
        // System.out.println("FE: seek exact upto=" + upto);
        // Save time by starting at the end of the shared prefix
        // b/w our current term & the target:
        RewindPrefix();
        // System.out.println("FE: after rewind upto=" + upto);
        FST<T>.Arc<T> arc = GetArc(upto - 1);
        int targetLabel = GetTargetLabel();
        FST<T>.BytesReader fstReader = FST<T>.GetBytesReader();
        while (true)
        {
            // System.out.println("  cycle target=" + (targetLabel == -1 ? "-1" : (char) targetLabel));
            FST<T>.Arc<T> nextArc = FST<T>.FindTargetArc(targetLabel, arc, GetArc(upto), fstReader);
            if (nextArc == null)
            {
                // short circuit
                // upto--;
                // upto = 0;
                FST<T>.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
                // System.out.println("  no match upto=" + upto);
                return false;
            }

            // Match -- recurse:
            output[upto] = FST<T>.outputs.Add(output[upto - 1], nextArc.Output());
            if (targetLabel == FST<T>.END_LABEL)
            {
                // System.out.println("  return found; upto=" + upto + " output=" + output[upto] + "
                // nextArc=" + nextArc.isLast());
                return true;
            }

            SetCurrentLabel(targetLabel);
            Incr();
            targetLabel = GetTargetLabel();
            arc = nextArc;
        }
    }

    private void Incr()
    {
        upto++;
        Grow();
        if (arcs.Length <= upto)
        {
            FST<T>.Arc<T>[] newArcs = new FST<T>.Arc[ArrayUtil.Oversize(1 + upto, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(arcs, 0, newArcs, 0, arcs.Length);
            arcs = newArcs;
        }

        if (output.Length <= upto)
        {
            T[] newOutput = (T[])(new object[ArrayUtil.Oversize(1 + upto, RamUsageEstimator.NUM_BYTES_OBJECT_REF)]);
            Array.Copy(output, 0, newOutput, 0, output.Length);
            output = newOutput;
        }
    }

    // Appends current arc, and then recurses from its target,
    // appending first arc all the way to the final node
    private void PushFirst()
    {
        FST<T>.Arc<T> arc = arcs[upto];
        if (!(arc != null))
            Debug.Fail("arc!=null");
        while (true)
        {
            output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
            if (arc.Label() == FST<T>.END_LABEL)
            {
                // Final node
                break;
            }

            // System.out.println("  pushFirst label=" + (char) arc.label + " upto=" + upto + " output=" +
            // FST<T>.outputs.outputToString(output[upto]));
            SetCurrentLabel(arc.Label());
            Incr();
            FST<T>.Arc<T> nextArc = GetArc(upto);
            FST<T>.ReadFirstTargetArc(arc, nextArc, fstReader);
            arc = nextArc;
        }
    }

    // Recurses from current arc, appending last arc all the
    // way to the first final node
    private void PushLast()
    {
        FST<T>.Arc<T> arc = arcs[upto];
        if (!(arc != null))
            Debug.Fail("arc!=null");
        while (true)
        {
            SetCurrentLabel(arc.Label());
            output[upto] = FST<T>.outputs.Add(output[upto - 1], arc.Output());
            if (arc.Label() == FST<T>.END_LABEL)
            {
                // Final node
                break;
            }

            Incr();
            arc = FST<T>.ReadLastTargetArc(arc, GetArc(upto), fstReader);
        }
    }

    private FST<T>.Arc<T> GetArc(int idx)
    {
        if (arcs[idx] == null)
        {
            arcs[idx] = new FST<T>.Arc();
        }

        return arcs[idx];
    }
}