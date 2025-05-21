using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Tests.Search;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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

namespace Org.Apache.Lucene.Search;
[SuppressCodecs("Direct")]
public class TestInetAddressRangeQueries : BaseRangeFieldQueryTestCase
{
    private static readonly string FIELD_NAME = "ipRangeField";
    protected override Range NextRange(int dimensions)
    {
        IPAddress min = NextInetaddress();
        byte[] bMin = InetAddressPoint.Encode(min);
        IPAddress max = NextInetaddress();
        byte[] bMax = InetAddressPoint.Encode(max);
        if (Arrays.CompareUnsigned(bMin, 0, bMin.Length, bMax, 0, bMin.Length) > 0)
        {
            return new IpRange(max, min);
        }

        return new IpRange(min, max);
    }

    /// <summary>
    /// return random IPv4 or IPv6 address
    /// </summary>
    private IPAddress NextInetaddress()
    {
        byte[] b = Random().NextBoolean() ? new byte[4] : new byte[16];
        switch (Random().NextInt(5))
        {
            case 0:
                return InetAddress.GetByAddress(b);
            case 1:
                DummyArrays.Fill(b, (byte)(0xff));
                return InetAddress.GetByAddress(b);
            case 2:
                DummyArrays.Fill(b, (byte)(42));
                return InetAddress.GetByAddress(b);
            default:
                Random().NextBytes(b);
                return InetAddress.GetByAddress(b);
                break;
        }
    }

    public override void TestRandomTiny()
    {
        base.TestRandomTiny();
    }

    public override void TestMultiValued()
    {
        base.TestRandomMedium();
    }

    public override void TestRandomMedium()
    {
        base.TestMultiValued();
    }

    public override void TestRandomBig()
    {
        base.TestRandomBig();
    }

    /// <summary>
    /// return random range
    /// </summary>
    protected override InetAddressRange NewRangeField(Range r)
    {
        return new InetAddressRange(FIELD_NAME, ((IpRange)(r)).minAddress, ((IpRange)(r)).maxAddress);
    }

    /// <summary>
    /// return random intersects query
    /// </summary>
    protected override Query NewIntersectsQuery(Range r)
    {
        return InetAddressRange.NewIntersectsQuery(FIELD_NAME, ((IpRange)(r)).minAddress, ((IpRange)(r)).maxAddress);
    }

    /// <summary>
    /// return random contains query
    /// </summary>
    protected override Query NewContainsQuery(Range r)
    {
        return InetAddressRange.NewContainsQuery(FIELD_NAME, ((IpRange)(r)).minAddress, ((IpRange)(r)).maxAddress);
    }

    /// <summary>
    /// return random within query
    /// </summary>
    protected override Query NewWithinQuery(Range r)
    {
        return InetAddressRange.NewWithinQuery(FIELD_NAME, ((IpRange)(r)).minAddress, ((IpRange)(r)).maxAddress);
    }

    /// <summary>
    /// return random crosses query
    /// </summary>
    protected override Query NewCrossesQuery(Range r)
    {
        return InetAddressRange.NewCrossesQuery(FIELD_NAME, ((IpRange)(r)).minAddress, ((IpRange)(r)).maxAddress);
    }

    /// <summary>
    /// encapsulated IpRange for test validation
    /// </summary>
    private class IpRange : Range
    {
        internal IPAddress minAddress;
        internal IPAddress maxAddress;
        internal byte[] min;
        internal byte[] max;
        internal IpRange(IPAddress min, IPAddress max)
        {
            this.minAddress = min;
            this.maxAddress = max;
            this.min = InetAddressPoint.Encode(min);
            this.max = InetAddressPoint.Encode(max);
        }

        protected override int NumDimensions()
        {
            return 1;
        }

        protected override IPAddress GetMin(int dim)
        {
            return minAddress;
        }

        protected override void SetMin(int dim, object val)
        {
            IPAddress v = (IPAddress)(val);
            byte[] e = InetAddressPoint.Encode(v);
            if (Arrays.CompareUnsigned(min, 0, e.Length, e, 0, e.Length) < 0)
            {
                max = e;
                maxAddress = v;
            }
            else
            {
                min = e;
                minAddress = v;
            }
        }

        protected override IPAddress GetMax(int dim)
        {
            return maxAddress;
        }

        protected override void SetMax(int dim, object val)
        {
            IPAddress v = (IPAddress)(val);
            byte[] e = InetAddressPoint.Encode(v);
            if (Arrays.CompareUnsigned(max, 0, e.Length, e, 0, e.Length) > 0)
            {
                min = e;
                minAddress = v;
            }
            else
            {
                max = e;
                maxAddress = v;
            }
        }

        protected override bool IsEqual(Range o)
        {
            IpRange other = (IpRange)(o);
            return DummyArrays.Equals(min, other.min) && DummyArrays.Equals(max, other.max);
        }

        protected override bool IsDisjoint(Range o)
        {
            IpRange other = (IpRange)(o);
            return DummyArrays.CompareUnsigned(min, 0, min.Length, other.max, 0, min.Length) > 0 || DummyArrays.CompareUnsigned(max, 0, max.Length, other.min, 0, max.Length) < 0;
        }

        protected override bool IsWithin(Range o)
        {
            IpRange other = (IpRange)(o);
            return DummyArrays.CompareUnsigned(min, 0, min.Length, other.min, 0, min.Length) >= 0 && DummyArrays.CompareUnsigned(max, 0, max.Length, other.max, 0, max.Length) <= 0;
        }

        protected override bool Contains(Range o)
        {
            IpRange other = (IpRange)(o);
            return DummyArrays.CompareUnsigned(min, 0, min.Length, other.min, 0, min.Length) <= 0 && DummyArrays.CompareUnsigned(max, 0, max.Length, other.max, 0, max.Length) >= 0;
        }

        public override string ToString()
        {
            StringBuilder b = new StringBuilder();
            b.Append("Box(");
            b.Append(minAddress.GetHostAddress());
            b.Append(" TO ");
            b.Append(maxAddress.GetHostAddress());
            b.Append(")");
            return b.ToString();
        }
    }
}