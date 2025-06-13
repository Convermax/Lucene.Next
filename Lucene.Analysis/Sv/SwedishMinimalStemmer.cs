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

namespace Lucene.Analysis.Sv;
internal class SwedishMinimalStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len > 4 && s[len - 1] == 's')
            len--;
        if (len > 6 && (EndsWith(s, len, "arne") || EndsWith(s, len, "erna") || EndsWith(s, len, "arna") || EndsWith(s, len, "orna") || EndsWith(s, len, "aren")))
            return len - 4;
        if (len > 5 && (EndsWith(s, len, "are")))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "ar") || EndsWith(s, len, "at") || EndsWith(s, len, "er") || EndsWith(s, len, "et") || EndsWith(s, len, "or") || EndsWith(s, len, "en")))
            return len - 2;
        if (len > 3)
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                case 'n':
                    return len - 1;
            }

        return len;
    }
}