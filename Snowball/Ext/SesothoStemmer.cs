// Generated from sesotho.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class SesothoStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("ba", -1, -1),
        new Among("boi", -1, -1),
        new Among("le", -1, -1),
        new Among("li", -1, -1),
        new Among("ma", -1, -1),
        new Among("me", -1, -1),
        new Among("mo", -1, -1),
        new Among("se", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("a", -1, -1),
        new Among("ela", 0, -1),
        new Among("isa", 0, -1),
        new Among("wa", 0, -1),
        new Among("ile", -1, -1),
        new Among("etse", -1, -1),
        new Among("ang", -1, -1),
        new Among("eng", -1, -1),
        new Among("ong", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ana", -1, -1),
        new Among("nyana", 0, -1),
        new Among("oa", -1, -1),
        new Among("i", -1, -1),
        new Among("ano", -1, -1)
    };

    private static readonly char[] g_v = { (char)17, (char)65, (char)16 };

    public override bool Stem()
    {
        int I_pV;
        int v_1 = cursor;
        if (!go_out_grouping(g_v, 97, 117))
        {
            return false;
        }
        cursor++;
        I_pV = cursor;
        cursor = v_1;
        int v_2 = cursor;
        {
            int c = cursor + 2;
            if (c > limit)
            {
                return false;
            }
            cursor = c;
        }
        {
            if (cursor <= I_pV)
            {
                goto lab0_0;
            }
            I_pV = cursor;
        }
        lab0_0: ;
        cursor = v_2;
        limit_backward = cursor;
        cursor = limit;
        int v_3 = limit - cursor;
        {
            if (cursor < I_pV)
            {
                goto lab1_1;
            }
            int v_4 = limit_backward;
            limit_backward = I_pV;
            ket = cursor;
            if (find_among_b(a_2) == 0)
            {
                limit_backward = v_4;
                goto lab1_1;
            }
            bra = cursor;
            slice_del();
            limit_backward = v_4;
        }
        lab1_1: ;
        cursor = limit - v_3;
        int v_5 = limit - cursor;
        {
            if (cursor < I_pV)
            {
                goto lab2_2;
            }
            int v_6 = limit_backward;
            limit_backward = I_pV;
            ket = cursor;
            if (find_among_b(a_1) == 0)
            {
                limit_backward = v_6;
                goto lab2_2;
            }
            bra = cursor;
            slice_del();
            limit_backward = v_6;
        }
        lab2_2: ;
        cursor = limit - v_5;
        cursor = limit_backward;
        int v_7 = cursor;
        {
            bra = cursor;
            if (find_among(a_0) == 0)
            {
                goto lab3_3;
            }
            ket = cursor;
            int v_8 = cursor;
            if (cursor >= limit)
            {
                goto lab3_3;
            }
            cursor++;
            if (cursor >= limit)
            {
                goto lab3_3;
            }
            cursor = v_8;
            if (!go_out_grouping(g_v, 97, 117))
            {
                goto lab3_3;
            }
            cursor++;
            slice_del();
        }
        lab3_3: ;
        cursor = v_7;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is SesothoStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(SesothoStemmer).FullName!.GetHashCode();
    }
}
