using Lucene.Geo;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;
using static Lucene.Geo.GeoEncodingUtils;
using static Lucene.Index.PointValues;

namespace Lucene.Documents;

/// <summary>
/// KNN search on top of 2D lat/lon indexed points.
/// </summary>
internal class NearestNeighbor
{
    record Cell : IComparable<Cell>
    {
        public PointValues.IPointTree Index;
        public int ReaderIndex;
        public byte[] MinPacked;
        public byte[] MaxPacked;
        public double DistanceSortKey;
        /// <param name="distanceSortKey">The closest distance from a point in this cell to the query point,
        ///     computed as a sort key through <c>SloppyMath.HaversinSortKey</c>. Note that this is an
        ///     approximation to the closest distance, and there could be a point in the cell that is
        ///     closer.</param>
        public Cell(PointValues.IPointTree index, int readerIndex, byte[] minPacked, byte[] maxPacked, double distanceSortKey)
        {
            this.Index = index;
            this.ReaderIndex = readerIndex;
            this.DistanceSortKey = distanceSortKey;
            this.MinPacked = (byte[])minPacked.Clone();
            this.MaxPacked = (byte[])maxPacked.Clone();
        }

        public virtual int CompareTo(Cell other)
        {
            return DoubleUtils.Compare(DistanceSortKey, other.DistanceSortKey);
        }

        public override string ToString()
        {
            double minLat = DecodeLatitude(MinPacked, 0);
            double minLon = DecodeLongitude(MinPacked, sizeof(int));
            double maxLat = DecodeLatitude(MaxPacked, 0);
            double maxLon = DecodeLongitude(MaxPacked, sizeof(int));
            return "Cell(readerIndex=" + ReaderIndex + " " + Index.ToString() + " lat=" + JavaText.Format(minLat) + " TO " + JavaText.Format(maxLat) + ", lon=" + JavaText.Format(minLon) + " TO " + JavaText.Format(maxLon) + "; distanceSortKey=" + JavaText.Format(DistanceSortKey) + ")";
        }
    }

    private class NearestHitQueue : PriorityQueue<NearestHit>
    {
        internal NearestHitQueue(int maxSize) : base(maxSize, (a, b) =>
        {
            // Keep the worst hit (highest distance) at the top so it can be evicted when a
            // better hit arrives.
            int cmp = DoubleUtils.Compare(a.DistanceSortKey, b.DistanceSortKey);
            if (cmp != 0)
            {
                return cmp > 0;
            }

            // tie-break by higher docID (higher docID = worse)
            return a.DocID > b.DocID;
        })
        {
        }
    }

    private class NearestVisitor : PointValues.IntersectVisitor
    {
        public int CurDocBase;
        public IBits CurLiveDocs;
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
                NearestHit hit = hitQueue.Top;
                Rectangle box = Rectangle.FromPointDistance(pointLat, pointLon, SloppyMath.HaversinMeters(hit.DistanceSortKey));
                // System.out.println("    update bbox to " + box);
                minLat = box.MinLat;
                maxLat = box.MaxLat;
                if (box.CrossesDateline)
                {
                    // box1
                    minLon = double.NegativeInfinity;
                    maxLon = box.MaxLon;
                    // box2
                    minLon2 = box.MinLon;
                }
                else
                {
                    minLon = box.MinLon;
                    maxLon = box.MaxLon;
                    // disable box2
                    minLon2 = double.PositiveInfinity;
                }
            }

            setBottomCounter++;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (CurLiveDocs != null && CurLiveDocs[docID] == false)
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
            int fullDocID = CurDocBase + docID;
            if (hitQueue.Count == topN)
            {
                // queue already full
                NearestHit hit = hitQueue.Top;
                // System.out.println("      bottom distanceSortKey=" + hit.distanceSortKey);
                // we don't collect docs in order here, so we must also test the tie-break case ourselves:
                if (distanceSortKey < hit.DistanceSortKey || (distanceSortKey == hit.DistanceSortKey && fullDocID < hit.DocID))
                {
                    hit.DocID = fullDocID;
                    hit.DistanceSortKey = distanceSortKey;
                    hitQueue.UpdateTop();
                    // System.out.println("      ** keep2, now bottom=" + hit);
                    MaybeUpdateBBox();
                }
            }
            else
            {
                NearestHit hit = new NearestHit();
                hit.DocID = fullDocID;
                hit.DistanceSortKey = distanceSortKey;
                hitQueue.Add(hit); // System.out.println("      ** keep1, now bottom=" + hit);
            }
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            double cellMinLat = DecodeLatitude(minPackedValue, 0);
            double cellMinLon = DecodeLongitude(minPackedValue, sizeof(int));
            double cellMaxLat = DecodeLatitude(maxPackedValue, 0);
            double cellMaxLon = DecodeLongitude(maxPackedValue, sizeof(int));
            if (cellMaxLat < minLat || maxLat < cellMinLat || ((cellMaxLon < minLon || maxLon < cellMinLon) && cellMaxLon < minLon2))
            {
                // this cell is outside our search bbox; don't bother exploring any more
                return Relation.CellOutsideQuery;
            }

