using static Lucene.Geo.GeoEncodingUtils;
using Lucene.Geo;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Internal.Hppc;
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
namespace Lucene.Document;
internal class NearestNeighbor
{
    /// <summary>
    /// </summary>
    /// <param name = "distanceSortKey">The closest distance from a point in this cell to the query point,
    ///     computed as a sort key through {@link SloppyMath#haversinSortKey}. Note that this is an
    ///     approximation to the closest distance, and there could be a point in the cell that is
    ///     closer.</param>
    record Cell :  IComparable<Cell>
    {
        public Lucene.Index.PointValues.PointTree index;
        public int readerIndex;
        public byte[] minPacked;
        public byte[] maxPacked;
        public double distanceSortKey;
        public Cell(Lucene.Index.PointValues.PointTree index, int readerIndex, byte[] minPacked, byte[] maxPacked, double distanceSortKey)
        {
            this.index = index;
            this.readerIndex = readerIndex;
            this.distanceSortKey = distanceSortKey;
            this.minPacked = (byte[])minPacked.Clone();
            this.maxPacked = (byte[])maxPacked.Clone();
        }

        public virtual int CompareTo(Cell other)
        {
            return DoubleUtils.Compare(distanceSortKey, other.distanceSortKey);
        }

        public override string ToString()
        {
            double minLat = DecodeLatitude(minPacked, 0);
            double minLon = DecodeLongitude(minPacked, sizeof(int));
            double maxLat = DecodeLatitude(maxPacked, 0);
            double maxLon = DecodeLongitude(maxPacked, sizeof(int));
            return "Cell(readerIndex=" + readerIndex + " " + index.ToString() + " lat=" + JavaText.Format(minLat) + " TO " + JavaText.Format(maxLat) + ", lon=" + JavaText.Format(minLon) + " TO " + JavaText.Format(maxLon) + "; distanceSortKey=" + JavaText.Format(distanceSortKey) + ")";
        }
    }

    private class NearestHitQueue : PriorityQueue<NearestHit>
    {
        internal NearestHitQueue(int maxSize) : base(maxSize, ((a, b) =>
        {
            // Keep the worst hit (highest distance) at the top so it can be evicted when a
            // better hit arrives.
            int cmp = DoubleUtils.Compare(a.distanceSortKey, b.distanceSortKey);
            if (cmp != 0)
            {
                return cmp > 0;
            }

            // tie-break by higher docID (higher docID = worse)
            return a.docID > b.docID;
        }))
        {
        }
    }

    private class NearestVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        public int curDocBase;
        public Bits curLiveDocs;
        internal readonly int topN;
        internal readonly NearestHitQueue hitQueue;
        internal readonly double pointLat;
        internal readonly double pointLon;
        private int setBottomCounter;
        private double minLon = double.NegativeInfinity;
        private double maxLon = double.PositiveInfinity;
        private double minLat = double.NegativeInfinity;
        private double maxLat = double.PositiveInfinity;
        // second set of longitude ranges to check (for cross-dateline case)
        private double minLon2 = double.PositiveInfinity;
        public NearestVisitor(NearestHitQueue hitQueue, int topN, double pointLat, double pointLon)
        {
            this.hitQueue = hitQueue;
            this.topN = topN;
            this.pointLat = pointLat;
            this.pointLon = pointLon;
        }

