using Lucene.Analysis.Util;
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

namespace Lucene.Analysis.Miscellaneous;
public sealed class ScandinavianNormalizer
{
    /// <summary>
    /// Create the instance, while choosing which foldings to apply. This may differ between Norwegian,
    /// Danish and Swedish.
    /// </summary>
    /// <param name = "foldings">a Set of Foldings to apply (i.e. AE, OE, AA, AO, OO)</param>
    public ScandinavianNormalizer(ISet<Foldings> foldings)
    {
        this.foldings = foldings;
    }

    /// <summary>
    /// List of possible foldings that can be used when configuring the filter
    /// </summary>
    public enum Foldings
    {
        AA,
        AO,
        AE,
        OE,
        OO
    }

    private readonly ISet<Foldings> foldings;
    public static readonly ISet<Foldings> ALL_FOLDINGS = Collections.UnmodifiableSet(EnumSet<Foldings>.AllOf(typeof(Foldings)));
    // Å
    internal static readonly char AA = 'Å';
    // å
    internal static readonly char aa = 'å';
    // Æ
    internal static readonly char AE = 'Æ';
    // æ
    internal static readonly char ae = 'æ';
    // Ä
    internal static readonly char AE_se = 'Ä';
    // ä
    internal static readonly char ae_se = 'ä';
    // Ø
    internal static readonly char OE = 'Ø';
    // ø
    internal static readonly char oe = 'ø';
    // Ö
    internal static readonly char OE_se = 'Ö';
    // ö
    internal static readonly char oe_se = 'ö';
    /// <summary>
    /// Takes the original buffer and length as input. Modifies the buffer in-place and returns new
    /// length
    /// </summary>
    /// <returns>new length</returns>
    public int ProcessToken(char[] buffer, int length)
    {
        int i;
        for (i = 0; i < length; i++)
        {
            if (buffer[i] == ae_se)
            {
                buffer[i] = ae;
            }
            else if (buffer[i] == AE_se)
            {
                buffer[i] = AE;
            }
            else if (buffer[i] == oe_se)
            {
                buffer[i] = oe;
            }
            else if (buffer[i] == OE_se)
            {
                buffer[i] = OE;
            }
            else if (length - 1 > i)
            {
                if (buffer[i] == 'a' && (foldings.Contains(Foldings.AA) && (buffer[i + 1] == 'a' || buffer[i + 1] == 'A') || foldings.Contains(Foldings.AO) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = aa;
                }
                else if (buffer[i] == 'A' && (foldings.Contains(Foldings.AA) && (buffer[i + 1] == 'a' || buffer[i + 1] == 'A') || foldings.Contains(Foldings.AO) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = AA;
                }
                else if (buffer[i] == 'a' && foldings.Contains(Foldings.AE) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E'))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = ae;
                }
                else if (buffer[i] == 'A' && foldings.Contains(Foldings.AE) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E'))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = AE;
                }
                else if (buffer[i] == 'o' && (foldings.Contains(Foldings.OE) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E') || foldings.Contains(Foldings.OO) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = oe;
                }
                else if (buffer[i] == 'O' && (foldings.Contains(Foldings.OE) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E') || foldings.Contains(Foldings.OO) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = OE;
                }
            }
        }

        return length;
    }
}