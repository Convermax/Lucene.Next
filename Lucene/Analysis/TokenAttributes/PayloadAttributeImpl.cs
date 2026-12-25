using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="IPayloadAttribute"/>.
/// </summary>
public class PayloadAttribute : AttributeImpl, IPayloadAttribute
{
    private BytesRef payload;
    /// <summary>
    /// Initialize this attribute with no payload.
    /// </summary>
    public PayloadAttribute()
    {
    }

    /// <summary>
    /// Initialize this attribute with the given payload.
    /// </summary>
    public PayloadAttribute(BytesRef payload)
    {
        this.payload = payload;
    }

    public virtual BytesRef GetPayload()
    {
        return this.payload;
    }

    public virtual void SetPayload(BytesRef payload)
    {
        this.payload = payload;
    }

    public override void Clear()
    {
        payload = null;
    }

    public override PayloadAttribute Clone()
    {
        PayloadAttribute clone = (PayloadAttribute)base.Clone();
        if (payload != null)
        {
            clone.payload = BytesRef.DeepCopyOf(payload);
        }

        return clone;
    }

    public override bool Equals(object other)
    {
        if (other == this)
        {
            return true;
        }

        if (other is PayloadAttribute o)
        {
            if (o.payload == null || payload == null)
            {
                return o.payload == null && payload == null;
            }

            return o.payload.Equals(payload);
        }

        return false;
    }

    public override int GetHashCode()
    {
        return (payload == null) ? 0 : payload.GetHashCode();
    }

    public override void CopyTo(AttributeImpl target)
    {
        IPayloadAttribute t = (IPayloadAttribute)target;
        t.SetPayload((payload == null) ? null : BytesRef.DeepCopyOf(payload));
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(IPayloadAttribute), "payload", payload);
    }
}
