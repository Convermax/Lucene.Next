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
internal class TeluguNormalizer
{
    /// <summary>
    /// Normalize an input buffer of Telugu text
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Normalize(char[] s, int len)
    {
        for (int i = 0; i < len; i++)
        {
            switch (s[i])
            {
                case 'ఀ':
                case 'ఁ':
                    // ం
                    s[i] = 'ం';
                    break;
                case 'ః':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case '‍':
                case '‌':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case 'ఔ':
                    // ఓ
                    s[i] = 'ఓ';
                    break;
                case 'ఐ':
                    // ఏ
                    s[i] = 'ఏ';
                    break;
                case 'ఆ':
                    // అ
                    s[i] = 'అ';
                    break;
                case 'ఈ':
                    // ఇ
                    s[i] = 'ఇ';
                    break;
                case 'ఊ':
                    // ఉ
                    s[i] = 'ఉ';
                    break;
                case 'ీ':
                    // ి
                    s[i] = 'ి';
                    break;
                case 'ూ':
                    // ు
                    s[i] = 'ు';
                    break;
                case 'ే':
                    // ె
                    s[i] = 'ె';
                    break;
                case 'ో':
                    // ొ
                    s[i] = 'ొ';
                    break;
                case 'ె':
                    if (i + 1 < len && s[i + 1] == 'ౖ')
                    {
                        s[i] = 'ై';
                        len = Delete(s, i + 1, len);
                    }

                    break;
                case 'ఒ':
                    if (i + 1 < len && s[i + 1] == 'ౕ')
                    {
                        // (ఒ + ౕ) -> oo (ఓ)
                        s[i] = 'ఓ';
                        len = Delete(s, i + 1, len);
                    }
                    else if (i + 1 < len && s[i + 1] == 'ౌ')
                    {
                        // (ఒ + ౌ) -> au (ఔ)
                        s[i] = 'ఔ';
                        len = Delete(s, i + 1, len);
                    }

                    break;
                default:
                    break;
            }
        }

        return len;
    }
}