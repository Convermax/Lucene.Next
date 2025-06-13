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

namespace Lucene.Analysis.Payloads;
public class IdentityEncoder : AbstractEncoder
{
    protected Charset charset = StandardCharsets.UTF_8;
    public IdentityEncoder()
    {
    }

    public IdentityEncoder(Charset charset)
    {
        this.charset = charset;
    }

    public override BytesRef Encode(char[] buffer, int offset, int length)
    {
        ByteBuffer bb = charset.Encode(CharBuffer.Wrap(buffer, offset, length));
        if (bb.HasArray())
        {
            return new BytesRef(bb.Array(), bb.ArrayOffset() + bb.Position(), bb.Remaining());
        }
        else
        {
            // normally it should always have an array, but who knows?
            byte[] b = new byte[bb.Remaining()];
            bb[b];
            return new BytesRef(b);
        }
    }
}