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
public abstract class FSTEnum<T>
    where T : class
{
    protected readonly FST<T> fst;
    internal FST.Arc<T>[] arcs = new FST.Arc<T>[10];
    // outputs are cumulative
    protected T[] output = (T[])(new T[10]);
    protected readonly T NO_OUTPUT;
    protected readonly FST.BytesReader fstReader;
    internal int upto;
    internal int targetLength;
    /// <summary>
    /// doFloor controls the behavior of advance: if it's true doFloor is true, advance positions to
    /// the biggest term before target.
    /// </summary>
    internal FSTEnum(FST<T> fst)
    {
        this.fst = fst;
        fstReader = fst.GetBytesReader();
        NO_OUTPUT = fst.outputs.GetNoOutput();
        fst.GetFirstArc(GetArc(0));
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
            fst.ReadFirstTargetArc(GetArc(0), GetArc(1), fstReader);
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
                FST.Arc<T> arc = GetArc(upto);
                fst.ReadFirstTargetArc(GetArc(upto - 1), arc, fstReader);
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
            fst.ReadFirstTargetArc(GetArc(0), GetArc(1), fstReader);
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

            fst.ReadNextArc(arcs[upto], fstReader);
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
        FST.Arc<T> arc = GetArc(upto);
        // System.out.println("  init targetLabel=" + targetLabel);
        // Now scan forward, matching the new suffix of the target
        while (arc != null)
        {
            int targetLabel = GetTargetLabel();
            // System.out.println("  cycle upto=" + upto + " arc.label=" + arc.label + " (" + (char)
            // arc.label + ") vs targetLabel=" + targetLabel);
            if (arc.BytesPerArc() != 0 && arc.Label() != FST.END_LABEL)
            {
                // Arcs are in an array
                FST.BytesReader @in = fst.GetBytesReader();
                if (arc.NodeFlags() == FST.ARCS_FOR_DIRECT_ADDRESSING)
                {
                    arc = DoSeekCeilArrayDirectAddressing(arc, targetLabel, @in);
                }
                else if (arc.NodeFlags() == FST.ARCS_FOR_BINARY_SEARCH)
                {
                    arc = DoSeekCeilArrayPacked(arc, targetLabel, @in);
                }
                else
                {
                    if (Asserts.Enabled && !(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
                        throw new InvalidOperationException("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
                    arc = DoSeekCeilArrayContinuous(arc, targetLabel, @in);
                }
            }
            else
            {
                arc = DoSeekCeilList(arc, targetLabel);
            }
        }
    }

    private FST.Arc<T> DoSeekCeilArrayContinuous(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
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
                fst.ReadArcByContinuous(arc, @in, 0);
                if (Asserts.Enabled && !(arc.Label() > targetLabel))
                    throw new InvalidOperationException("arc.Label()>targetLabel");
                PushFirst();
                return null;
            }
            else
            {
                fst.ReadArcByContinuous(arc, @in, targetIndex);
                if (Asserts.Enabled && !(arc.Label() == targetLabel))
                    throw new InvalidOperationException("arc.Label()==targetLabel");
                // found -- copy pasta from below
                output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
                if (targetLabel == FST.END_LABEL)
                {
                    return null;
                }

                SetCurrentLabel(arc.Label());
                Incr();
                return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
            }
        }
    }

    private FST.Arc<T> DoSeekCeilArrayDirectAddressing(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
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
            else if (FST.Arc<T>.BitTable.IsBitSet(targetIndex, arc, @in))
            {
                fst.ReadArcByDirectAddressing(arc, @in, targetIndex);
                if (Asserts.Enabled && !(arc.Label() == targetLabel))
                    throw new InvalidOperationException("arc.Label()==targetLabel");
                // found -- copy pasta from below
                output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
                if (targetLabel == FST.END_LABEL)
                {
                    return null;
                }

                SetCurrentLabel(arc.Label());
                Incr();
                return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
            }

            // Not found, return the next arc (ceil).
            int ceilIndex = FST.Arc<T>.BitTable.NextBitSet(targetIndex, arc, @in);
            if (Asserts.Enabled && !(ceilIndex != -1))
                throw new InvalidOperationException("ceilIndex!=-1");
            fst.ReadArcByDirectAddressing(arc, @in, ceilIndex);
            if (Asserts.Enabled && !(arc.Label() > targetLabel))
                throw new InvalidOperationException("arc.Label()>targetLabel");
            PushFirst();
            return null;
        }
    }

    private FST.Arc<T> DoSeekCeilArrayPacked(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
    {
        // The array is packed -- use binary search to find the target.
        int idx = Util.BinarySearch(fst, arc, targetLabel);
        if (idx >= 0)
        {
            // Match
            fst.ReadArcByIndex(arc, @in, idx);
            if (Asserts.Enabled && !(arc.ArcIdx() == idx))
                throw new InvalidOperationException("arc.ArcIdx()==idx");
            if (Asserts.Enabled && !(arc.Label() == targetLabel))
                throw new InvalidOperationException("arc.label=" + arc.Label() + " vs targetLabel=" + targetLabel + " mid=" + idx);
            output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }

        idx = -1 - idx;
        if (idx == arc.NumArcs())
        {
            // Dead end
            fst.ReadArcByIndex(arc, @in, idx - 1);
            if (Asserts.Enabled && !(arc.IsLast()))
                throw new InvalidOperationException("arc.IsLast()");
            // Dead end (target is after the last arc);
            // rollback to last fork then push
            upto--;
            while (true)
            {
                if (upto == 0)
                {
                    return null;
                }

                FST.Arc<T> prevArc = GetArc(upto);
                // System.out.println("  rollback upto=" + upto + " arc.label=" + prevArc.label + "
                // isLast?=" + prevArc.isLast());
                if (!prevArc.IsLast())
                {
                    fst.ReadNextArc(prevArc, fstReader);
                    PushFirst();
                    return null;
                }

                upto--;
            }
        }
        else
        {
            // Ceiling - arc with least higher label
            fst.ReadArcByIndex(arc, @in, idx);
            if (Asserts.Enabled && !(arc.Label() > targetLabel))
                throw new InvalidOperationException("arc.Label()>targetLabel");
            PushFirst();
            return null;
        }
    }

    private FST.Arc<T> DoSeekCeilList(FST.Arc<T> arc, int targetLabel)
    {
        // Arcs are not array'd -- must do linear scan:
        if (arc.Label() == targetLabel)
        {
            // recurse
            output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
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

                FST.Arc<T> prevArc = GetArc(upto);
                // System.out.println("  rollback upto=" + upto + " arc.label=" + prevArc.label + "
                // isLast?=" + prevArc.isLast());
                if (!prevArc.IsLast())
                {
                    fst.ReadNextArc(prevArc, fstReader);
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
            fst.ReadNextArc(arc, fstReader);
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
        FST.Arc<T> arc = GetArc(upto);
        // System.out.println("FE: init targetLabel=" + targetLabel);
        // Now scan forward, matching the new suffix of the target
        while (arc != null)
        {
            // System.out.println("  cycle upto=" + upto + " arc.label=" + arc.label + " (" + (char)
            // arc.label + ") targetLabel=" + targetLabel + " isLast?=" + arc.isLast() + " bba=" +
            // arc.bytesPerArc);
            int targetLabel = GetTargetLabel();
            if (arc.BytesPerArc() != 0 && arc.Label() != FST.END_LABEL)
            {
                // Arcs are in an array
                FST.BytesReader @in = fst.GetBytesReader();
                if (arc.NodeFlags() == FST.ARCS_FOR_DIRECT_ADDRESSING)
                {
                    arc = DoSeekFloorArrayDirectAddressing(arc, targetLabel, @in);
                }
                else if (arc.NodeFlags() == FST.ARCS_FOR_BINARY_SEARCH)
                {
                    arc = DoSeekFloorArrayPacked(arc, targetLabel, @in);
                }
                else
                {
                    if (Asserts.Enabled && !(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
                        throw new InvalidOperationException("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
                    arc = DoSeekFloorContinuous(arc, targetLabel, @in);
                }
            }
            else
            {
                arc = DoSeekFloorList(arc, targetLabel);
            }
        }
    }

    private FST.Arc<T> DoSeekFloorContinuous(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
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
            fst.ReadLastArcByContinuous(arc, @in);
            if (Asserts.Enabled && !(arc.Label() < targetLabel))
                throw new InvalidOperationException("arc.Label()<targetLabel");
            if (Asserts.Enabled && !(arc.IsLast()))
                throw new InvalidOperationException("arc.IsLast()");
            PushLast();
            return null;
        }
        else
        {
            // Within label range.
            fst.ReadArcByContinuous(arc, @in, targetIndex);
            if (Asserts.Enabled && !(arc.Label() == targetLabel))
                throw new InvalidOperationException("arc.Label()==targetLabel");
            // found -- copy pasta from below
            output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }
    }

    private FST.Arc<T> DoSeekFloorArrayDirectAddressing(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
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
            fst.ReadLastArcByDirectAddressing(arc, @in);
            if (Asserts.Enabled && !(arc.Label() < targetLabel))
                throw new InvalidOperationException("arc.Label()<targetLabel");
            if (Asserts.Enabled && !(arc.IsLast()))
                throw new InvalidOperationException("arc.IsLast()");
            PushLast();
            return null;
        }
        else
        {
            // Within label range.
            if (FST.Arc<T>.BitTable.IsBitSet(targetIndex, arc, @in))
            {
                fst.ReadArcByDirectAddressing(arc, @in, targetIndex);
                if (Asserts.Enabled && !(arc.Label() == targetLabel))
                    throw new InvalidOperationException("arc.Label()==targetLabel");
                // found -- copy pasta from below
                output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
                if (targetLabel == FST.END_LABEL)
                {
                    return null;
                }

                SetCurrentLabel(arc.Label());
                Incr();
                return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
            }

            // Scan backwards to find a floor arc.
            int floorIndex = FST.Arc<T>.BitTable.PreviousBitSet(targetIndex, arc, @in);
            if (Asserts.Enabled && !(floorIndex != -1))
                throw new InvalidOperationException("floorIndex!=-1");
            fst.ReadArcByDirectAddressing(arc, @in, floorIndex);
            if (Asserts.Enabled && !(arc.Label() < targetLabel))
                throw new InvalidOperationException("arc.Label()<targetLabel");
            if (Asserts.Enabled && !(arc.IsLast() || fst.ReadNextArcLabel(arc, @in) > targetLabel))
                throw new InvalidOperationException("arc.IsLast()||fst.ReadNextArcLabel(arc,@in)>targetLabel");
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

            FST.Arc<T> prevArc = GetArc(upto);
            // System.out.println("  rollback upto=" + upto + " arc.label=" + prevArc.label + "
            // isLast?=" + prevArc.isLast());
            if (!prevArc.IsLast())
            {
                fst.ReadNextArc(prevArc, fstReader);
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
    private FST.Arc<T> BacktrackToFloorArc(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
    {
        while (true)
        {
            // First, walk backwards until we find a node which first arc is before our target label.
            fst.ReadFirstTargetArc(GetArc(upto - 1), arc, fstReader);
            if (arc.Label() < targetLabel)
            {
                // Then on this node, find the arc just before the targetLabel.
                if (!arc.IsLast())
                {
                    if (arc.BytesPerArc() != 0 && arc.Label() != FST.END_LABEL)
                    {
                        if (arc.NodeFlags() == FST.ARCS_FOR_BINARY_SEARCH)
                        {
                            FindNextFloorArcBinarySearch(arc, targetLabel, @in);
                        }
                        else if (arc.NodeFlags() == FST.ARCS_FOR_DIRECT_ADDRESSING)
                        {
                            FindNextFloorArcDirectAddressing(arc, targetLabel, @in);
                        }
                        else
                        {
                            if (Asserts.Enabled && !(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
                                throw new InvalidOperationException("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
                            FindNextFloorArcContinuous(arc, targetLabel, @in);
                        }
                    }
                    else
                    {
                        while (!arc.IsLast() && fst.ReadNextArcLabel(arc, @in) < targetLabel)
                        {
                            fst.ReadNextArc(arc, fstReader);
                        }
                    }
                }

                if (Asserts.Enabled && !(arc.Label() < targetLabel))
                    throw new InvalidOperationException("arc.Label()<targetLabel");
                if (Asserts.Enabled && !(arc.IsLast() || fst.ReadNextArcLabel(arc, @in) >= targetLabel))
                    throw new InvalidOperationException("arc.IsLast()||fst.ReadNextArcLabel(arc,@in)>=targetLabel");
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
    private void FindNextFloorArcDirectAddressing(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
    {
        if (Asserts.Enabled && !(arc.NodeFlags() == FST.ARCS_FOR_DIRECT_ADDRESSING))
            throw new InvalidOperationException("arc.NodeFlags()==FST.ARCS_FOR_DIRECT_ADDRESSING");
        if (Asserts.Enabled && !(arc.Label() != FST.END_LABEL))
            throw new InvalidOperationException("arc.Label()!=FST.END_LABEL");
        if (Asserts.Enabled && !(arc.Label() == arc.FirstLabel()))
            throw new InvalidOperationException("arc.Label()==arc.FirstLabel()");
        if (arc.NumArcs() > 1)
        {
            int targetIndex = targetLabel - arc.FirstLabel();
            if (Asserts.Enabled && !(targetIndex >= 0))
                throw new InvalidOperationException("targetIndex>=0");
            if (targetIndex >= arc.NumArcs())
            {
                // Beyond last arc. Take last arc.
                fst.ReadLastArcByDirectAddressing(arc, @in);
            }
            else
            {
                // Take the preceding arc, even if the target is present.
                int floorIndex = FST.Arc<T>.BitTable.PreviousBitSet(targetIndex, arc, @in);
                if (floorIndex > 0)
                {
                    fst.ReadArcByDirectAddressing(arc, @in, floorIndex);
                }
            }
        }
    }

    /// <summary>
    /// Same as {@link #findNextFloorArcDirectAddressing} for continuous node.
    /// </summary>
    private void FindNextFloorArcContinuous(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
    {
        if (Asserts.Enabled && !(arc.NodeFlags() == FST.ARCS_FOR_CONTINUOUS))
            throw new InvalidOperationException("arc.NodeFlags()==FST.ARCS_FOR_CONTINUOUS");
        if (Asserts.Enabled && !(arc.Label() != FST.END_LABEL))
            throw new InvalidOperationException("arc.Label()!=FST.END_LABEL");
        if (Asserts.Enabled && !(arc.Label() == arc.FirstLabel()))
            throw new InvalidOperationException("arc.Label()==arc.FirstLabel()");
        if (arc.NumArcs() > 1)
        {
            int targetIndex = targetLabel - arc.FirstLabel();
            if (Asserts.Enabled && !(targetIndex >= 0))
                throw new InvalidOperationException("targetIndex>=0");
            if (targetIndex >= arc.NumArcs())
            {
                // Beyond last arc. Take last arc.
                fst.ReadLastArcByContinuous(arc, @in);
            }
            else
            {
                fst.ReadArcByContinuous(arc, @in, targetIndex - 1);
            }
        }
    }

    /// <summary>
    /// Same as {@link #findNextFloorArcDirectAddressing} for binary search node.
    /// </summary>
    private void FindNextFloorArcBinarySearch(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
    {
        if (Asserts.Enabled && !(arc.NodeFlags() == FST.ARCS_FOR_BINARY_SEARCH))
            throw new InvalidOperationException("arc.NodeFlags()==FST.ARCS_FOR_BINARY_SEARCH");
        if (Asserts.Enabled && !(arc.Label() != FST.END_LABEL))
            throw new InvalidOperationException("arc.Label()!=FST.END_LABEL");
        if (Asserts.Enabled && !(arc.ArcIdx() == 0))
            throw new InvalidOperationException("arc.ArcIdx()==0");
        if (arc.NumArcs() > 1)
        {
            int idx = Util.BinarySearch(fst, arc, targetLabel);
            if (Asserts.Enabled && !(idx != -1))
                throw new InvalidOperationException("idx!=-1");
            if (idx > 1)
            {
                fst.ReadArcByIndex(arc, @in, idx - 1);
            }
            else if (idx < -2)
            {
                fst.ReadArcByIndex(arc, @in, -2 - idx);
            }
        }
    }

    private FST.Arc<T> DoSeekFloorArrayPacked(FST.Arc<T> arc, int targetLabel, FST.BytesReader @in)
    {
        // Arcs are fixed array -- use binary search to find the target.
        int idx = Util.BinarySearch(fst, arc, targetLabel);
        if (idx >= 0)
        {
            // Match -- recurse
            // System.out.println("  match!  arcIdx=" + idx);
            fst.ReadArcByIndex(arc, @in, idx);
            if (Asserts.Enabled && !(arc.ArcIdx() == idx))
                throw new InvalidOperationException("arc.ArcIdx()==idx");
            if (Asserts.Enabled && !(arc.Label() == targetLabel))
                throw new InvalidOperationException("arc.label=" + arc.Label() + " vs targetLabel=" + targetLabel + " mid=" + idx);
            output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
        }
        else if (idx == -1)
        {
            // Before first arc.
            return BacktrackToFloorArc(arc, targetLabel, @in);
        }
        else
        {
            // There is a floor arc; idx will be (-1 - (floor + 1)).
            fst.ReadArcByIndex(arc, @in, -2 - idx);
            if (Asserts.Enabled && !(arc.IsLast() || fst.ReadNextArcLabel(arc, @in) > targetLabel))
                throw new InvalidOperationException("arc.IsLast()||fst.ReadNextArcLabel(arc,@in)>targetLabel");
            if (Asserts.Enabled && !(arc.Label() < targetLabel))
                throw new InvalidOperationException("arc.label=" + arc.Label() + " vs targetLabel=" + targetLabel);
            PushLast();
            return null;
        }
    }

    private FST.Arc<T> DoSeekFloorList(FST.Arc<T> arc, int targetLabel)
    {
        if (arc.Label() == targetLabel)
        {
            // Match -- recurse
            output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
            if (targetLabel == FST.END_LABEL)
            {
                return null;
            }

            SetCurrentLabel(arc.Label());
            Incr();
            return fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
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
                fst.ReadFirstTargetArc(GetArc(upto - 1), arc, fstReader);
                if (arc.Label() < targetLabel)
                {
                    // Then, scan forwards to the arc just before
                    // the targetLabel:
                    while (!arc.IsLast() && fst.ReadNextArcLabel(arc, fstReader) < targetLabel)
                    {
                        fst.ReadNextArc(arc, fstReader);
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
            if (fst.ReadNextArcLabel(arc, fstReader) > targetLabel)
            {
                PushLast();
                return null;
            }
            else
            {
                // keep scanning
                return fst.ReadNextArc(arc, fstReader);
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
        FST.Arc<T> arc = GetArc(upto - 1);
        int targetLabel = GetTargetLabel();
        FST.BytesReader fstReader = fst.GetBytesReader();
        while (true)
        {
            // System.out.println("  cycle target=" + (targetLabel == -1 ? "-1" : (char) targetLabel));
            FST.Arc<T> nextArc = fst.FindTargetArc(targetLabel, arc, GetArc(upto), fstReader);
            if (nextArc == null)
            {
                // short circuit
                // upto--;
                // upto = 0;
                fst.ReadFirstTargetArc(arc, GetArc(upto), fstReader);
                // System.out.println("  no match upto=" + upto);
                return false;
            }

            // Match -- recurse:
            output[upto] = fst.outputs.Add(output[upto - 1], nextArc.Output());
            if (targetLabel == FST.END_LABEL)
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
            FST.Arc<T>[] newArcs = new FST.Arc<T>[ArrayUtil.Oversize(1 + upto, RamUsageEstimator.NUM_BYTES_OBJECT_REF)];
            Array.Copy(arcs, 0, newArcs, 0, arcs.Length);
            arcs = newArcs;
        }

        if (output.Length <= upto)
        {
            T[] newOutput = (T[])(new T[ArrayUtil.Oversize(1 + upto, RamUsageEstimator.NUM_BYTES_OBJECT_REF)]);
            Array.Copy(output, 0, newOutput, 0, output.Length);
            output = newOutput;
        }
    }

    // Appends current arc, and then recurses from its target,
    // appending first arc all the way to the final node
    private void PushFirst()
    {
        FST.Arc<T> arc = arcs[upto];
        if (Asserts.Enabled && !(arc != null))
            throw new InvalidOperationException("arc!=null");
        while (true)
        {
            output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
            if (arc.Label() == FST.END_LABEL)
            {
                // Final node
                break;
            }

            // System.out.println("  pushFirst label=" + (char) arc.label + " upto=" + upto + " output=" +
            // FST<T>.outputs.outputToString(output[upto]));
            SetCurrentLabel(arc.Label());
            Incr();
            FST.Arc<T> nextArc = GetArc(upto);
            fst.ReadFirstTargetArc(arc, nextArc, fstReader);
            arc = nextArc;
        }
    }

    // Recurses from current arc, appending last arc all the
    // way to the first final node
    private void PushLast()
    {
        FST.Arc<T> arc = arcs[upto];
        if (Asserts.Enabled && !(arc != null))
            throw new InvalidOperationException("arc!=null");
        while (true)
        {
            SetCurrentLabel(arc.Label());
            output[upto] = fst.outputs.Add(output[upto - 1], arc.Output());
            if (arc.Label() == FST.END_LABEL)
            {
                // Final node
                break;
            }

            Incr();
            arc = fst.ReadLastTargetArc(arc, GetArc(upto), fstReader);
        }
    }

    private FST.Arc<T> GetArc(int idx)
    {
        if (arcs[idx] == null)
        {
            arcs[idx] = new FST.Arc<T>();
        }

        return arcs[idx];
    }
}