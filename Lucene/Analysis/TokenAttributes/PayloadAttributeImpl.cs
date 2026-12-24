using Lucene.Util;

namespace Lucene.Analysis.TokenAttributes;

/// <summary>
/// Default implementation of <see cref="PayloadAttribute"/>.
/// </summary>
public class PayloadAttributeImpl : AttributeImpl, PayloadAttribute
{
    private BytesRef payload;
    /// <summary>
    /// Initialize this attribute with no payload.
    /// </summary>
    public PayloadAttributeImpl()
    {
    }

    /// <summary>
    /// Initialize this attribute with the given payload.
    /// </summary>
    public PayloadAttributeImpl(BytesRef payload)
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

    public override PayloadAttributeImpl Clone()
    {
        PayloadAttributeImpl clone = (PayloadAttributeImpl)base.Clone();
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

        if (other is PayloadAttributeImpl o)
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
        PayloadAttribute t = (PayloadAttribute)target;
        t.SetPayload((payload == null) ? null : BytesRef.DeepCopyOf(payload));
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        reflector(typeof(PayloadAttribute), "payload", payload);
    }
}
