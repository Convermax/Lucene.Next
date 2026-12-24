using System.Net;
using System.Text;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An indexed 128-bit <c>InetAddress</c> field.
/// </para>
/// <para>
/// Finding all documents within a range at search time is efficient. Multiple values for the same
/// field in one document is allowed.
/// </para>
/// <para>
/// This field defines static factory methods for creating common queries:
/// </para>
/// <list type="bullet">
/// <item><description><c>NewExactQuery(string, InetAddress)</c> for matching an exact network address.</description></item>
/// <item><description><c>NewPrefixQuery(string, InetAddress, int)</c> for matching a network based on CIDR
///       prefix.</description></item>
/// <item><description><c>NewRangeQuery(string, InetAddress, InetAddress)</c> for matching arbitrary network
///       address ranges.</description></item>
/// <item><description><c>NewSetQuery(string, InetAddress[])</c> for matching a set of network addresses.</description></item>
/// </list>
/// <para>
/// This field supports both IPv4 and IPv6 addresses: IPv4 addresses are converted to <see href="https://tools.ietf.org/html/rfc4291#section-2.5.5">IPv4-Mapped IPv6 Addresses</see>: indexing
/// <c>1.2.3.4</c> is the same as indexing <c>::FFFF:1.2.3.4</c>.
/// </para>
/// </summary>
/// <seealso cref="Lucene.Index.PointValues"/>
public class InetAddressPoint : Field
{
    // implementation note: we convert all addresses to IPv6: we expect prefix compression of values,
    // so its not wasteful, but allows one field to handle both IPv4 and IPv6.
    /// <summary>
    /// The number of bytes per dimension: 128 bits
    /// </summary>
    public static readonly int BYTES = 16;
    // rfc4291 prefix
    internal static readonly byte[] IPV4_PREFIX = new byte[]
    {
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        unchecked((byte)-1),
        unchecked((byte)-1)
    };
    private static FieldType TYPE;
    static void InetAddressPointBase()
    {
        TYPE = new FieldType();
        TYPE.SetDimensions(1, BYTES);
        TYPE.Freeze();
    }

    /// <summary>
    /// The minimum value that an ip address can hold.
    /// </summary>
    public static readonly IPAddress MIN_VALUE;
    /// <summary>
    /// The maximum value that an ip address can hold.
    /// </summary>
    public static readonly IPAddress MAX_VALUE;
    static InetAddressPoint()
    {
        InetAddressPointBase();
        MIN_VALUE = Decode(new byte[BYTES]);
        byte[] maxValueBytes = new byte[BYTES];
        Arrays.Fill(maxValueBytes, (byte)0xFF);
        MAX_VALUE = Decode(maxValueBytes);
    }

    /// <summary>
    /// Return the <c>InetAddress</c> that compares immediately greater than <c>address</c>.
    /// </summary>
    /// <exception cref="OverflowException">if the provided address is the <see cref="MAX_VALUE">maximum ip address</see></exception>
    public static IPAddress NextUp(IPAddress address)
    {
        if (address.Equals(MAX_VALUE))
        {
            throw new OverflowException("Overflow: there is no greater InetAddress than " + address.GetHostAddress());
        }

        byte[] delta = new byte[BYTES];
        delta[BYTES - 1] = 1;
        byte[] nextUpBytes = new byte[InetAddressPoint.BYTES];
        NumericUtils.Add(InetAddressPoint.BYTES, 0, Encode(address), delta, nextUpBytes);
        return Decode(nextUpBytes);
    }

