using static Lucene.Geo.GeoEncodingUtils;
using static Lucene.Geo.GeoUtils;
using Lucene.Tests.Util;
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

namespace Lucene.Geo;
public class TestGeoEncodingUtils : LuceneTestCase
{
    /// <summary>
    /// step through some integers, ensuring they decode to their expected double values. double values
    /// start at -90 and increase by LATITUDE_DECODE for each integer. check edge cases within the
    /// double range and random doubles within the range too.
    /// </summary>
    public virtual void TestLatitudeQuantization()
    {
        double LATITUDE_DECODE = 180.0D / (0x1L << 32);
        Random random = NonAssertingRandom(Random());
        for (int i = 0; i < RandomizedTest.RandomIntBetween(1000, 10000); i++)
        {
            int encoded = random.NextInt();
            double min = MIN_LAT_INCL + (encoded - (long)(int.MinValue)) * LATITUDE_DECODE;
            double decoded = DecodeLatitude(encoded);
            // should exactly equal expected value
            AssertEquals(min, decoded, 0.0D);
            // should round-trip
            AssertEquals(encoded, EncodeLatitude(decoded));
            AssertEquals(encoded, EncodeLatitudeCeil(decoded));
            // test within the range
            if (encoded != int.MaxValue)
            {
                // this is the next representable value
                // all double values between [min .. max) should encode to the current integer
                // all double values between (min .. max] should encodeCeil to the next integer.
                double max = min + LATITUDE_DECODE;
                AssertEquals(max, DecodeLatitude(encoded + 1), 0.0D);
                AssertEquals(encoded + 1, EncodeLatitude(max));
                AssertEquals(encoded + 1, EncodeLatitudeCeil(max));
                // first and last doubles in range that will be quantized
                double minEdge = MathUtils.NextUp(min);
                double maxEdge = MathUtils.NextDown(max);
                AssertEquals(encoded, EncodeLatitude(minEdge));
                AssertEquals(encoded + 1, EncodeLatitudeCeil(minEdge));
                AssertEquals(encoded, EncodeLatitude(maxEdge));
                AssertEquals(encoded + 1, EncodeLatitudeCeil(maxEdge));
                // check random values within the double range
                long minBits = NumericUtils.DoubleToSortableLong(minEdge);
                long maxBits = NumericUtils.DoubleToSortableLong(maxEdge);
                for (int j = 0; j < 100; j++)
                {
                    double value = NumericUtils.SortableLongToDouble(TestUtil.NextLong(random, minBits, maxBits));
                    // round down
                    AssertEquals(encoded, EncodeLatitude(value));
                    // round up
                    AssertEquals(encoded + 1, EncodeLatitudeCeil(value));
                }
            }
        }
    }

    /// <summary>
    /// step through some integers, ensuring they decode to their expected double values. double values
    /// start at -180 and increase by LONGITUDE_DECODE for each integer. check edge cases within the
    /// double range and a random doubles within the range too.
    /// </summary>
    public virtual void TestLongitudeQuantization()
    {
        double LONGITUDE_DECODE = 360.0D / (0x1L << 32);
        Random random = NonAssertingRandom(Random());
        for (int i = 0; i < RandomizedTest.RandomIntBetween(1000, 10000); i++)
        {
            int encoded = random.NextInt();
            double min = MIN_LON_INCL + (encoded - (long)(int.MinValue)) * LONGITUDE_DECODE;
            double decoded = DecodeLongitude(encoded);
            // should exactly equal expected value
            AssertEquals(min, decoded, 0.0D);
            // should round-trip
            AssertEquals(encoded, EncodeLongitude(decoded));
            AssertEquals(encoded, EncodeLongitudeCeil(decoded));
            // test within the range
            if (encoded != int.MaxValue)
            {
                // this is the next representable value
                // all double values between [min .. max) should encode to the current integer
                // all double values between (min .. max] should encodeCeil to the next integer.
                double max = min + LONGITUDE_DECODE;
                AssertEquals(max, DecodeLongitude(encoded + 1), 0.0D);
                AssertEquals(encoded + 1, EncodeLongitude(max));
                AssertEquals(encoded + 1, EncodeLongitudeCeil(max));
                // first and last doubles in range that will be quantized
                double minEdge = MathUtils.NextUp(min);
                double maxEdge = MathUtils.NextDown(max);
                AssertEquals(encoded, EncodeLongitude(minEdge));
                AssertEquals(encoded + 1, EncodeLongitudeCeil(minEdge));
                AssertEquals(encoded, EncodeLongitude(maxEdge));
                AssertEquals(encoded + 1, EncodeLongitudeCeil(maxEdge));
                // check random values within the double range
                long minBits = NumericUtils.DoubleToSortableLong(minEdge);
                long maxBits = NumericUtils.DoubleToSortableLong(maxEdge);
                for (int j = 0; j < 100; j++)
                {
                    double value = NumericUtils.SortableLongToDouble(TestUtil.NextLong(random, minBits, maxBits));
                    // round down
                    AssertEquals(encoded, EncodeLongitude(value));
                    // round up
                    AssertEquals(encoded + 1, EncodeLongitudeCeil(value));
                }
            }
        }
    }

    // check edge/interesting cases explicitly
    public virtual void TestEncodeEdgeCases()
    {
        AssertEquals(int.MinValue, EncodeLatitude(MIN_LAT_INCL));
        AssertEquals(int.MinValue, EncodeLatitudeCeil(MIN_LAT_INCL));
        AssertEquals(int.MaxValue, EncodeLatitude(MAX_LAT_INCL));
        AssertEquals(int.MaxValue, EncodeLatitudeCeil(MAX_LAT_INCL));
        AssertEquals(int.MinValue, EncodeLongitude(MIN_LON_INCL));
        AssertEquals(int.MinValue, EncodeLongitudeCeil(MIN_LON_INCL));
        AssertEquals(int.MaxValue, EncodeLongitude(MAX_LON_INCL));
        AssertEquals(int.MaxValue, EncodeLongitudeCeil(MAX_LON_INCL));
    }
}