        public override void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        private void MaybeUpdateBBox()
        {
            if (setBottomCounter < 1024 || (setBottomCounter & 0x3F) == 0x3F)
            {
                NearestHit hit = hitQueue.Top();
                Rectangle box = Rectangle.FromPointDistance(pointLat, pointLon, SloppyMath.HaversinMeters(hit.distanceSortKey));
                // System.out.println("    update bbox to " + box);
                minLat = box.minLat;
                maxLat = box.maxLat;
                if (box.CrossesDateline())
                {
                    // box1
                    minLon = double.NegativeInfinity;
                    maxLon = box.maxLon;
                    // box2
                    minLon2 = box.minLon;
                }
                else
                {
                    minLon = box.minLon;
                    maxLon = box.maxLon;
                    // disable box2
                    minLon2 = double.PositiveInfinity;
                }
            }

            setBottomCounter++;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (curLiveDocs != null && curLiveDocs[docID] == false)
            {
                return;
            }

            double docLatitude = DecodeLatitude(packedValue, 0);
            double docLongitude = DecodeLongitude(packedValue, sizeof(int));
            // test bounding box
            if (docLatitude < minLat || docLatitude > maxLat)
            {
                return;
            }

            if ((docLongitude < minLon || docLongitude > maxLon) && (docLongitude < minLon2))
            {
                return;
            }

            // Use the haversin sort key when comparing hits, as it is faster to compute than the true
            // distance.
            double distanceSortKey = SloppyMath.HaversinSortKey(pointLat, pointLon, docLatitude, docLongitude);
            int fullDocID = curDocBase + docID;
            if (hitQueue.Size() == topN)
            {
                // queue already full
                NearestHit hit = hitQueue.Top();
                // System.out.println("      bottom distanceSortKey=" + hit.distanceSortKey);
                // we don't collect docs in order here, so we must also test the tie-break case ourselves:
                if (distanceSortKey < hit.distanceSortKey || (distanceSortKey == hit.distanceSortKey && fullDocID < hit.docID))
                {
                    hit.docID = fullDocID;
                    hit.distanceSortKey = distanceSortKey;
                    hitQueue.UpdateTop();
                    // System.out.println("      ** keep2, now bottom=" + hit);
                    MaybeUpdateBBox();
                }
            }
            else
            {
                NearestHit hit = new NearestHit();
                hit.docID = fullDocID;
                hit.distanceSortKey = distanceSortKey;
                hitQueue.Add(hit); // System.out.println("      ** keep1, now bottom=" + hit);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            double cellMinLat = DecodeLatitude(minPackedValue, 0);
            double cellMinLon = DecodeLongitude(minPackedValue, sizeof(int));
            double cellMaxLat = DecodeLatitude(maxPackedValue, 0);
            double cellMaxLon = DecodeLongitude(maxPackedValue, sizeof(int));
            if (cellMaxLat < minLat || maxLat < cellMinLat || ((cellMaxLon < minLon || maxLon < cellMinLon) && cellMaxLon < minLon2))
            {
                // this cell is outside our search bbox; don't bother exploring any more
                return Relation.CELL_OUTSIDE_QUERY;
            }

            return Relation.CELL_CROSSES_QUERY;
        }
    }

    /// <summary>
    /// Holds one hit from {@link NearestNeighbor#nearest}
    /// </summary>
    internal class NearestHit
    {
        public int docID;
        /// <summary>
        /// The distance from the hit to the query point, computed as a sort key through {@link
        /// SloppyMath#haversinSortKey}.
        /// </summary>
        public double distanceSortKey;
        public override string ToString()
        {
            return "NearestHit(docID=" + docID + " distanceSortKey=" + JavaText.Format(distanceSortKey) + ")";
        }
    }

