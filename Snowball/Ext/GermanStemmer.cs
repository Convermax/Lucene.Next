// Generated from german.sbl by Snowball 3.0.0 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class GermanStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("", -1, 5),
        new Among("ae", 0, 2),
        new Among("oe", 0, 3),
        new Among("qu", 0, -1),
        new Among("ue", 0, 4),
        new Among("\u00DF", 0, 1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("", -1, 5),
        new Among("U", 0, 2),
        new Among("Y", 0, 1),
        new Among("\u00E4", 0, 3),
        new Among("\u00F6", 0, 4),
        new Among("\u00FC", 0, 2)
    };

    private static readonly Among[] a_2 =
    {
        new Among("e", -1, 3),
        new Among("em", -1, 1),
        new Among("en", -1, 3),
        new Among("erinnen", 2, 2),
        new Among("erin", -1, 2),
        new Among("ln", -1, 5),
        new Among("ern", -1, 2),
        new Among("er", -1, 2),
        new Among("s", -1, 4),
        new Among("es", 8, 3),
        new Among("lns", 8, 5)
    };

    private static readonly Among[] a_3 =
    {
        new Among("tick", -1, -1),
        new Among("plan", -1, -1),
        new Among("geordn", -1, -1),
        new Among("intern", -1, -1),
        new Among("tr", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("en", -1, 1),
        new Among("er", -1, 1),
        new Among("et", -1, 3),
        new Among("st", -1, 2),
        new Among("est", 3, 1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("ig", -1, 1),
        new Among("lich", -1, 1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("end", -1, 1),
        new Among("ig", -1, 2),
        new Among("ung", -1, 1),
        new Among("lich", -1, 3),
        new Among("isch", -1, 2),
        new Among("ik", -1, 2),
        new Among("heit", -1, 3),
        new Among("keit", -1, 4)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)32, (char)8
    };

    private static readonly char[] g_et_ending =
    {
        (char)1, (char)128, (char)198, (char)227, (char)32, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)0, (char)128
    };

    private static readonly char[] g_s_ending = { (char)117, (char)30, (char)5 };

    private static readonly char[] g_st_ending = { (char)117, (char)30, (char)4 };
    private int I_p2;
    private int I_p1;

    private bool r_prelude()
    {
        int among_var;
        int v_1 = cursor;
        while (true)
        {
            int v_2 = cursor;
            {
                while (true)
                {
                    int v_3 = cursor;
                    {
                        if (!(in_grouping(g_v, 97, 252)))
                        {
                            goto lab2_2;
                        }
                        bra = cursor;
                        {
                            int v_4 = cursor;
                            {
                                if (!(eq_s("u")))
                                {
                                    goto lab4_4;
                                }
                                ket = cursor;
                                if (!(in_grouping(g_v, 97, 252)))
                                {
                                    goto lab4_4;
                                }
                                slice_from("U");
                                goto lab3_3;
                            }
                            lab4_4: ;
                            cursor = v_4;
                            if (!(eq_s("y")))
                            {
                                goto lab2_2;
                            }
                            ket = cursor;
                            if (!(in_grouping(g_v, 97, 252)))
                            {
                                goto lab2_2;
                            }
                            slice_from("Y");
                        }
                        lab3_3: ;
                        cursor = v_3;
                        goto golab1_1;
                    }
                    lab2_2: ;
                    cursor = v_3;
                    if (cursor >= limit)
                    {
                        goto lab0_0;
                    }
                    cursor++;
                }
                golab1_1: ;
                continue;
            }
            lab0_0: ;
            cursor = v_2;
            break;
        }
        cursor = v_1;
        while (true)
        {
            int v_5 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_0);
                ket = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_from("ss");
                        break;
                    case 2:
                        slice_from("\u00E4");
                        break;
                    case 3:
                        slice_from("\u00F6");
                        break;
                    case 4:
                        slice_from("\u00FC");
                        break;
                    case 5:
                        if (cursor >= limit)
                        {
                            goto lab5_5;
                        }
                        cursor++;
                        break;
                }
                continue;
            }
            lab5_5: ;
            cursor = v_5;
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
        if (!go_out_grouping(g_v, 97, 252))
        {
            return false;
        }
        cursor++;
        if (!go_in_grouping(g_v, 97, 252))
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
        if (!go_out_grouping(g_v, 97, 252))
        {
            return false;
        }
        cursor++;
        if (!go_in_grouping(g_v, 97, 252))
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
                        slice_from("u");
                        break;
                    case 3:
                        slice_from("a");
                        break;
                    case 4:
                        slice_from("o");
                        break;
                    case 5:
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

    private bool r_standard_suffix()
    {
        int among_var;
        int v_1 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_2);
            if (among_var == 0)
            {
                goto lab0_0;
            }
            bra = cursor;
            if (!r_R1())
            {
                goto lab0_0;
            }
            switch (among_var)
            {
                case 1:
                    {
                        int v_2 = limit - cursor;
                        {
                            if (!(eq_s_b("syst")))
                            {
                                goto lab1_1;
                            }
                            goto lab0_0;
                        }
                        lab1_1: ;
                        cursor = limit - v_2;
                    }
                    slice_del();
                    break;
                case 2:
                    slice_del();
                    break;
                case 3:
                    slice_del();
                    int v_3 = limit - cursor;
                    {
                        ket = cursor;
                        if (!(eq_s_b("s")))
                        {
                            cursor = limit - v_3;
                            goto lab2_2;
                        }
                        bra = cursor;
                        if (!(eq_s_b("nis")))
                        {
                            cursor = limit - v_3;
                            goto lab2_2;
                        }
                        slice_del();
                    }
                    lab2_2: ;
                    break;
                case 4:
                    if (!(in_grouping_b(g_s_ending, 98, 116)))
                    {
                        goto lab0_0;
                    }
                    slice_del();
                    break;
                case 5:
                    slice_from("l");
                    break;
            }
        }
        lab0_0: ;
        cursor = limit - v_1;
        int v_4 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_4);
            if (among_var == 0)
            {
                goto lab3_3;
            }
            bra = cursor;
            if (!r_R1())
            {
                goto lab3_3;
            }
            switch (among_var)
            {
                case 1:
                    slice_del();
                    break;
                case 2:
                    if (!(in_grouping_b(g_st_ending, 98, 116)))
                    {
                        goto lab3_3;
                    }
                    {
                        int c = cursor - 3;
                        if (c < limit_backward)
                        {
                            goto lab3_3;
                        }
                        cursor = c;
                    }
                    slice_del();
                    break;
                case 3:
                    int v_5 = limit - cursor;
                    if (!(in_grouping_b(g_et_ending, 85, 228)))
                    {
                        goto lab3_3;
                    }
                    cursor = limit - v_5;
                    {
                        int v_6 = limit - cursor;
                        {
                            if (find_among_b(a_3) == 0)
                            {
                                goto lab4_4;
                            }
                            goto lab3_3;
                        }
                        lab4_4: ;
                        cursor = limit - v_6;
                    }
                    slice_del();
                    break;
            }
        }
        lab3_3: ;
        cursor = limit - v_4;
        int v_7 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_6);
            if (among_var == 0)
            {
                goto lab5_5;
            }
            bra = cursor;
            if (!r_R2())
            {
                goto lab5_5;
            }
            switch (among_var)
            {
                case 1:
                    slice_del();
                    int v_8 = limit - cursor;
                    {
                        ket = cursor;
                        if (!(eq_s_b("ig")))
                        {
                            cursor = limit - v_8;
                            goto lab6_6;
                        }
                        bra = cursor;
                        {
                            int v_9 = limit - cursor;
                            {
                                if (!(eq_s_b("e")))
                                {
                                    goto lab7_7;
                                }
                                cursor = limit - v_8;
                                goto lab6_6;
                            }
                            lab7_7: ;
                            cursor = limit - v_9;
                        }
                        if (!r_R2())
                        {
                            cursor = limit - v_8;
                            goto lab6_6;
                        }
                        slice_del();
                    }
                    lab6_6: ;
                    break;
                case 2:
                    {
                        int v_10 = limit - cursor;
                        {
                            if (!(eq_s_b("e")))
                            {
                                goto lab8_8;
                            }
                            goto lab5_5;
                        }
                        lab8_8: ;
                        cursor = limit - v_10;
                    }
                    slice_del();
                    break;
                case 3:
                    slice_del();
                    int v_11 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_12 = limit - cursor;
                            {
                                if (!(eq_s_b("er")))
                                {
                                    goto lab11_11;
                                }
                                goto lab10_10;
                            }
                            lab11_11: ;
                            cursor = limit - v_12;
                            if (!(eq_s_b("en")))
                            {
                                cursor = limit - v_11;
                                goto lab9_9;
                            }
                        }
                        lab10_10: ;
                        bra = cursor;
                        if (!r_R1())
                        {
                            cursor = limit - v_11;
                            goto lab9_9;
                        }
                        slice_del();
                    }
                    lab9_9: ;
                    break;
                case 4:
                    slice_del();
                    int v_13 = limit - cursor;
                    {
                        ket = cursor;
                        if (find_among_b(a_5) == 0)
                        {
                            cursor = limit - v_13;
                            goto lab12_12;
                        }
                        bra = cursor;
                        if (!r_R2())
                        {
                            cursor = limit - v_13;
                            goto lab12_12;
                        }
                        slice_del();
                    }
                    lab12_12: ;
                    break;
            }
        }
        lab5_5: ;
        cursor = limit - v_7;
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
        return o is GermanStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(GermanStemmer).FullName!.GetHashCode();
    }
}
