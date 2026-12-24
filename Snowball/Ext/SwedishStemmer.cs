// Generated from swedish.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class SwedishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("fab", -1, -1),
        new Among("h", -1, -1),
        new Among("pak", -1, -1),
        new Among("rak", -1, -1),
        new Among("stak", -1, -1),
        new Among("kom", -1, -1),
        new Among("iet", -1, -1),
        new Among("cit", -1, -1),
        new Among("dit", -1, -1),
        new Among("alit", -1, -1),
        new Among("ilit", -1, -1),
        new Among("mit", -1, -1),
        new Among("nit", -1, -1),
        new Among("pit", -1, -1),
        new Among("rit", -1, -1),
        new Among("sit", -1, -1),
        new Among("tit", -1, -1),
        new Among("uit", -1, -1),
        new Among("ivit", -1, -1),
        new Among("kvit", -1, -1),
        new Among("xit", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("a", -1, -1),
        new Among("arna", 0, -1),
        new Among("erna", 0, -1),
        new Among("heterna", 2, -1),
        new Among("orna", 0, -1),
        new Among("ad", -1, -1),
        new Among("e", -1, -1),
        new Among("ade", 6, -1),
        new Among("ande", 6, -1),
        new Among("arne", 6, -1),
        new Among("are", 6, -1),
        new Among("aste", 6, -1),
        new Among("en", -1, -1),
        new Among("anden", 12, -1),
        new Among("aren", 12, -1),
        new Among("heten", 12, -1),
        new Among("ern", -1, -1),
        new Among("ar", -1, -1),
        new Among("er", -1, -1),
        new Among("heter", 18, -1),
        new Among("or", -1, -1),
        new Among("s", -1, 1),
        new Among("as", 21, -1),
        new Among("arnas", 22, -1),
        new Among("ernas", 22, -1),
        new Among("ornas", 22, -1),
        new Among("es", 21, -1),
        new Among("ades", 26, -1),
        new Among("andes", 26, -1),
        new Among("ens", 21, -1),
        new Among("arens", 29, -1),
        new Among("hetens", 29, -1),
        new Among("erns", 21, -1),
        new Among("at", -1, -1),
        new Among("et", -1, 2),
        new Among("andet", 34, -1),
        new Among("het", 34, -1),
        new Among("ast", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("dd", -1, -1),
        new Among("gd", -1, -1),
        new Among("nn", -1, -1),
        new Among("dt", -1, -1),
        new Among("gt", -1, -1),
        new Among("kt", -1, -1),
        new Among("tt", -1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("ig", -1, 1),
        new Among("lig", 0, 1),
        new Among("els", -1, 1),
        new Among("fullt", -1, 3),
        new Among("\u00F6st", -1, 2)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)24, (char)0, (char)32
    };

    private static readonly char[] g_s_ending = { (char)119, (char)127, (char)149 };

    private static readonly char[] g_ost_ending = { (char)173, (char)58 };

    private bool r_et_condition()
    {
        int v_1 = limit - cursor;
        if (!(out_grouping_b(g_v, 97, 246)))
        {
            return false;
        }
        if (!(in_grouping_b(g_v, 97, 246)))
        {
            return false;
        }
        if (cursor <= limit_backward)
        {
            return false;
        }
        cursor = limit - v_1;
        {
            int v_2 = limit - cursor;
            {
                if (find_among_b(a_0) == 0)
                {
                    goto lab0_0;
                }
                return false;
            }
            lab0_0: ;
            cursor = limit - v_2;
        }
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        int I_x;
        int I_p1;
        int v_1 = cursor;
        {
            I_p1 = limit;
            int v_2 = cursor;
            {
                int c = cursor + 3;
                if (c > limit)
                {
                    goto lab0_0;
                }
                cursor = c;
            }
            I_x = cursor;
            cursor = v_2;
            if (!go_out_grouping(g_v, 97, 246))
            {
                goto lab0_0;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 246))
            {
                goto lab0_0;
            }
            cursor++;
            I_p1 = cursor;
            {
                if (I_p1 >= I_x)
                {
                    goto lab1_1;
                }
                I_p1 = I_x;
            }
            lab1_1: ;
        }
        lab0_0: ;
        cursor = v_1;
        limit_backward = cursor;
        cursor = limit;
        int v_3 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab2_2;
            }
            int v_4 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_1);
            if (among_var == 0)
            {
                limit_backward = v_4;
                goto lab2_2;
            }
            bra = cursor;
            limit_backward = v_4;
            switch (among_var)
            {
                case 1:
                    {
                        int v_5 = limit - cursor;
                        {
                            if (!(eq_s_b("et")))
                            {
                                goto lab4_4;
                            }
                            if (!r_et_condition())
                            {
                                goto lab4_4;
                            }
                            bra = cursor;
                            goto lab3_3;
                        }
                        lab4_4: ;
                        cursor = limit - v_5;
                        if (!(in_grouping_b(g_s_ending, 98, 121)))
                        {
                            goto lab2_2;
                        }
                    }
                    lab3_3: ;
                    break;
                case 2:
                    if (!r_et_condition())
                    {
                        goto lab2_2;
                    }
                    break;
            }
            slice_del();
        }
        lab2_2: ;
        cursor = limit - v_3;
        int v_6 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab5_5;
            }
            int v_7 = limit_backward;
            limit_backward = I_p1;
            int v_8 = limit - cursor;
            if (find_among_b(a_2) == 0)
            {
                limit_backward = v_7;
                goto lab5_5;
            }
            cursor = limit - v_8;
            ket = cursor;
            if (cursor <= limit_backward)
            {
                limit_backward = v_7;
                goto lab5_5;
            }
            cursor--;
            bra = cursor;
            slice_del();
            limit_backward = v_7;
        }
        lab5_5: ;
        cursor = limit - v_6;
        int v_9 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab6_6;
            }
            int v_10 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_3);
            if (among_var == 0)
            {
                limit_backward = v_10;
                goto lab6_6;
            }
            bra = cursor;
            limit_backward = v_10;
            switch (among_var)
            {
                case 1:
                    slice_del();
                    break;
                case 2:
                    if (!(in_grouping_b(g_ost_ending, 105, 118)))
                    {
                        goto lab6_6;
                    }
                    slice_from("\u00F6s");
                    break;
                case 3:
                    slice_from("full");
                    break;
            }
        }
        lab6_6: ;
        cursor = limit - v_9;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is SwedishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(SwedishStemmer).FullName!.GetHashCode();
    }
}
