// Generated from dutch_porter.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class Dutch_porterStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("", -1, 6),
        new Among("\u00E1", 0, 1),
        new Among("\u00E4", 0, 1),
        new Among("\u00E9", 0, 2),
        new Among("\u00EB", 0, 2),
        new Among("\u00ED", 0, 3),
        new Among("\u00EF", 0, 3),
        new Among("\u00F3", 0, 4),
        new Among("\u00F6", 0, 4),
        new Among("\u00FA", 0, 5),
        new Among("\u00FC", 0, 5)
    };

    private static readonly Among[] a_1 =
    {
        new Among("", -1, 3),
        new Among("I", 0, 2),
        new Among("Y", 0, 1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("dd", -1, -1),
        new Among("kk", -1, -1),
        new Among("tt", -1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("ene", -1, 2),
        new Among("se", -1, 3),
        new Among("en", -1, 2),
        new Among("heden", 2, 1),
        new Among("s", -1, 3)
    };

    private static readonly Among[] a_4 =
    {
        new Among("end", -1, 1),
        new Among("ig", -1, 2),
        new Among("ing", -1, 1),
        new Among("lijk", -1, 3),
        new Among("baar", -1, 4),
        new Among("bar", -1, 5)
    };

    private static readonly Among[] a_5 =
    {
        new Among("aa", -1, -1),
        new Among("ee", -1, -1),
        new Among("oo", -1, -1),
        new Among("uu", -1, -1)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)128
    };

    private static readonly char[] g_v_I =
    {
        (char)1, (char)0, (char)0, (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)128
    };

    private static readonly char[] g_v_j =
    {
        (char)17, (char)67, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)128
    };
    private int I_p1;
    private bool B_e_found;

    private bool r_undouble()
    {
        int v_1 = limit - cursor;
        if (find_among_b(a_2) == 0)
        {
            return false;
        }
        cursor = limit - v_1;
        ket = cursor;
        if (cursor <= limit_backward)
        {
            return false;
        }
        cursor--;
        bra = cursor;
        slice_del();
        return true;
    }

    private bool r_e_ending()
    {
        B_e_found = false;
        ket = cursor;
        if (!(eq_s_b("e")))
        {
            return false;
        }
        bra = cursor;
        if (I_p1 > cursor)
        {
            return false;
        }
        int v_1 = limit - cursor;
        if (!(out_grouping_b(g_v, 97, 232)))
        {
            return false;
        }
        cursor = limit - v_1;
        slice_del();
        B_e_found = true;
        return r_undouble();
    }

    private bool r_en_ending()
    {
        if (I_p1 > cursor)
        {
            return false;
        }
        int v_1 = limit - cursor;
        if (!(out_grouping_b(g_v, 97, 232)))
        {
            return false;
        }
        cursor = limit - v_1;
        {
            if (!(eq_s_b("gem")))
            {
                goto lab0_0;
            }
            return false;
        }
        lab0_0: ;
        slice_del();
        return r_undouble();
    }

    public override bool Stem()
    {
        int among_var;
        int I_x;
        int I_p2;
        int v_1 = cursor;
        {
            int v_2 = cursor;
            while (true)
            {
                int v_3 = cursor;
                {
                    bra = cursor;
                    among_var = find_among(a_0);
                    ket = cursor;
                    switch (among_var)
                    {
                        case 1:
                            slice_from("a");
                            break;
                        case 2:
                            slice_from("e");
                            break;
                        case 3:
                            slice_from("i");
                            break;
                        case 4:
                            slice_from("o");
                            break;
                        case 5:
                            slice_from("u");
                            break;
                        case 6:
                            if (cursor >= limit)
                            {
                                goto lab1_1;
                            }
                            cursor++;
                            break;
                    }
                    continue;
                }
                lab1_1: ;
                cursor = v_3;
                break;
            }
            cursor = v_2;
            int v_4 = cursor;
            {
                bra = cursor;
                if (!(eq_s("y")))
                {
                    cursor = v_4;
                    goto lab2_2;
                }
                ket = cursor;
                slice_from("Y");
            }
            lab2_2: ;
            while (true)
            {
                int v_5 = cursor;
                {
                    if (!go_out_grouping(g_v, 97, 232))
                    {
                        goto lab3_3;
                    }
                    cursor++;
                    int v_6 = cursor;
                    {
                        bra = cursor;
                        {
                            int v_7 = cursor;
                            {
                                if (!(eq_s("i")))
                                {
                                    goto lab6_6;
                                }
                                ket = cursor;
                                int v_8 = cursor;
                                {
                                    if (!(in_grouping(g_v, 97, 232)))
                                    {
                                        goto lab7_7;
                                    }
                                    slice_from("I");
                                }
                                lab7_7: ;
                                cursor = v_8;
                                goto lab5_5;
                            }
                            lab6_6: ;
                            cursor = v_7;
                            if (!(eq_s("y")))
                            {
                                cursor = v_6;
                                goto lab4_4;
                            }
                            ket = cursor;
                            slice_from("Y");
                        }
                        lab5_5: ;
                    }
                    lab4_4: ;
                    continue;
                }
                lab3_3: ;
                cursor = v_5;
                break;
            }
        }
        cursor = v_1;
        int v_9 = cursor;
        {
            I_p1 = limit;
            I_p2 = limit;
            int v_10 = cursor;
            {
                int c = cursor + 3;
                if (c > limit)
                {
                    goto lab8_8;
                }
                cursor = c;
            }
            I_x = cursor;
            cursor = v_10;
            if (!go_out_grouping(g_v, 97, 232))
            {
                goto lab8_8;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 232))
            {
                goto lab8_8;
            }
            cursor++;
            I_p1 = cursor;
            {
                if (I_p1 >= I_x)
                {
                    goto lab9_9;
                }
                I_p1 = I_x;
            }
            lab9_9: ;
            if (!go_out_grouping(g_v, 97, 232))
            {
                goto lab8_8;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 232))
            {
                goto lab8_8;
            }
            cursor++;
            I_p2 = cursor;
        }
        lab8_8: ;
        cursor = v_9;
        limit_backward = cursor;
        cursor = limit;
        {
            int v_11 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_3);
                if (among_var == 0)
                {
                    goto lab11_11;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        if (I_p1 > cursor)
                        {
                            goto lab11_11;
                        }
                        slice_from("heid");
                        break;
                    case 2:
                        if (!r_en_ending())
                        {
                            goto lab11_11;
                        }
                        break;
                    case 3:
                        if (I_p1 > cursor)
                        {
                            goto lab11_11;
                        }
                        if (!(out_grouping_b(g_v_j, 97, 232)))
                        {
                            goto lab11_11;
                        }
                        slice_del();
                        break;
                }
            }
            lab11_11: ;
            cursor = limit - v_11;
            int v_12 = limit - cursor;
            r_e_ending();
            cursor = limit - v_12;
            int v_13 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("heid")))
                {
                    goto lab12_12;
                }
                bra = cursor;
                if (I_p2 > cursor)
                {
                    goto lab12_12;
                }
                {
                    if (!(eq_s_b("c")))
                    {
                        goto lab13_13;
                    }
                    goto lab12_12;
                }
                lab13_13: ;
                slice_del();
                ket = cursor;
                if (!(eq_s_b("en")))
                {
                    goto lab12_12;
                }
                bra = cursor;
                if (!r_en_ending())
                {
                    goto lab12_12;
                }
            }
            lab12_12: ;
            cursor = limit - v_13;
            int v_14 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_4);
                if (among_var == 0)
                {
                    goto lab14_14;
                }
                bra = cursor;
                if (I_p2 > cursor)
                {
                    goto lab14_14;
                }
                switch (among_var)
                {
                    case 1:
                        slice_del();
                        {
                            int v_15 = limit - cursor;
                            {
                                ket = cursor;
                                if (!(eq_s_b("ig")))
                                {
                                    goto lab16_16;
                                }
                                bra = cursor;
                                if (I_p2 > cursor)
                                {
                                    goto lab16_16;
                                }
                                {
                                    if (!(eq_s_b("e")))
                                    {
                                        goto lab17_17;
                                    }
                                    goto lab16_16;
                                }
                                lab17_17: ;
                                slice_del();
                                goto lab15_15;
                            }
                            lab16_16: ;
                            cursor = limit - v_15;
                            if (!r_undouble())
                            {
                                goto lab14_14;
                            }
                        }
                        lab15_15: ;
                        break;
                    case 2:
                        {
                            if (!(eq_s_b("e")))
                            {
                                goto lab18_18;
                            }
                            goto lab14_14;
                        }
                        lab18_18: ;
                        slice_del();
                        break;
                    case 3:
                        slice_del();
                        if (!r_e_ending())
                        {
                            goto lab14_14;
                        }
                        break;
                    case 4:
                        slice_del();
                        break;
                    case 5:
                        if (!B_e_found)
                        {
                            goto lab14_14;
                        }
                        slice_del();
                        break;
                }
            }
            lab14_14: ;
            cursor = limit - v_14;
            int v_16 = limit - cursor;
            {
                if (!(out_grouping_b(g_v_I, 73, 232)))
                {
                    goto lab19_19;
                }
                int v_17 = limit - cursor;
                if (find_among_b(a_5) == 0)
                {
                    goto lab19_19;
                }
                if (!(out_grouping_b(g_v, 97, 232)))
                {
                    goto lab19_19;
                }
                cursor = limit - v_17;
                ket = cursor;
                if (cursor <= limit_backward)
                {
                    goto lab19_19;
                }
                cursor--;
                bra = cursor;
                slice_del();
            }
            lab19_19: ;
            cursor = limit - v_16;
        }
        cursor = limit_backward;
        int v_18 = cursor;
        {
            while (true)
            {
                int v_19 = cursor;
                {
                    bra = cursor;
                    among_var = find_among(a_1);
                    ket = cursor;
                    switch (among_var)
                    {
                        case 1:
                            slice_from("y");
                            break;
                        case 2:
                            slice_from("i");
                            break;
                        case 3:
                            if (cursor >= limit)
                            {
                                goto lab21_21;
                            }
                            cursor++;
                            break;
                    }
                    continue;
                }
                lab21_21: ;
                cursor = v_19;
                break;
            }
        }
        cursor = v_18;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is Dutch_porterStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(Dutch_porterStemmer).FullName!.GetHashCode();
    }
}
