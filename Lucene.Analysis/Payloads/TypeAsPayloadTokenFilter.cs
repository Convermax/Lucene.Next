using Lucene.Analysis;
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

namespace Lucene.Analysis.Payloads;
public class TypeAsPayloadTokenFilter : TokenFilter
{
    private readonly PayloadAttribute payloadAtt;
    private readonly TypeAttribute typeAtt;
    public TypeAsPayloadTokenFilter(TokenStream input) : base(input)
    {
        payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            string type = typeAtt.Type();
            if (type != null && !type.IsEmpty())
            {
                payloadAtt.SetPayload(new BytesRef(type));
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}