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
public class IntegerEncoder : AbstractEncoder
{
    public override BytesRef Encode(char[] buffer, int offset, int length)
    {
        // TODO: improve this so that we don't have to new Strings
        int payload = ArrayUtil.ParseInt(buffer, offset, length);
        byte[] bytes = PayloadHelper.EncodeInt(payload);
        BytesRef result = new BytesRef(bytes);
        return result;
    }
}