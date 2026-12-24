// Generated from danish.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class DanishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("hed", -1, -1),
        new Among("ethed", 0, -1),
        new Among("ered", -1, -1),
        new Among("e", -1, -1),
        new Among("erede", 3, -1),
        new Among("ende", 3, -1),
        new Among("erende", 5, -1),
        new Among("ene", 3, -1),
        new Among("erne", 3, -1),
        new Among("ere", 3, -1),
        new Among("en", -1, -1),
        new Among("heden", 10, -1),
        new Among("eren", 10, -1),
        new Among("er", -1, -1),
        new Among("heder", 13, -1),
        new Among("erer", 13, -1),
        new Among("s", -1, 1),
        new Among("heds", 16, -1),
        new Among("es", 16, -1),
        new Among("endes", 18, -1),
        new Among("erendes", 19, -1),
        new Among("enes", 18, -1),
        new Among("ernes", 18, -1),
        new Among("eres", 18, -1),
        new Among("ens", 16, -1),
        new Among("hedens", 24, -1),
        new Among("erens", 24, -1),
        new Among("ers", 16, -1),
        new Among("ets", 16, -1),
        new Among("erets", 28, -1),
        new Among("et", -1, -1),
        new Among("eret", 30, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("gd", -1, -1),
        new Among("dt", -1, -1),
        new Among("gt", -1, -1),
        new Among("kt", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ig", -1, 1),
        new Among("lig", 0, 1),
        new Among("elig", 1, 1),
        new Among("els", -1, 1),
        new Among("l\u00F8st", -1, 2)
    };

    private static readonly char[] g_undouble_c = { (char)53, (char)94, (char)7 };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)48, (char)0, (char)128
    };

    private static readonly char[] g_s_ending =
    {
        (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)188, (char)251, (char)171, (char)12, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)64
    };
    private int I_p1;
    private char[] S_ch = new char[8];
    private int LS_ch = 0;

    private bool r_consonant_pair()
    {
        int v_1 = limit - cursor;
        if (cursor < I_p1)
        {
            return false;
        }
        int v_2 = limit_backward;
        limit_backward = I_p1;
        ket = cursor;
        if (find_among_b(a_1) == 0)
        {
            limit_backward = v_2;
            return false;
        }
        bra = cursor;
        limit_backward = v_2;
        cursor = limit - v_1;
        if (cursor <= limit_backward)
        {
            return false;
        }
        cursor--;
        bra = cursor;
        slice_del();
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        I_p1 = limit;
        int v_1 = cursor;
        {
            {
                int v_2 = cursor;
                {
                    while (true)
                    {
                        {
                            if (!(eq_s("'")))
                            {
                                goto lab4_4;
                            }
                            goto golab3_3;
                        }
                        lab4_4: ;
                        if (cursor >= limit)
                        {
                            goto lab2_2;
                        }
                        cursor++;
                    }
                    golab3_3: ;
                    goto lab1_1;
                }
                lab2_2: ;
                cursor = v_2;
                if (!go_out_grouping(g_v, 97, 248))
                {
                    goto lab0_0;
                }
                cursor++;
                if (!go_in_grouping(g_v, 97, 248))
                {
                    goto lab0_0;
                }
                cursor++;
            }
            lab1_1: ;
            I_p1 = cursor;
        }
        lab0_0: ;
        cursor = v_1;
        int v_3 = cursor;
        {
            int c = cursor + 3;
            if (c > limit)
            {
                return false;
            }
            cursor = c;
        }
        {
            if (I_p1 >= cursor)
            {
                goto lab5_5;
            }
            I_p1 = cursor;
        }
        lab5_5: ;
        cursor = v_3;
        limit_backward = cursor;
        cursor = limit;
        int v_4 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab6_6;
            }
            int v_5 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_0);
            if (among_var == 0)
            {
                limit_backward = v_5;
                goto lab6_6;
            }
            bra = cursor;
            limit_backward = v_5;
            switch (among_var)
            {
                case 1:
                    if (!(in_grouping_b(g_s_ending, 39, 229)))
                    {
                        goto lab6_6;
                    }
                    break;
            }
            slice_del();
        }
        lab6_6: ;
        cursor = limit - v_4;
        int v_6 = limit - cursor;
        r_consonant_pair();
        cursor = limit - v_6;
        int v_7 = limit - cursor;
        {
            int v_8 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("st")))
                {
                    goto lab8_8;
                }
                bra = cursor;
                if (!(eq_s_b("ig")))
                {
                    goto lab8_8;
                }
                slice_del();
            }
            lab8_8: ;
            cursor = limit - v_8;
            if (cursor < I_p1)
            {
                goto lab7_7;
            }
            int v_9 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_2);
            if (among_var == 0)
            {
                limit_backward = v_9;
                goto lab7_7;
            }
            bra = cursor;
            limit_backward = v_9;
            switch (among_var)
            {
                case 1:
                    slice_del();
                    int v_10 = limit - cursor;
                    r_consonant_pair();
                    cursor = limit - v_10;
                    break;
                case 2:
                    slice_from("l\u00F8s");
                    break;
            }
        }
        lab7_7: ;
        cursor = limit - v_7;
        int v_11 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab9_9;
            }
            int v_12 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            if (!(in_grouping_b(g_undouble_c, 98, 116)))
            {
                limit_backward = v_12;
                goto lab9_9;
            }
            bra = cursor;
            slice_check();
            if (S_ch.Length < ket - bra)
            {
                S_ch = current[bra..ket];
            }
            else
            {
                Array.Copy(current, bra, S_ch, 0, ket - bra);
            }
            LS_ch = ket - bra;
            limit_backward = v_12;
            if (!(eq_s_b(new ReadOnlySpan<char>(S_ch, 0, LS_ch))))
            {
                goto lab9_9;
            }
            slice_del();
        }
        lab9_9: ;
        cursor = limit - v_11;
        ket = cursor;
        if (!(eq_s_b("'")))
        {
            return false;
        }
        bra = cursor;
        slice_del();
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is DanishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(DanishStemmer).FullName!.GetHashCode();
    }
}
