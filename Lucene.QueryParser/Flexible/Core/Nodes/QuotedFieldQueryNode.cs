using Lucene.Queryparser.Flexible.Core.Parser;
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

namespace Lucene.Queryparser.Flexible.Core.Nodes;

public class QuotedFieldQueryNode : FieldQueryNode
{
    /// <summary>
    /// </summary>
    /// <param name = "field">- field name</param>
    /// <param name = "text">- value</param>
    /// <param name = "begin">- position in the query string</param>
    /// <param name = "end">- position in the query string</param>
    public QuotedFieldQueryNode(ICharSequence field, ICharSequence text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return "\"" + GetTermEscapeQuoted(escaper) + "\"";
        }
        else
        {
            return this.field + ":" + "\"" + GetTermEscapeQuoted(escaper) + "\"";
        }
    }

    public override string ToString()
    {
        return "<quotedfield start='" + this.begin + "' end='" + this.end + "' field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override QuotedFieldQueryNode CloneTree()
    {
        QuotedFieldQueryNode clone = (QuotedFieldQueryNode)(base.CloneTree());
        // nothing to do here
        return clone;
    }
}
