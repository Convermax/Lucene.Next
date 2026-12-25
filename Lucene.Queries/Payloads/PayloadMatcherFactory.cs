using System.Text;
using Lucene.Util;
using static Lucene.Queries.Payloads.SpanPayloadCheckQuery;

namespace Lucene.Queries.Payloads;

/// <summary>
/// Creates a payload matcher object based on a payload type and an operation. PayloadTypes of
/// INT,FLOAT, or STRING are supported. Inequality operations are supported.
/// </summary>
public class PayloadMatcherFactory
{
    private static readonly IDictionary<PayloadType, IDictionary<MatchOperation, IPayloadMatcher>> payloadCheckerOpTypeMap;
    static PayloadMatcherFactory()
    {
        // ints
        IDictionary<MatchOperation, IPayloadMatcher> intCheckers = Collections.UnmodifiableMap(new EnumMap<MatchOperation, IPayloadMatcher>(Map.Of<MatchOperation, IPayloadMatcher>(MatchOperation.LT, new LTIntPayloadMatcher(), MatchOperation.LTE, new LTEIntPayloadMatcher(), MatchOperation.GT, new GTIntPayloadMatcher(), MatchOperation.GTE, new GTEIntPayloadMatcher())));
        // floats
        IDictionary<MatchOperation, IPayloadMatcher> floatCheckers = Collections.UnmodifiableMap(new EnumMap<MatchOperation, IPayloadMatcher>(Map.Of<MatchOperation, IPayloadMatcher>(MatchOperation.LT, new LTFloatPayloadMatcher(), MatchOperation.LTE, new LTEFloatPayloadMatcher(), MatchOperation.GT, new GTFloatPayloadMatcher(), MatchOperation.GTE, new GTEFloatPayloadMatcher())));
        // strings
        IDictionary<MatchOperation, IPayloadMatcher> stringCheckers = Collections.UnmodifiableMap(new EnumMap<MatchOperation, IPayloadMatcher>(Map.Of<MatchOperation, IPayloadMatcher>(MatchOperation.LT, new LTStringPayloadMatcher(), MatchOperation.LTE, new LTEStringPayloadMatcher(), MatchOperation.GT, new GTStringPayloadMatcher(), MatchOperation.GTE, new GTEStringPayloadMatcher())));
        // load the matcher maps per payload type
        payloadCheckerOpTypeMap = Collections.UnmodifiableMap(new EnumMap<PayloadType, IDictionary<MatchOperation, IPayloadMatcher>>(Map.Of<PayloadType, IDictionary<MatchOperation, IPayloadMatcher>>(PayloadType.INT, intCheckers, PayloadType.FLOAT, floatCheckers, PayloadType.STRING, stringCheckers)));
    }

    /// <summary>
    /// Return a payload matcher for use in the SpanPayloadCheckQuery that will decode the ByteRef from
    /// a payload based on the payload type, and apply a matching inequality operations
    /// (eq,lt,lte,gt,and gte)
    /// </summary>
    /// <param name = "payloadType">the type of the payload to decode, STRING, INT, FLOAT</param>
    /// <param name = "op">and inequalit operation as the test (example: eq for equals, gt for greater than)</param>
    /// <returns>a payload matcher that decodes the payload and applies the operation inequality test.</returns>
    public static IPayloadMatcher CreateMatcherForOpAndType(PayloadType payloadType, MatchOperation op)
    {
        // special optimization, binary/byte comparison
        if (MatchOperation.EQ.Equals(op))
        {
            return new EQPayloadMatcher();
        }

        // otherwise, we need to pay attention to the payload type and operation
        IDictionary<MatchOperation, IPayloadMatcher>? opMap = payloadCheckerOpTypeMap.GetValueOrDefaultNullable(payloadType);
        if (opMap != null)
        {
            return opMap[op];
        }
        else
        {
            // Unknown op and payload type gets you an equals operator.
            return new EQPayloadMatcher();
        }
    }

    // Equality is the same for all payload types
    private class EQPayloadMatcher : IPayloadMatcher
    {
        public virtual bool ComparePayload(BytesRef source, BytesRef payload)
        {
            return source.BytesEquals(payload);
        }
    }