    /// <summary>
    /// Return the <c>InetAddress</c> that compares immediately less than <c>address</c>.
    /// </summary>
    /// <exception cref="OverflowException">if the provided address is the <see cref="MIN_VALUE">minimum ip address</see></exception>
    public static IPAddress NextDown(IPAddress address)
    {
        if (address.Equals(MIN_VALUE))
        {
            throw new OverflowException("Underflow: there is no smaller InetAddress than " + address.GetHostAddress());
        }

        byte[] delta = new byte[BYTES];
        delta[BYTES - 1] = 1;
        byte[] nextDownBytes = new byte[InetAddressPoint.BYTES];
        NumericUtils.Subtract(InetAddressPoint.BYTES, 0, Encode(address), delta, nextDownBytes);
        return Decode(nextDownBytes);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    public virtual void SetInetAddressValue(IPAddress value)
    {
        if (value == null)
        {
            throw new ArgumentException("point must not be null");
        }

        fieldsData = new BytesRef(Encode(value));
    }

    public override void SetBytesValue(BytesRef bytes)
    {
        throw new ArgumentException("cannot change value type from InetAddress to BytesRef");
    }

    /// <summary>
    /// Creates a new InetAddressPoint, indexing the provided address.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="point">InetAddress value</param>
    /// <exception cref="ArgumentException">if the field name or value is null.</exception>
    public InetAddressPoint(string name, IPAddress point) : base(name, TYPE)
    {
        SetInetAddressValue(point);
    }

    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(GetType().GetSimpleName());
        result.Append(" <");
        result.Append(name);
        result.Append(':');
        // IPv6 addresses are bracketed, to not cause confusion with historic field:value representation
        BytesRef bytes = (BytesRef)fieldsData;
        IPAddress address = Decode(BytesRef.DeepCopyOf(bytes).bytes);
        if (address.GetAddress().Length == 16)
        {
            result.Append('[');
            result.Append(address.GetHostAddress());
            result.Append(']');
        }
        else
        {
            result.Append(address.GetHostAddress());
        }

        result.Append('>');
        return result.ToString();
    }

    // public helper methods (e.g. for queries)
    /// <summary>
    /// Encode InetAddress value into binary encoding
    /// </summary>
    public static byte[] Encode(IPAddress value)
    {
        byte[] address = value.GetAddress();
        if (address.Length == 4)
        {
            byte[] mapped = new byte[16];
            Array.Copy(IPV4_PREFIX, 0, mapped, 0, IPV4_PREFIX.Length);
            Array.Copy(address, 0, mapped, IPV4_PREFIX.Length, address.Length);
            address = mapped;
        }
        else if (address.Length != 16)
        {
            // more of an assertion, how did you create such an InetAddress :)
            throw new NotSupportedException("Only IPv4 and IPv6 addresses are supported");
        }

        return address;
    }

    /// <summary>
    /// Decodes InetAddress value from binary encoding
    /// </summary>
    public static IPAddress Decode(byte[] value)
    {
        try
        {
            return NetworkingUtils.GetByAddress(value);
        }
        catch (UnknownHostException e)
        {
            // this only happens if value.length != 4 or 16, strange exception class
            throw new ArgumentException("encoded bytes are of incorrect length", e);
        }
    }

    // static methods for generating queries
    /// <summary>
    /// Create a query for matching a network address.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">exact value</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null.</exception>
    /// <returns>a query matching documents with this exact value</returns>
    public static Query NewExactQuery(string field, IPAddress value)
    {
        return NewRangeQuery(field, value, value);
    }

    /// <summary>
    /// Create a prefix query for matching a CIDR network range.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="value">any host address</param>
    /// <param name="prefixLength">the network prefix length for this address. This is also known as the
    ///     subnet mask in the context of IPv4 addresses.</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null, or prefixLength is invalid.</exception>
    /// <returns>a query matching documents with addresses contained within this network</returns>
    public static Query NewPrefixQuery(string field, IPAddress value, int prefixLength)
    {
        if (value == null)
        {
            throw new ArgumentException("InetAddress must not be null");
        }

        if (prefixLength < 0 || prefixLength > 8 * value.GetAddress().Length)
        {
            throw new ArgumentException("illegal prefixLength '" + prefixLength + "'. Must be 0-32 for IPv4 ranges, 0-128 for IPv6 ranges");
        }

        // create the lower value by zeroing out the host portion, upper value by filling it with all
        // ones.
        byte[] lower = value.GetAddress();
        byte[] upper = value.GetAddress();
        for (int i = prefixLength; i < 8 * lower.Length; i++)
        {
            int m = 1 << (7 - (i & 7));
            lower[i >> 3] &= (byte)~m;
            upper[i >> 3] |= (byte)m;
        }

        try
        {
            return NewRangeQuery(field, NetworkingUtils.GetByAddress(lower), NetworkingUtils.GetByAddress(upper));
        }
        catch (UnknownHostException e)
        {
            // values are coming from InetAddress
            throw new InvalidOperationException(nameof(UnknownHostException), e);
        }
    }

