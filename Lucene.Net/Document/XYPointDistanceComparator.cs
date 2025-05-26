using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
internal class XYPointDistanceComparator : FieldComparator<double>, LeafFieldComparator
{
    internal readonly string field;
    internal readonly double x;
    internal readonly double y;
    // distances needs to be calculated with square root to
    // avoid numerical issues (square distances are different but
    // actual distances are equal)
    internal readonly double[] values;
    internal double bottom;
    internal double topValue;
    internal SortedNumericDocValues currentDocs;
    // current bounding box(es) for the bottom distance on the PQ.
    // these are pre-encoded with XYPoint's encoding and
    // used to exclude uncompetitive hits faster.
    internal int minX = int.MinValue;
    internal int maxX = int.MaxValue;
    internal int minY = int.MinValue;
    internal int maxY = int.MaxValue;
    // the number of times setBottom has been called (adversary protection)
    internal int setBottomCounter = 0;
    private long[] currentValues = new long[4];
    private int valuesDocID = -1;
    public XYPointDistanceComparator(string field, float x, float y, int numHits)
    {
        this.field = field;
        this.x = x;
        this.y = y;
        this.values = new double[numHits];
    }

    public virtual void SetScorer(Scorable scorer)
    {
    }

    public override int Compare(int slot1, int slot2)
    {
        return Double.Compare(values[slot1], values[slot2]);
    }

    public virtual void SetBottom(int slot)
    {
        bottom = values[slot];
        // make bounding box(es) to exclude non-competitive hits, but start
        // sampling if we get called way too much: don't make gobs of bounding
        // boxes if comparator hits a worst case order (e.g. backwards distance order)
        if (bottom < float.MaxValue && (setBottomCounter < 1024 || (setBottomCounter & 0x3F) == 0x3F))
        {
            XYRectangle rectangle = XYRectangle.FromPointDistance((float)(x), (float)(y), (float)(bottom));
            // pre-encode our box to our integer encoding, so we don't have to decode
            // to double values for uncompetitive hits. This has some cost!
            this.minX = XYEncodingUtils.Encode(rectangle.minX);
            this.maxX = XYEncodingUtils.Encode(rectangle.maxX);
            this.minY = XYEncodingUtils.Encode(rectangle.minY);
            this.maxY = XYEncodingUtils.Encode(rectangle.maxY);
        }

        setBottomCounter++;
    }

    public override void SetTopValue(double value)
    {
        topValue = value.DoubleValue();
    }

    private void SetValues()
    {
        if (valuesDocID != currentDocs.DocID())
        {
            if (!(valuesDocID < currentDocs.DocID()))
                Debug.Fail(" valuesDocID=" + valuesDocID + " vs " + currentDocs.DocID());
            valuesDocID = currentDocs.DocID();
            int count = currentDocs.DocValueCount();
            if (count > currentValues.Length)
            {
                currentValues = new long[ArrayUtil.Oversize(count, sizeof(long))];
            }

            for (int i = 0; i < count; i++)
            {
                currentValues[i] = currentDocs.NextValue();
            }
        }
    }

    public virtual int CompareBottom(int doc)
    {
        if (doc > currentDocs.DocID())
        {
            currentDocs.Advance(doc);
        }

        if (doc < currentDocs.DocID())
        {
            return Double.Compare(bottom, Double.POSITIVE_INFINITY);
        }

        SetValues();
        int numValues = currentDocs.DocValueCount();
        int cmp = -1;
        for (int i = 0; i < numValues; i++)
        {
            long encoded = currentValues[i];
            // test bounding box
            int xBits = (int)((encoded >> 32));
            if (xBits < minX || xBits > maxX)
            {
                continue;
            }

            int yBits = (int)((encoded & 0xFFFFFFFF));
            if (yBits < minY || yBits > maxY)
            {
                continue;
            }

            // only compute actual distance if its inside "competitive bounding box"
            double docX = XYEncodingUtils.Decode(xBits);
            double docY = XYEncodingUtils.Decode(yBits);
            double diffX = x - docX;
            double diffY = y - docY;
            double distance = Math.Sqrt(diffX * diffX + diffY * diffY);
            cmp = Math.Max(cmp, Double.Compare(bottom, distance));
            // once we compete in the PQ, no need to continue.
            if (cmp > 0)
            {
                return cmp;
            }
        }

        return cmp;
    }

    public virtual void Copy(int slot, int doc)
    {
        values[slot] = SortKey(doc);
    }

    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        LeafReader reader = context.Reader();
        FieldInfo info = reader.GetFieldInfos().FieldInfo(field);
        if (info != null)
        {
            XYDocValuesField.CheckCompatible(info);
        }

        currentDocs = DocValues.GetSortedNumeric(reader, field);
        valuesDocID = -1;
        return this;
    }

    public override double Value(int slot)
    {
        return values[slot];
    }

    public virtual int CompareTop(int doc)
    {
        return Double.Compare(topValue, SortKey(doc));
    }

    internal virtual double SortKey(int doc)
    {
        if (doc > currentDocs.DocID())
        {
            currentDocs.Advance(doc);
        }

        double minValue = Double.POSITIVE_INFINITY;
        if (doc == currentDocs.DocID())
        {
            SetValues();
            int numValues = currentDocs.DocValueCount();
            for (int i = 0; i < numValues; i++)
            {
                long encoded = currentValues[i];
                double docX = XYEncodingUtils.Decode((int)((encoded >> 32)));
                double docY = XYEncodingUtils.Decode((int)((encoded & 0xFFFFFFFF)));
                double diffX = x - docX;
                double diffY = y - docY;
                double distance = Math.Sqrt(diffX * diffX + diffY * diffY);
                minValue = Math.Min(minValue, distance);
            }
        }

        return minValue;
    }
}