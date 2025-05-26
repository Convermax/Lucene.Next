using static Org.Apache.Lucene.Geo.GeoEncodingUtils;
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
internal class LatLonPointDistanceComparator : FieldComparator<double>, LeafFieldComparator
{
    internal readonly string field;
    internal readonly double latitude;
    internal readonly double longitude;
    internal readonly double[] values;
    internal double bottom;
    internal double topValue;
    internal SortedNumericDocValues currentDocs;
    // current bounding box(es) for the bottom distance on the PQ.
    // these are pre-encoded with LatLonPoint's encoding and
    // used to exclude uncompetitive hits faster.
    internal int minLon = int.MinValue;
    internal int maxLon = int.MaxValue;
    internal int minLat = int.MinValue;
    internal int maxLat = int.MaxValue;
    // second set of longitude ranges to check (for cross-dateline case)
    internal int minLon2 = int.MaxValue;
    // the number of times setBottom has been called (adversary protection)
    internal int setBottomCounter = 0;
    private long[] currentValues = new long[4];
    private int valuesDocID = -1;
    public LatLonPointDistanceComparator(string field, double latitude, double longitude, int numHits)
    {
        this.field = field;
        this.latitude = latitude;
        this.longitude = longitude;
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
        if (setBottomCounter < 1024 || (setBottomCounter & 0x3F) == 0x3F)
        {
            Rectangle box = Rectangle.FromPointDistance(latitude, longitude, Haversin2(bottom));
            // pre-encode our box to our integer encoding, so we don't have to decode
            // to double values for uncompetitive hits. This has some cost!
            minLat = EncodeLatitude(box.minLat);
            maxLat = EncodeLatitude(box.maxLat);
            if (box.CrossesDateline())
            {
                // box1
                minLon = int.MinValue;
                maxLon = EncodeLongitude(box.maxLon);
                // box2
                minLon2 = EncodeLongitude(box.minLon);
            }
            else
            {
                minLon = EncodeLongitude(box.minLon);
                maxLon = EncodeLongitude(box.maxLon);
                // disable box2
                minLon2 = int.MaxValue;
            }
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
            int latitudeBits = (int)((encoded >> 32));
            if (latitudeBits < minLat || latitudeBits > maxLat)
            {
                continue;
            }

            int longitudeBits = (int)((encoded & 0xFFFFFFFF));
            if ((longitudeBits < minLon || longitudeBits > maxLon) && (longitudeBits < minLon2))
            {
                continue;
            }

            // only compute actual distance if its inside "competitive bounding box"
            double docLatitude = DecodeLatitude(latitudeBits);
            double docLongitude = DecodeLongitude(longitudeBits);
            cmp = Math.Max(cmp, Double.Compare(bottom, SloppyMath.HaversinSortKey(latitude, longitude, docLatitude, docLongitude)));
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
            LatLonDocValuesField.CheckCompatible(info);
        }

        currentDocs = DocValues.GetSortedNumeric(reader, field);
        valuesDocID = -1;
        return this;
    }

    public override double Value(int slot)
    {
        return Double.ValueOf(Haversin2(values[slot]));
    }

    public virtual int CompareTop(int doc)
    {
        return Double.Compare(topValue, Haversin2(SortKey(doc)));
    }

    // TODO: optimize for single-valued case?
    // TODO: do all kinds of other optimizations!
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
                double docLatitude = DecodeLatitude((int)((encoded >> 32)));
                double docLongitude = DecodeLongitude((int)((encoded & 0xFFFFFFFF)));
                minValue = Math.Min(minValue, SloppyMath.HaversinSortKey(latitude, longitude, docLatitude, docLongitude));
            }
        }

        return minValue;
    }

    // second half of the haversin calculation, used to convert results from haversin1 (used
    // internally
    // for sorting) for display purposes.
    internal static double Haversin2(double partial)
    {
        if (Double.IsInfinite(partial))
        {
            return partial;
        }

        return SloppyMath.HaversinMeters(partial);
    }
}