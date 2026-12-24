// Generated from norwegian.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class NorwegianStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("", -1, 1),
        new Among("ind", 0, -1),
        new Among("kk", 0, -1),
        new Among("nk", 0, -1),
        new Among("amm", 0, -1),
        new Among("omm", 0, -1),
        new Among("kap", 0, -1),
        new Among("skap", 6, 1),
        new Among("pp", 0, -1),
        new Among("lt", 0, -1),
        new Among("ast", 0, -1),
        new Among("\u00F8st", 0, -1),
        new Among("v", 0, -1),
        new Among("hav", 12, 1),
        new Among("giv", 12, 1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("a", -1, 1),
        new Among("e", -1, 1),
        new Among("ede", 1, 1),
        new Among("ande", 1, 1),
        new Among("ende", 1, 1),
        new Among("ane", 1, 1),
        new Among("ene", 1, 1),
        new Among("hetene", 6, 1),
        new Among("erte", 1, 4),
        new Among("en", -1, 1),
        new Among("heten", 9, 1),
        new Among("ar", -1, 1),
        new Among("er", -1, 1),
        new Among("heter", 12, 1),
        new Among("s", -1, 3),
        new Among("as", 14, 1),
        new Among("es", 14, 1),
        new Among("edes", 16, 1),
        new Among("endes", 16, 1),
        new Among("enes", 16, 1),
        new Among("hetenes", 19, 1),
        new Among("ens", 14, 1),
        new Among("hetens", 21, 1),
        new Among("ers", 14, 2),
        new Among("ets", 14, 1),
        new Among("et", -1, 1),
        new Among("het", 25, 1),
        new Among("ert", -1, 4),
        new Among("ast", -1, 1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("dt", -1, -1),
        new Among("vt", -1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("leg", -1, -1),
        new Among("eleg", 0, -1),
        new Among("ig", -1, -1),
        new Among("eig", 2, -1),
        new Among("lig", 2, -1),
        new Among("elig", 4, -1),
        new Among("els", -1, -1),
        new Among("lov", -1, -1),
        new Among("elov", 7, -1),
        new Among("slov", 7, -1),
        new Among("hetslov", 9, -1)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)48, (char)2, (char)142
    };

    private static readonly char[] g_s_ending = { (char)119, (char)125, (char)148, (char)1 };

    public override bool Stem()
    {
        int among_var;
        int I_p1;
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
            among_var = find_among_b(a_1);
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
                    slice_del();
                    break;
                case 2:
                    among_var = find_among_b(a_0);
                    switch (among_var)
                    {
                        case 1:
                            slice_del();
                            break;
                    }
                    break;
                case 3:
                    {
                        int v_6 = limit - cursor;
                        {
                            if (!(in_grouping_b(g_s_ending, 98, 122)))
                            {
                                goto lab8_8;
                            }
                            goto lab7_7;
                        }
                        lab8_8: ;
                        cursor = limit - v_6;
                        {
                            if (!(eq_s_b("r")))
                            {
                                goto lab9_9;
                            }
                            {
                                if (!(eq_s_b("e")))
                                {
                                    goto lab10_10;
                                }
                                goto lab9_9;
                            }
                            lab10_10: ;
                            goto lab7_7;
                        }
                        lab9_9: ;
                        cursor = limit - v_6;
                        if (!(eq_s_b("k")))
                        {
                            goto lab6_6;
                        }
                        if (!(out_grouping_b(g_v, 97, 248)))
                        {
                            goto lab6_6;
                        }
                    }
                    lab7_7: ;
                    slice_del();
                    break;
                case 4:
                    slice_from("er");
                    break;
            }
        }
        lab6_6: ;
        cursor = limit - v_4;
        int v_7 = limit - cursor;
        {
            int v_8 = limit - cursor;
            if (cursor < I_p1)
            {
                goto lab11_11;
            }
            int v_9 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            if (find_among_b(a_2) == 0)
            {
                limit_backward = v_9;
                goto lab11_11;
            }
            bra = cursor;
            limit_backward = v_9;
            cursor = limit - v_8;
            if (cursor <= limit_backward)
            {
                goto lab11_11;
            }
            cursor--;
            bra = cursor;
            slice_del();
        }
        lab11_11: ;
        cursor = limit - v_7;
        int v_10 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab12_12;
            }
            int v_11 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            if (find_among_b(a_3) == 0)
            {
                limit_backward = v_11;
                goto lab12_12;
            }
            bra = cursor;
            limit_backward = v_11;
            slice_del();
        }
        lab12_12: ;
        cursor = limit - v_10;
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
        return o is NorwegianStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(NorwegianStemmer).FullName!.GetHashCode();
    }
}
