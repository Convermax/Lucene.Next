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

namespace Lucene.Analysis.Compound.Hyphenation;
public class Hyphen
{
    public string preBreak;
    public string noBreak;
    public string postBreak;
    internal Hyphen(string pre, string no, string post)
    {
        preBreak = pre;
        noBreak = no;
        postBreak = post;
    }

    internal Hyphen(string pre)
    {
        preBreak = pre;
        noBreak = null;
        postBreak = null;
    }

    public override string ToString()
    {
        if (noBreak == null && postBreak == null && preBreak != null && preBreak.Equals("-"))
        {
            return "-";
        }

        StringBuilder res = new StringBuilder("{");
        res.Append(preBreak);
        res.Append("}{");
        res.Append(postBreak);
        res.Append("}{");
        res.Append(noBreak);
        res.Append('}');
        return res.ToString();
    }
}