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
using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Hi;
internal class HindiStemmer
{
    internal virtual int Stem(char[] buffer, int len)
    {
        // 5
        if ((len > 6) && (EndsWith(buffer, len, "ाएंगी") || EndsWith(buffer, len, "ाएंगे") || EndsWith(buffer, len, "ाऊंगी") || EndsWith(buffer, len, "ाऊंगा") || EndsWith(buffer, len, "ाइयाँ") || EndsWith(buffer, len, "ाइयों") || EndsWith(buffer, len, "ाइयां")))
            return len - 5;
        // 4
        if ((len > 5) && (EndsWith(buffer, len, "ाएगी") || EndsWith(buffer, len, "ाएगा") || EndsWith(buffer, len, "ाओगी") || EndsWith(buffer, len, "ाओगे") || EndsWith(buffer, len, "एंगी") || EndsWith(buffer, len, "ेंगी") || EndsWith(buffer, len, "एंगे") || EndsWith(buffer, len, "ेंगे") || EndsWith(buffer, len, "ूंगी") || EndsWith(buffer, len, "ूंगा") || EndsWith(buffer, len, "ातीं") || EndsWith(buffer, len, "नाओं") || EndsWith(buffer, len, "नाएं") || EndsWith(buffer, len, "ताओं") || EndsWith(buffer, len, "ताएं") || EndsWith(buffer, len, "ियाँ") || EndsWith(buffer, len, "ियों") || EndsWith(buffer, len, "ियां")))
            return len - 4;
        // 3
        if ((len > 4) && (EndsWith(buffer, len, "ाकर") || EndsWith(buffer, len, "ाइए") || EndsWith(buffer, len, "ाईं") || EndsWith(buffer, len, "ाया") || EndsWith(buffer, len, "ेगी") || EndsWith(buffer, len, "ेगा") || EndsWith(buffer, len, "ोगी") || EndsWith(buffer, len, "ोगे") || EndsWith(buffer, len, "ाने") || EndsWith(buffer, len, "ाना") || EndsWith(buffer, len, "ाते") || EndsWith(buffer, len, "ाती") || EndsWith(buffer, len, "ाता") || EndsWith(buffer, len, "तीं") || EndsWith(buffer, len, "ाओं") || EndsWith(buffer, len, "ाएं") || EndsWith(buffer, len, "ुओं") || EndsWith(buffer, len, "ुएं") || EndsWith(buffer, len, "ुआं")))
            return len - 3;
        // 2
        if ((len > 3) && (EndsWith(buffer, len, "कर") || EndsWith(buffer, len, "ाओ") || EndsWith(buffer, len, "िए") || EndsWith(buffer, len, "ाई") || EndsWith(buffer, len, "ाए") || EndsWith(buffer, len, "ने") || EndsWith(buffer, len, "नी") || EndsWith(buffer, len, "ना") || EndsWith(buffer, len, "ते") || EndsWith(buffer, len, "ीं") || EndsWith(buffer, len, "ती") || EndsWith(buffer, len, "ता") || EndsWith(buffer, len, "ाँ") || EndsWith(buffer, len, "ां") || EndsWith(buffer, len, "ों") || EndsWith(buffer, len, "ें")))
            return len - 2;
        // 1
        if ((len > 2) && (EndsWith(buffer, len, "ो") || EndsWith(buffer, len, "े") || EndsWith(buffer, len, "ू") || EndsWith(buffer, len, "ु") || EndsWith(buffer, len, "ी") || EndsWith(buffer, len, "ि") || EndsWith(buffer, len, "ा")))
            return len - 1;
        return len;
    }
}