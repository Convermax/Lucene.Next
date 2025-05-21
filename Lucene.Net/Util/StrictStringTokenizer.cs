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

namespace Org.Apache.Lucene.Util;
internal sealed class StrictStringTokenizer
{
    public StrictStringTokenizer(string s, char delimiter)
    {
        this.s = s;
        this.delimiter = delimiter;
    }

    public string NextToken()
    {
        if (pos < 0)
        {
            throw new InvalidOperationException("no more tokens");
        }

        int pos1 = s.IndexOf(delimiter, pos);
        string s1;
        if (pos1 >= 0)
        {
            s1 = s.Substring(pos, pos1);
            pos = pos1 + 1;
        }
        else
        {
            s1 = s.Substring(pos);
            pos = -1;
        }

        return s1;
    }

    public bool HasMoreTokens()
    {
        return pos >= 0;
    }

    private readonly string s;
    private readonly char delimiter;
    private int pos;
}