            return Relation.CellCrossesQuery;
        }
    }

    /// <summary>
    /// Holds one hit from <see cref="NearestNeighbor.Nearest"/>
    /// </summary>
    internal class NearestHit
    {
        public int DocID;
        /// <summary>
        /// The distance from the hit to the query point, computed as a sort key through <c>SloppyMath.HaversinSortKey</c>.
        /// </summary>
        public double DistanceSortKey;
        public override string ToString()
        {
            return "NearestHit(docID=" + DocID + " distanceSortKey=" + JavaText.Format(DistanceSortKey) + ")";
        }
    }

    public static NearestHit[] Nearest(double pointLat, double pointLon, IList<PointValues> readers, IList<IBits> liveDocs, IntArrayList docBases, int n)
    {
        // System.out.println("NEAREST: readers=" + readers + " liveDocs=" + liveDocs + " pointLat=" +
        // pointLat + " pointLon=" + pointLon);
        // Holds closest collected points seen so far:
        NearestHitQueue hitQueue = new NearestHitQueue(n);
        // Holds all cells, sorted by closest to the point:
        JavaPriorityQueue<Cell> cellQueue = new JavaPriorityQueue<Cell>();
        NearestVisitor visitor = new NearestVisitor(hitQueue, n, pointLat, pointLon);
        // Add root cell for each reader into the queue:
        for (int i = 0; i < readers.Count; i++)
        {
            PointValues reader = readers[i];
            byte[] minPackedValue = reader.MinPackedValue;
            byte[] maxPackedValue = reader.MaxPackedValue;
            PointValues.IPointTree indexTree = reader.GetPointTree();
            cellQueue.Offer(new Cell(indexTree, i, reader.MinPackedValue, reader.MaxPackedValue, ApproxBestDistance(minPackedValue, maxPackedValue, pointLat, pointLon)));
        }

        while (cellQueue.Count > 0)
        {
            Cell cell = cellQueue.Poll();
            // System.out.println("  visit " + cell);
            if (visitor.Compare(cell.MinPacked, cell.MaxPacked) == Relation.CellOutsideQuery)
            {
                continue;
            }

            if (cell.Index.MoveToChild() == false)
            {
                // System.out.println("    leaf");
                // Leaf block: visit all points and possibly collect them:
                visitor.CurDocBase = docBases[cell.ReaderIndex];
                visitor.CurLiveDocs = liveDocs[cell.ReaderIndex];
                cell.Index.VisitDocValues(visitor); // System.out.println("    now " + hitQueue.size() + " hits");
            }
            else
            {
                // System.out.println("    non-leaf");
                // Non-leaf block: split into two cells and put them back into the queue:
                // we must clone the index so that we can recurse left and right "concurrently":
                PointValues.IPointTree newIndex = cell.Index.Clone();
                cellQueue.Offer(new Cell(newIndex, cell.ReaderIndex, newIndex.MinPackedValue, newIndex.MaxPackedValue, ApproxBestDistance(newIndex.MinPackedValue, newIndex.MaxPackedValue, pointLat, pointLon)));
                // TODO: we are assuming a binary tree
                if (cell.Index.MoveToSibling())
                {
                    cellQueue.Offer(new Cell(cell.Index, cell.ReaderIndex, cell.Index.MinPackedValue, cell.Index.MaxPackedValue, ApproxBestDistance(cell.Index.MinPackedValue, cell.Index.MaxPackedValue, pointLat, pointLon)));
                }
            }
        }

        NearestHit[] hits = new NearestHit[hitQueue.Count];
        int downTo = hitQueue.Count - 1;
        while (hitQueue.Count != 0)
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
