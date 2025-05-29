using static Org.Apache.Lucene.Geo.GeoEncodingUtils;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Internal.Hppc;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Document;
internal class NearestNeighbor
{
    /// <summary>
    /// </summary>
    /// <param name = "distanceSortKey">The closest distance from a point in this cell to the query point,
    ///     computed as a sort key through {@link SloppyMath#haversinSortKey}. Note that this is an
    ///     approximation to the closest distance, and there could be a point in the cell that is
    ///     closer.</param>
    record Cell(Org.Apache.Lucene.Index.PointValues.PointTree index, int readerIndex, byte[] minPacked, byte[] maxPacked, double distanceSortKey) : IComparable<Cell>
    {
        Cell()
        {
            minPacked = minPacked.Clone();
            maxPacked = maxPacked.Clone();
        }

        public virtual int CompareTo(Cell other)
        {
            return Double.Compare(distanceSortKey, other.distanceSortKey);
        }

        public override string ToString()
        {
            double minLat = DecodeLatitude(minPacked, 0);
            double minLon = DecodeLongitude(minPacked, sizeof(int));
            double maxLat = DecodeLatitude(maxPacked, 0);
            double maxLon = DecodeLongitude(maxPacked, sizeof(int));
            return "Cell(readerIndex=" + readerIndex + " " + index.ToString() + " lat=" + minLat + " TO " + maxLat + ", lon=" + minLon + " TO " + maxLon + "; distanceSortKey=" + distanceSortKey + ")";
        }
    }

    private class NearestVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public int curDocBase;
        public Bits curLiveDocs;
        internal readonly int topN;
        internal readonly PriorityQueue<NearestHit> hitQueue;
        internal readonly double pointLat;
        internal readonly double pointLon;
        private int setBottomCounter;
        private double minLon = Double.NEGATIVE_INFINITY;
        private double maxLon = Double.POSITIVE_INFINITY;
        private double minLat = Double.NEGATIVE_INFINITY;
        private double maxLat = Double.POSITIVE_INFINITY;
        // second set of longitude ranges to check (for cross-dateline case)
        private double minLon2 = Double.POSITIVE_INFINITY;
        public NearestVisitor(PriorityQueue<NearestHit> hitQueue, int topN, double pointLat, double pointLon)
        {
            this.hitQueue = hitQueue;
            this.topN = topN;
            this.pointLat = pointLat;
            this.pointLon = pointLon;
        }

        public virtual void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        private void MaybeUpdateBBox()
        {
            if (setBottomCounter < 1024 || (setBottomCounter & 0x3F) == 0x3F)
            {
                NearestHit hit = hitQueue.Peek();
                Rectangle box = Rectangle.FromPointDistance(pointLat, pointLon, SloppyMath.HaversinMeters(hit.distanceSortKey));
                // System.out.println("    update bbox to " + box);
                minLat = box.minLat;
                maxLat = box.maxLat;
                if (box.CrossesDateline())
                {
                    // box1
                    minLon = Double.NEGATIVE_INFINITY;
                    maxLon = box.maxLon;
                    // box2
                    minLon2 = box.minLon;
                }
                else
                {
                    minLon = box.minLon;
                    maxLon = box.maxLon;
                    // disable box2
                    minLon2 = Double.POSITIVE_INFINITY;
                }
            }

            setBottomCounter++;
        }

        public virtual void Visit(int docID, byte[] packedValue)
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
            if (hitQueue.Count() == topN)
            {
                // queue already full
                NearestHit hit = hitQueue.Peek();
                // System.out.println("      bottom distanceSortKey=" + hit.distanceSortKey);
                // we don't collect docs in order here, so we must also test the tie-break case ourselves:
                if (distanceSortKey < hit.distanceSortKey || (distanceSortKey == hit.distanceSortKey && fullDocID < hit.docID))
                {
                    hitQueue.Poll();
                    hit.docID = fullDocID;
                    hit.distanceSortKey = distanceSortKey;
                    hitQueue.Offer(hit);
                    // System.out.println("      ** keep2, now bottom=" + hit);
                    MaybeUpdateBBox();
                }
            }
            else
            {
                NearestHit hit = new NearestHit();
                hit.docID = fullDocID;
                hit.distanceSortKey = distanceSortKey;
                hitQueue.Offer(hit); // System.out.println("      ** keep1, now bottom=" + hit);
            }
        }

        public virtual Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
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
            return "NearestHit(docID=" + docID + " distanceSortKey=" + distanceSortKey + ")";
        }
    }

    public static NearestHit[] Nearest(double pointLat, double pointLon, IList<PointValues> readers, IList<Bits> liveDocs, IntArrayList docBases, int n)
    {
        // System.out.println("NEAREST: readers=" + readers + " liveDocs=" + liveDocs + " pointLat=" +
        // pointLat + " pointLon=" + pointLon);
        // Holds closest collected points seen so far:
        // TODO: if we used lucene's PQ we could just updateTop instead of poll/offer:
        PriorityQueue<NearestHit> hitQueue = new PriorityQueue(n, ((a, b) =>
        {
            // sort by opposite distanceSortKey natural order
            int cmp = Double.Compare(a.distanceSortKey, b.distanceSortKey);
            if (cmp != 0)
            {
                return -cmp;
            }

            // tie-break by higher docID:
            return b.docID - a.docID;
        }));
        // Holds all cells, sorted by closest to the point:
        PriorityQueue<Cell> cellQueue = new PriorityQueue();
        NearestVisitor visitor = new NearestVisitor(hitQueue, n, pointLat, pointLon);
        // Add root cell for each reader into the queue:
        for (int i = 0; i < readers.Count; i++)
        {
            PointValues reader = readers[i];
            byte[] minPackedValue = reader.GetMinPackedValue();
            byte[] maxPackedValue = reader.GetMaxPackedValue();
            Org.Apache.Lucene.Index.PointValues.PointTree indexTree = reader.GetPointTree();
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
                Org.Apache.Lucene.Index.PointValues.PointTree newIndex = cell.index.Clone();
                cellQueue.Offer(new Cell(newIndex, cell.readerIndex, newIndex.GetMinPackedValue(), newIndex.GetMaxPackedValue(), ApproxBestDistance(newIndex.GetMinPackedValue(), newIndex.GetMaxPackedValue(), pointLat, pointLon)));
                // TODO: we are assuming a binary tree
                if (cell.index.MoveToSibling())
                {
                    cellQueue.Offer(new Cell(cell.index, cell.readerIndex, cell.index.GetMinPackedValue(), cell.index.GetMaxPackedValue(), ApproxBestDistance(cell.index.GetMinPackedValue(), cell.index.GetMaxPackedValue(), pointLat, pointLon)));
                }
            }
        }

        NearestHit[] hits = new NearestHit[hitQueue.Count()];
        int downTo = hitQueue.Count() - 1;
        while (hitQueue.Count() != 0)
        {
            hits[downTo] = hitQueue.Poll();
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