    /// <summary>
    /// <para>
    /// Create a range query for network addresses.
    /// </para>
    /// <para>
    /// You can have half-open ranges (which are in fact &lt;/≤ or &gt;/≥ queries) by setting
    /// <c>lowerValue = InetAddressPoint.MIN_VALUE</c> or <c>upperValue = InetAddressPoint.MAX_VALUE</c>.
    /// </para>
    /// <para>
    /// Ranges are inclusive. For exclusive ranges, pass <c>InetAddressPoint#nextUp(lowerValue)</c>
    /// or <c>InetAddressPoint#nexDown(upperValue)</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="lowerValue">lower portion of the range (inclusive). must not be null.</param>
    /// <param name="upperValue">upper portion of the range (inclusive). must not be null.</param>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>lowerValue</c> is null, or
    ///     <c>upperValue</c> is null</exception>
    /// <returns>a query matching documents within this range.</returns>
    public static Query NewRangeQuery(string field, IPAddress lowerValue, IPAddress upperValue)
    {
        PointRangeQuery.CheckArgs(field, lowerValue, upperValue);
        return new AnonymousPointRangeQuery(field, Encode(lowerValue), Encode(upperValue), 1);
    }

    private sealed class AnonymousPointRangeQuery : PointRangeQuery
    {
        public AnonymousPointRangeQuery(string field, byte[] lowerPoint, byte[] upperPoint, int numDims) : base(field, lowerPoint, upperPoint, numDims)
        {
        }

        protected override string ToString(int dimension, byte[] value)
        {
            // for ranges, the range itself is already bracketed
            return Decode(value).GetHostAddress();
        }
    }

    /// <summary>
    /// Create a query matching any of the specified 1D values. This is the points equivalent of <c>TermsQuery</c>.
    /// </summary>
    /// <param name="field">field name. must not be <c>null</c>.</param>
    /// <param name="values">all values to match</param>
    public static Query NewSetQuery(string field, params IPAddress[] values)
    {
        // We must compare the encoded form (InetAddress doesn't implement Comparable, and even if it
        // did, we do our own thing with ipv4 addresses):
        // NOTE: we could instead convert-per-comparison and save this extra array, at cost of slower
        // sort:
        byte[][] sortedValues = new byte[values.Length][];
        for (int i = 0; i < values.Length; i++)
        {
            sortedValues[i] = Encode(values[i]);
        }

        Arrays.Sort(sortedValues, WrapperUtils.Create<byte[]>((a, b) => Arrays.CompareUnsigned(a, 0, BYTES, b, 0, BYTES)));
        BytesRef encoded = new BytesRef(new byte[BYTES]);
        return new AnonymousPointInSetQuery(field, 1, BYTES, new AnonymousStream(sortedValues, encoded));
    }

    private sealed class AnonymousPointInSetQuery : PointInSetQuery
    {
        public AnonymousPointInSetQuery(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] value)
        {
            if (Asserts.Enabled && !(value.Length == BYTES))
                throw new InvalidOperationException("value.length==BYTES");
            return Decode(value).GetHostAddress();
        }
    }

    private sealed class AnonymousStream : PointInSetQuery.Stream
    {
        internal int upto;
        private byte[][] sortedValues;
        private BytesRef encoded;

        public AnonymousStream(byte[][] sortedValues, BytesRef encoded)
        {
            this.sortedValues = sortedValues;
            this.encoded = encoded;
        }

        public override BytesRef Next()
        {
            if (upto == sortedValues.Length)
            {
                return null;
            }
            else
            {
                encoded.bytes = sortedValues[upto];
                if (Asserts.Enabled && !(encoded.bytes.Length == encoded.length))
                    throw new InvalidOperationException("encoded.bytes.length==encoded.length");
                upto++;
                return encoded;
            }
        }
    }
}
