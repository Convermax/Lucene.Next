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

namespace Lucene.Analysis.Ro;
internal class RomanianNormalizer
{
    internal static readonly char CAPITAL_S_WITH_COMMA_BELOW = 'Ș';
    internal static readonly char SMALL_S_WITH_COMMA_BELOW = 'ș';
    internal static readonly char CAPITAL_T_WITH_COMMA_BELOW = 'Ț';
    internal static readonly char SMALL_T_WITH_COMMA_BELOW = 'ț';
    internal static readonly char CAPITAL_S_WITH_CEDILLA = 'Ş';
    internal static readonly char SMALL_S_WITH_CEDILLA = 'ş';
    internal static readonly char CAPITAL_T_WITH_CEDILLA = 'Ţ';
    internal static readonly char SMALL_T_WITH_CEDILLA = 'ţ';
    /// <summary>
    /// Normalize an input buffer of Romanian text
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
                case CAPITAL_S_WITH_CEDILLA:
                    s[i] = CAPITAL_S_WITH_COMMA_BELOW;
                    break;
                case SMALL_S_WITH_CEDILLA:
                    s[i] = SMALL_S_WITH_COMMA_BELOW;
                    break;
                case CAPITAL_T_WITH_CEDILLA:
                    s[i] = CAPITAL_T_WITH_COMMA_BELOW;
                    break;
                case SMALL_T_WITH_CEDILLA:
                    s[i] = SMALL_T_WITH_COMMA_BELOW;
                    break;
                default:
                    break;
            }
        }

        return len;
    }
}