    private abstract class StringPayloadMatcher : IPayloadMatcher
    {
        public virtual bool ComparePayload(BytesRef source, BytesRef payload)
        {
            return StringCompare(DecodeString(payload.bytes, payload.offset, payload.length), DecodeString(source.bytes, source.offset, source.length));
        }

        private string DecodeString(byte[] bytes, int offset, int length)
        {
            return Encoding.UTF8.GetString(ArrayUtil.CopyOfSubArray(bytes, offset, offset + length));
        }

        protected abstract bool StringCompare(string val, string threshold);
    }

    private class LTStringPayloadMatcher : StringPayloadMatcher
    {
        protected override bool StringCompare(string val, string thresh)
        {
            int res = string.CompareOrdinal(val, thresh);
            return (res < 0) ? true : false;
        }
    }

    private class LTEStringPayloadMatcher : StringPayloadMatcher
    {
        protected override bool StringCompare(string val, string thresh)
        {
            int res = string.CompareOrdinal(val, thresh);
            return (res < 1) ? true : false;
        }
    }

    private class GTStringPayloadMatcher : StringPayloadMatcher
    {
        protected override bool StringCompare(string val, string thresh)
        {
            int res = string.CompareOrdinal(val, thresh);
            return (res > 0) ? true : false;
        }
    }

    private class GTEStringPayloadMatcher : StringPayloadMatcher
    {
        protected override bool StringCompare(string val, string thresh)
        {
            int res = string.CompareOrdinal(val, thresh);
            return (res > -1) ? true : false;
        }
    }

    private abstract class IntPayloadMatcher : IPayloadMatcher
    {
        public virtual bool ComparePayload(BytesRef source, BytesRef payload)
        {
            return IntCompare(DecodeInt(payload.bytes, payload.offset), DecodeInt(source.bytes, source.offset));
        }

        private int DecodeInt(byte[] bytes, int offset)
        {
            return (int)BitUtil.VH_BE_INT.Get(bytes, offset);
        }

        protected abstract bool IntCompare(int val, int threshold);
    }

    private class LTIntPayloadMatcher : IntPayloadMatcher
    {
        protected override bool IntCompare(int val, int thresh)
        {
            return (val < thresh);
        }
    }

    private class LTEIntPayloadMatcher : IntPayloadMatcher
    {
        protected override bool IntCompare(int val, int thresh)
        {
            return (val <= thresh);
        }
    }

    private class GTIntPayloadMatcher : IntPayloadMatcher
    {
        protected override bool IntCompare(int val, int thresh)
        {
            return (val > thresh);
        }
    }

    private class GTEIntPayloadMatcher : IntPayloadMatcher
    {
        protected override bool IntCompare(int val, int thresh)
        {
            return (val >= thresh);
        }
    }

    private abstract class FloatPayloadMatcher : IPayloadMatcher
    {
        public virtual bool ComparePayload(BytesRef source, BytesRef payload)
        {
            return FloatCompare(DecodeFloat(payload.bytes, payload.offset), DecodeFloat(source.bytes, source.offset));
        }

        private float DecodeFloat(byte[] bytes, int offset)
        {
            return (float)BitUtil.VH_BE_FLOAT.Get(bytes, offset);
        }

        protected abstract bool FloatCompare(float val, float threshold);
    }

    private class LTFloatPayloadMatcher : FloatPayloadMatcher
    {
        protected override bool FloatCompare(float val, float thresh)
        {
            return (val < thresh);
        }
    }

    private class LTEFloatPayloadMatcher : FloatPayloadMatcher
    {
        protected override bool FloatCompare(float val, float thresh)
        {
            return (val <= thresh);
        }
    }

    private class GTFloatPayloadMatcher : FloatPayloadMatcher
    {
        protected override bool FloatCompare(float val, float thresh)
        {
            return (val > thresh);
        }
    }

    private class GTEFloatPayloadMatcher : FloatPayloadMatcher
    {
        protected override bool FloatCompare(float val, float thresh)
        {
            return (val >= thresh);
        }
    }
}
