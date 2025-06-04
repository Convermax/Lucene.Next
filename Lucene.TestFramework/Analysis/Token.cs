using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Tests.Analysis;
public class Token : PackedTokenAttributeImpl, Lucene.Analysis.Tokenattributes.FlagsAttribute, PayloadAttribute
{
    private int flags;
    private BytesRef payload;
    /// <summary>
    /// Constructs a Token will null text.
    /// </summary>
    public Token()
    {
    }

    /// <summary>
    /// Constructs a Token with the given term text, start and end offsets. The type defaults to
    /// "word." <b>NOTE:</b> for better indexing speed you should instead use the char[] termBuffer
    /// methods to set the term text.
    /// </summary>
    /// <param name = "text">term text</param>
    /// <param name = "start">start offset in the source text</param>
    /// <param name = "end">end offset in the source text</param>
    public Token(ICharSequence text, int start, int end)
    {
        Append(text);
        SetOffset(start, end);
    }
    public Token(string text, int start, int end):this(CharBuffer.Wrap(text), start, end)
    {
    }
    /// <summary>
    /// Constructs a Token with the given term text, position increment, start and end offsets
    /// </summary>
    public Token(ICharSequence text, int posInc, int start, int end)
    {
        Append(text);
        SetOffset(start, end);
        SetPositionIncrement(posInc);
    }
    public Token(string text, int posInc, int start, int end) : this(CharBuffer.Wrap(text), posInc, start, end)
    {
    }

    public Token(ICharSequence text, int posInc, int start, int end, int posLength)
    {
        Append(text);
        SetOffset(start, end);
        SetPositionIncrement(posInc);
        SetPositionLength(posLength);
    }
    public Token(string text, int posInc, int start, int end, int posLength) : this(CharBuffer.Wrap(text), posInc, start, end, posLength)
    {
    }


    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seeFlagsAttribute</remarks>
    public virtual int GetFlags()
    {
        return flags;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seeFlagsAttribute</remarks>
    public virtual void SetFlags(int flags)
    {
        this.flags = flags;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seePayloadAttribute</remarks>
    public virtual BytesRef GetPayload()
    {
        return this.payload;
    }

    /// <summary>
    /// {@inheritDoc}
    /// </summary>
    /// <remarks>@seePayloadAttribute</remarks>
    public virtual void SetPayload(BytesRef payload)
    {
        this.payload = payload;
    }

    /// <summary>
    /// Resets the term text, payload, flags, positionIncrement, positionLength, startOffset, endOffset
    /// and token type to default.
    /// </summary>
    public override void Clear()
    {
        base.Clear();
        flags = 0;
        payload = null;
    }

    public override bool Equals(object obj)
    {
        if (obj == this)
            return true;
        if (obj is Token other)
        {
            return (flags == other.flags && Objects.Equals(payload, other.payload) && base.Equals(obj));
        }
        else
            return false;
    }

    public override int GetHashCode()
    {
        int code = base.GetHashCode();
        code = code * 31 + flags;
        if (payload != null)
        {
            code = code * 31 + payload.GetHashCode();
        }

        return code;
    }

    public override Token Clone()
    {
        Token t = (Token)(base.Clone());
        if (payload != null)
        {
            t.payload = BytesRef.DeepCopyOf(payload);
        }

        return t;
    }

    /// <summary>
    /// Copy the prototype token's fields into this one. Note: Payloads are shared.
    /// </summary>
    /// <param name = "prototype">source Token to copy fields from</param>
    public virtual void Reinit(Token prototype)
    {
        // this is a bad hack to emulate no cloning of payload!
        prototype.CopyToWithoutPayloadClone(this);
    }

    private void CopyToWithoutPayloadClone(AttributeImpl target)
    {
        base.CopyTo(target);
        ((Lucene.Analysis.Tokenattributes.FlagsAttribute)(target)).SetFlags(flags);
        ((PayloadAttribute)(target)).SetPayload(payload);
    }

    public override void CopyTo(AttributeImpl target)
    {
        base.CopyTo(target);
        ((Lucene.Analysis.Tokenattributes.FlagsAttribute)(target)).SetFlags(flags);
        ((PayloadAttribute)(target)).SetPayload((payload == null) ? null : BytesRef.DeepCopyOf(payload));
    }

    public override void ReflectWith(AttributeReflector reflector)
    {
        base.ReflectWith(reflector);
        reflector(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute), "flags", flags);
        reflector(typeof(PayloadAttribute), "payload", payload);
    }

    /// <summary>
    /// Convenience factory that returns <code>Token</code> as implementation for the basic attributes
    /// and return the default impl (with &quot;Impl&quot; appended) for all other attributes.
    /// </summary>
    /// <remarks>@since3.0</remarks>
    public static readonly AttributeFactory TOKEN_ATTRIBUTE_FACTORY = AttributeFactory.GetStaticImplementation<Token>(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY, typeof(Token));
}