    public static NearestHit[] Nearest(double pointLat, double pointLon, IList<PointValues> readers, IList<Bits> liveDocs, IntArrayList docBases, int n)
    {
        // System.out.println("NEAREST: readers=" + readers + " liveDocs=" + liveDocs + " pointLat=" +
        // pointLat + " pointLon=" + pointLon);
        // Holds closest collected points seen so far:
        NearestHitQueue hitQueue = new NearestHitQueue(n);
        // Holds all cells, sorted by closest to the point:
        Special.PriorityQueue<Cell> cellQueue = new Special.PriorityQueue<Cell>();
        NearestVisitor visitor = new NearestVisitor(hitQueue, n, pointLat, pointLon);
        // Add root cell for each reader into the queue:
        for (int i = 0; i < readers.Count; i++)
        {
            PointValues reader = readers[i];
            byte[] minPackedValue = reader.GetMinPackedValue();
            byte[] maxPackedValue = reader.GetMaxPackedValue();
            Lucene.Index.PointValues.PointTree indexTree = reader.GetPointTree();
            cellQueue.Offer(new Cell(indexTree, i, reader.GetMinPackedValue(), reader.GetMaxPackedValue(), ApproxBestDistance(minPackedValue, maxPackedValue, pointLat, pointLon)));
        }

        while (cellQueue.Count() > 0)
        {
            Cell cell = cellQueue.Poll();
            // System.out.println("  visit " + cell);
            if (visitor.Compare(cell.minPacked, cell.maxPacked) == Relation.CELL_OUTSIDE_QUERY)
            {
                continue;
            }

            if (cell.index.MoveToChild() == false)
            {
                // System.out.println("    leaf");
                // Leaf block: visit all points and possibly collect them:
                visitor.curDocBase = docBases[cell.readerIndex];
                visitor.curLiveDocs = liveDocs[cell.readerIndex];
                cell.index.VisitDocValues(visitor); // System.out.println("    now " + hitQueue.size() + " hits");
            }
            else
            {
                // System.out.println("    non-leaf");
                // Non-leaf block: split into two cells and put them back into the queue:
                // we must clone the index so that we can recurse left and right "concurrently":
                Lucene.Index.PointValues.PointTree newIndex = cell.index.Clone();
                cellQueue.Offer(new Cell(newIndex, cell.readerIndex, newIndex.GetMinPackedValue(), newIndex.GetMaxPackedValue(), ApproxBestDistance(newIndex.GetMinPackedValue(), newIndex.GetMaxPackedValue(), pointLat, pointLon)));
                // TODO: we are assuming a binary tree
                if (cell.index.MoveToSibling())
                {
                    cellQueue.Offer(new Cell(cell.index, cell.readerIndex, cell.index.GetMinPackedValue(), cell.index.GetMaxPackedValue(), ApproxBestDistance(cell.index.GetMinPackedValue(), cell.index.GetMaxPackedValue(), pointLat, pointLon)));
                }
            }
        }

        NearestHit[] hits = new NearestHit[hitQueue.Size()];
        int downTo = hitQueue.Size() - 1;
        while (hitQueue.Size() != 0)
        {
            hits[downTo] = hitQueue.Pop();
            downTo--;
        }

        return hits;
    }

    // NOTE: incoming args never cross the dateline, since they are a BKD cell
    private static double ApproxBestDistance(byte[] minPackedValue, byte[] maxPackedValue, double pointLat, double pointLon)
    {
        double minLat = DecodeLatitude(minPackedValue, 0);
        double minLon = DecodeLongitude(minPackedValue, sizeof(int));
        double maxLat = DecodeLatitude(maxPackedValue, 0);
        double maxLon = DecodeLongitude(maxPackedValue, sizeof(int));
        return ApproxBestDistance(minLat, maxLat, minLon, maxLon, pointLat, pointLon);
    }

    // NOTE: incoming args never cross the dateline, since they are a BKD cell
    private static double ApproxBestDistance(double minLat, double maxLat, double minLon, double maxLon, double pointLat, double pointLon)
    {
        if (pointLat >= minLat && pointLat <= maxLat && pointLon >= minLon && pointLon <= maxLon)
        {
            // point is inside the cell!
            return 0.0;
        }

        double d1 = SloppyMath.HaversinSortKey(pointLat, pointLon, minLat, minLon);
        double d2 = SloppyMath.HaversinSortKey(pointLat, pointLon, minLat, maxLon);
        double d3 = SloppyMath.HaversinSortKey(pointLat, pointLon, maxLat, maxLon);
        double d4 = SloppyMath.HaversinSortKey(pointLat, pointLon, maxLat, minLon);
        return Math.Min(Math.Min(d1, d2), Math.Min(d3, d4));
    }
}
