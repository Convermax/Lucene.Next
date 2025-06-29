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
internal class HindiNormalizer
{
    /// <summary>
    /// Normalize an input buffer of Hindi text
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
                case 'न':
                    if (i + 1 < len && s[i + 1] == '्')
                    {
                        s[i] = 'ं';
                        len = Delete(s, i + 1, len);
                    }

                    break;
                case 'ँ':
                    s[i] = 'ं';
                    break;
                case '़':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case 'ऩ':
                    s[i] = 'न';
                    break;
                case 'ऱ':
                    s[i] = 'र';
                    break;
                case 'ऴ':
                    s[i] = 'ळ';
                    break;
                case 'क़':
                    s[i] = 'क';
                    break;
                case 'ख़':
                    s[i] = 'ख';
                    break;
                case 'ग़':
                    s[i] = 'ग';
                    break;
                case 'ज़':
                    s[i] = 'ज';
                    break;
                case 'ड़':
                    s[i] = 'ड';
                    break;
                case 'ढ़':
                    s[i] = 'ढ';
                    break;
                case 'फ़':
                    s[i] = 'फ';
                    break;
                case 'य़':
                    s[i] = 'य';
                    break;
                case '‍':
                case '‌':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case '्':
                    len = Delete(s, i, len);
                    i--;
                    break;
                case 'ॅ':
                case 'ॆ':
                    s[i] = 'े';
                    break;
                case 'ॉ':
                case 'ॊ':
                    s[i] = 'ो';
                    break;
                case 'ऍ':
                case 'ऎ':
                    s[i] = 'ए';
                    break;
                case 'ऑ':
                case 'ऒ':
                    s[i] = 'ओ';
                    break;
                case 'ॲ':
                    s[i] = 'अ';
                    break;
                case 'आ':
                    s[i] = 'अ';
                    break;
                case 'ई':
                    s[i] = 'इ';
                    break;
                case 'ऊ':
                    s[i] = 'उ';
                    break;
                case 'ॠ':
                    s[i] = 'ऋ';
                    break;
                case 'ॡ':
                    s[i] = 'ऌ';
                    break;
                case 'ऐ':
                    s[i] = 'ए';
                    break;
                case 'औ':
                    s[i] = 'ओ';
                    break;
                case 'ी':
                    s[i] = 'ि';
                    break;
                case 'ू':
                    s[i] = 'ु';
                    break;
                case 'ॄ':
                    s[i] = 'ृ';
                    break;
                case 'ॣ':
                    s[i] = 'ॢ';
                    break;
                case 'ै':
                    s[i] = 'े';
                    break;
                case 'ौ':
                    s[i] = 'ो';
                    break;
                default:
                    break;
            }
        }

        return len;
    }
}