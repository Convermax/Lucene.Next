// Generated from dutch_porter.sbl by Snowball 3.0.0 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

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
    private int I_p2;
    private int I_p1;
    private bool B_e_found;

    private bool r_prelude()
    {
        int among_var;
        int v_1 = cursor;
        while (true)
        {
            int v_2 = cursor;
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
                            goto lab0_0;
                        }
                        cursor++;
                        break;
                }
                continue;
            }
            lab0_0: ;
            cursor = v_2;
            break;
        }
        cursor = v_1;
        int v_3 = cursor;
        {
            bra = cursor;
            if (!(eq_s("y")))
            {
                cursor = v_3;
                goto lab1_1;
            }
            ket = cursor;
            slice_from("Y");
        }
        lab1_1: ;
        while (true)
        {
            int v_4 = cursor;
            {
                if (!go_out_grouping(g_v, 97, 232))
                {
                    goto lab2_2;
                }
                cursor++;
                int v_5 = cursor;
                {
                    bra = cursor;
                    {
                        int v_6 = cursor;
                        {
                            if (!(eq_s("i")))
                            {
                                goto lab5_5;
                            }
                            ket = cursor;
                            int v_7 = cursor;
                            {
                                if (!(in_grouping(g_v, 97, 232)))
                                {
                                    goto lab6_6;
                                }
                                slice_from("I");
                            }
                            lab6_6: ;
                            cursor = v_7;
                            goto lab4_4;
                        }
                        lab5_5: ;
                        cursor = v_6;
                        if (!(eq_s("y")))
                        {
                            cursor = v_5;
                            goto lab3_3;
                        }
                        ket = cursor;
                        slice_from("Y");
                    }
                    lab4_4: ;
                }
                lab3_3: ;
                continue;
            }
            lab2_2: ;
            cursor = v_4;
            break;
        }
        return true;
    }

    private bool r_mark_regions()
    {
        int I_x;
        I_p1 = limit;
        I_p2 = limit;
        int v_1 = cursor;
        {
            int c = cursor + 3;
            if (c > limit)
            {
                return false;
            }
            cursor = c;
        }
        I_x = cursor;
        cursor = v_1;
        if (!go_out_grouping(g_v, 97, 232))
        {
            return false;
        }
        cursor++;
        if (!go_in_grouping(g_v, 97, 232))
        {
            return false;
        }
        cursor++;
        I_p1 = cursor;
        {
            if (I_p1 >= I_x)
            {
                goto lab0_0;
            }
            I_p1 = I_x;
        }
        lab0_0: ;
        if (!go_out_grouping(g_v, 97, 232))
        {
            return false;
        }
        cursor++;
        if (!go_in_grouping(g_v, 97, 232))
        {
            return false;
        }
        cursor++;
        I_p2 = cursor;
        return true;
    }

    private bool r_postlude()
    {
        int among_var;
        while (true)
        {
            int v_1 = cursor;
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
                            goto lab0_0;
                        }
                        cursor++;
                        break;
                }
                continue;
            }
            lab0_0: ;
            cursor = v_1;
            break;
        }
        return true;
    }

    private bool r_R1()
    {
        return I_p1 <= cursor;
    }

    private bool r_R2()
    {
        return I_p2 <= cursor;
    }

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
        if (!r_R1())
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
        if (!r_R1())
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
            int v_2 = limit - cursor;
            {
                if (!(eq_s_b("gem")))
                {
                    goto lab0_0;
                }
                return false;
            }
            lab0_0: ;
            cursor = limit - v_2;
        }
        slice_del();
        return r_undouble();
    }

    private bool r_standard_suffix()
    {
        int among_var;
        int v_1 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_3);
            if (among_var == 0)
            {
                goto lab0_0;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    if (!r_R1())
                    {
                        goto lab0_0;
                    }
                    slice_from("heid");
                    break;
                case 2:
                    if (!r_en_ending())
                    {
                        goto lab0_0;
                    }
                    break;
                case 3:
                    if (!r_R1())
                    {
                        goto lab0_0;
                    }
                    if (!(out_grouping_b(g_v_j, 97, 232)))
                    {
                        goto lab0_0;
                    }
                    slice_del();
                    break;
            }
        }
        lab0_0: ;
        cursor = limit - v_1;
        int v_2 = limit - cursor;
        r_e_ending();
        cursor = limit - v_2;
        int v_3 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("heid")))
            {
                goto lab1_1;
            }
            bra = cursor;
            if (!r_R2())
            {
                goto lab1_1;
            }
            {
                int v_4 = limit - cursor;
                {
                    if (!(eq_s_b("c")))
                    {
                        goto lab2_2;
                    }
                    goto lab1_1;
                }
                lab2_2: ;
                cursor = limit - v_4;
            }
            slice_del();
            ket = cursor;
            if (!(eq_s_b("en")))
            {
                goto lab1_1;
            }
            bra = cursor;
            if (!r_en_ending())
            {
                goto lab1_1;
            }
        }
        lab1_1: ;
        cursor = limit - v_3;
        int v_5 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_4);
            if (among_var == 0)
            {
                goto lab3_3;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    if (!r_R2())
                    {
                        goto lab3_3;
                    }
                    slice_del();
                    {
                        int v_6 = limit - cursor;
                        {
                            ket = cursor;
                            if (!(eq_s_b("ig")))
                            {
                                goto lab5_5;
                            }
                            bra = cursor;
                            if (!r_R2())
                            {
                                goto lab5_5;
                            }
                            {
                                int v_7 = limit - cursor;
                                {
                                    if (!(eq_s_b("e")))
                                    {
                                        goto lab6_6;
                                    }
                                    goto lab5_5;
                                }
                                lab6_6: ;
                                cursor = limit - v_7;
                            }
                            slice_del();
                            goto lab4_4;
                        }
                        lab5_5: ;
                        cursor = limit - v_6;
                        if (!r_undouble())
                        {
                            goto lab3_3;
                        }
                    }
                    lab4_4: ;
                    break;
                case 2:
                    if (!r_R2())
                    {
                        goto lab3_3;
                    }
                    {
                        int v_8 = limit - cursor;
                        {
                            if (!(eq_s_b("e")))
                            {
                                goto lab7_7;
                            }
                            goto lab3_3;
                        }
                        lab7_7: ;
                        cursor = limit - v_8;
                    }
                    slice_del();
                    break;
                case 3:
                    if (!r_R2())
                    {
                        goto lab3_3;
                    }
                    slice_del();
                    if (!r_e_ending())
                    {
                        goto lab3_3;
                    }
                    break;
                case 4:
                    if (!r_R2())
                    {
                        goto lab3_3;
                    }
                    slice_del();
                    break;
                case 5:
                    if (!r_R2())
                    {
                        goto lab3_3;
                    }
                    if (!B_e_found)
                    {
                        goto lab3_3;
                    }
                    slice_del();
                    break;
            }
        }
        lab3_3: ;
        cursor = limit - v_5;
        int v_9 = limit - cursor;
        {
            if (!(out_grouping_b(g_v_I, 73, 232)))
            {
                goto lab8_8;
            }
            int v_10 = limit - cursor;
            if (find_among_b(a_5) == 0)
            {
                goto lab8_8;
            }
            if (!(out_grouping_b(g_v, 97, 232)))
            {
                goto lab8_8;
            }
            cursor = limit - v_10;
            ket = cursor;
            if (cursor <= limit_backward)
            {
                goto lab8_8;
            }
            cursor--;
            bra = cursor;
            slice_del();
        }
        lab8_8: ;
        cursor = limit - v_9;
        return true;
    }

    public override bool Stem()
    {
        int v_1 = cursor;
        r_prelude();
        cursor = v_1;
        int v_2 = cursor;
        r_mark_regions();
        cursor = v_2;
        limit_backward = cursor;
        cursor = limit;
        r_standard_suffix();
        cursor = limit_backward;
        int v_3 = cursor;
        r_postlude();
        cursor = v_3;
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
