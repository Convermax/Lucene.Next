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

namespace Lucene.Analysis.Id;
internal class IndonesianStemmer
{
    private int numSyllables;
    private int flags;
    private static readonly int REMOVED_KE = 1;
    private static readonly int REMOVED_PENG = 2;
    private static readonly int REMOVED_DI = 4;
    private static readonly int REMOVED_MENG = 8;
    private static readonly int REMOVED_TER = 16;
    private static readonly int REMOVED_BER = 32;
    private static readonly int REMOVED_PE = 64;
    /// <summary>
    /// Stem a term (returning its new length).
    /// 
    /// <p>Use <code>stemDerivational</code> to control whether full stemming or only light
    /// inflectional stemming is done.
    /// </summary>
    internal virtual int Stem(char[] text, int length, bool stemDerivational)
    {
        flags = 0;
        numSyllables = 0;
        for (int i = 0; i < length; i++)
            if (IsVowel(text[i]))
                numSyllables++;
        if (numSyllables > 2)
            length = RemoveParticle(text, length);
        if (numSyllables > 2)
            length = RemovePossessivePronoun(text, length);
        if (stemDerivational)
            length = StemDerivational(text, length);
        return length;
    }

    private int StemDerivational(char[] text, int length)
    {
        int oldLength = length;
        if (numSyllables > 2)
            length = RemoveFirstOrderPrefix(text, length);
        if (oldLength != length)
        {
            // a rule is fired
            oldLength = length;
            if (numSyllables > 2)
                length = RemoveSuffix(text, length);
            if (oldLength != length)
                if (numSyllables > 2)
                    length = RemoveSecondOrderPrefix(text, length);
        }
        else
        {
            // fail
            if (numSyllables > 2)
                length = RemoveSecondOrderPrefix(text, length);
            if (numSyllables > 2)
                length = RemoveSuffix(text, length);
        }

        return length;
    }

    private bool IsVowel(char ch)
    {
        switch (ch)
        {
            case 'a':
            case 'e':
            case 'i':
            case 'o':
            case 'u':
                return true;
            default:
                return false;
                break;
        }
    }

    private int RemoveParticle(char[] text, int length)
    {
        if (EndsWith(text, length, "kah") || EndsWith(text, length, "lah") || EndsWith(text, length, "pun"))
        {
            numSyllables--;
            return length - 3;
        }

        return length;
    }

    private int RemovePossessivePronoun(char[] text, int length)
    {
        if (EndsWith(text, length, "ku") || EndsWith(text, length, "mu"))
        {
            numSyllables--;
            return length - 2;
        }

        if (EndsWith(text, length, "nya"))
        {
            numSyllables--;
            return length - 3;
        }

        return length;
    }

    private int RemoveFirstOrderPrefix(char[] text, int length)
    {
        if (StartsWith(text, length, "meng"))
        {
            flags |= REMOVED_MENG;
            numSyllables--;
            return DeleteN(text, 0, length, 4);
        }

        if (StartsWith(text, length, "meny") && length > 4 && IsVowel(text[4]))
        {
            flags |= REMOVED_MENG;
            text[3] = 's';
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "men"))
        {
            flags |= REMOVED_MENG;
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "mem"))
        {
            flags |= REMOVED_MENG;
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "me"))
        {
            flags |= REMOVED_MENG;
            numSyllables--;
            return DeleteN(text, 0, length, 2);
        }

        if (StartsWith(text, length, "peng"))
        {
            flags |= REMOVED_PENG;
            numSyllables--;
            return DeleteN(text, 0, length, 4);
        }

        if (StartsWith(text, length, "peny") && length > 4 && IsVowel(text[4]))
        {
            flags |= REMOVED_PENG;
            text[3] = 's';
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "peny"))
        {
            flags |= REMOVED_PENG;
            numSyllables--;
            return DeleteN(text, 0, length, 4);
        }

        if (StartsWith(text, length, "pen") && length > 3 && IsVowel(text[3]))
        {
            flags |= REMOVED_PENG;
            text[2] = 't';
            numSyllables--;
            return DeleteN(text, 0, length, 2);
        }

        if (StartsWith(text, length, "pen"))
        {
            flags |= REMOVED_PENG;
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "pem"))
        {
            flags |= REMOVED_PENG;
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "di"))
        {
            flags |= REMOVED_DI;
            numSyllables--;
            return DeleteN(text, 0, length, 2);
        }

        if (StartsWith(text, length, "ter"))
        {
            flags |= REMOVED_TER;
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "ke"))
        {
            flags |= REMOVED_KE;
            numSyllables--;
            return DeleteN(text, 0, length, 2);
        }

        return length;
    }

    private int RemoveSecondOrderPrefix(char[] text, int length)
    {
        if (StartsWith(text, length, "ber"))
        {
            flags |= REMOVED_BER;
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (length == 7 && StartsWith(text, length, "belajar"))
        {
            flags |= REMOVED_BER;
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "be") && length > 4 && !IsVowel(text[2]) && text[3] == 'e' && text[4] == 'r')
        {
            flags |= REMOVED_BER;
            numSyllables--;
            return DeleteN(text, 0, length, 2);
        }

        if (StartsWith(text, length, "per"))
        {
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (length == 7 && StartsWith(text, length, "pelajar"))
        {
            numSyllables--;
            return DeleteN(text, 0, length, 3);
        }

        if (StartsWith(text, length, "pe"))
        {
            flags |= REMOVED_PE;
            numSyllables--;
            return DeleteN(text, 0, length, 2);
        }

        return length;
    }

    private int RemoveSuffix(char[] text, int length)
    {
        if (EndsWith(text, length, "kan") && (flags & REMOVED_KE) == 0 && (flags & REMOVED_PENG) == 0 && (flags & REMOVED_PE) == 0)
        {
            numSyllables--;
            return length - 3;
        }

        if (EndsWith(text, length, "an") && (flags & REMOVED_DI) == 0 && (flags & REMOVED_MENG) == 0 && (flags & REMOVED_TER) == 0)
        {
            numSyllables--;
            return length - 2;
        }

        if (EndsWith(text, length, "i") && !EndsWith(text, length, "si") && (flags & REMOVED_BER) == 0 && (flags & REMOVED_KE) == 0 && (flags & REMOVED_PENG) == 0)
        {
            numSyllables--;
            return length - 1;
        }

        return length;
    }
}