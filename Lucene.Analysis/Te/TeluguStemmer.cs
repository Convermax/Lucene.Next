using static Lucene.Analysis.Util.StemmerUtil;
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

namespace Lucene.Analysis.Te;
internal class TeluguStemmer
{
    internal virtual int Stem(char[] buffer, int len)
    {
        // 4
        if ((len > 5) && (EndsWith(buffer, len, "ళ్ళు") || EndsWith(buffer, len, "డ్లు")))
            return len - 4;
        // 2
        if ((len > 3) && (EndsWith(buffer, len, "డు") || EndsWith(buffer, len, "ము") || EndsWith(buffer, len, "వు") || EndsWith(buffer, len, "లు") || EndsWith(buffer, len, "ని") || EndsWith(buffer, len, "ను") || EndsWith(buffer, len, "చే") || EndsWith(buffer, len, "కై") || EndsWith(buffer, len, "లో") || EndsWith(buffer, len, "డు") || EndsWith(buffer, len, "ది") || EndsWith(buffer, len, "కి") || EndsWith(buffer, len, "సు") || EndsWith(buffer, len, "వై") || EndsWith(buffer, len, "పై")))
            return len - 2;
        // 1
        if ((len > 2) && (EndsWith(buffer, len, "ి") || EndsWith(buffer, len, "ీ") || EndsWith(buffer, len, "ు") || EndsWith(buffer, len, "ూ") || EndsWith(buffer, len, "ె") || EndsWith(buffer, len, "ే") || EndsWith(buffer, len, "ొ") || EndsWith(buffer, len, "ో") || EndsWith(buffer, len, "ా")))
            return len - 1;
        return len;
    }
}