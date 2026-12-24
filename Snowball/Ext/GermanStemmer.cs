// Generated from german.sbl by Snowball 3.2.1 - https://snowballstem.org/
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
        new Among("en", -1, -1),
        new Among("er", -1, -1),
        new Among("et", -1, 2),
        new Among("st", -1, 1),
        new Among("est", 3, -1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("ig", -1, -1),
        new Among("lich", -1, -1)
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

    private static readonly Among[] a_7 =
    {
        new Among("'", -1, -1),
        new Among("'sch", -1, -1),
        new Among("'s", -1, -1)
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

    public override bool Stem()
    {
        int among_var;
        int I_x;
        int I_p2;
        int I_p1;
        int v_1 = cursor;
        {
            int v_2 = cursor;
            while (true)
            {
                int v_3 = cursor;
                {
                    while (true)
                    {
                        int v_4 = cursor;
                        {
                            if (!(in_grouping(g_v, 97, 252)))
                            {
                                goto lab3_3;
                            }
                            bra = cursor;
                            {
                                int v_5 = cursor;
                                {
                                    if (!(eq_s("u")))
                                    {
                                        goto lab5_5;
                                    }
                                    ket = cursor;
                                    if (!(in_grouping(g_v, 97, 252)))
                                    {
                                        goto lab5_5;
                                    }
                                    slice_from("U");
                                    goto lab4_4;
                                }
                                lab5_5: ;
                                cursor = v_5;
                                if (!(eq_s("y")))
                                {
                                    goto lab3_3;
                                }
                                ket = cursor;
                                if (!(in_grouping(g_v, 97, 252)))
                                {
                                    goto lab3_3;
                                }
                                slice_from("Y");
                            }
                            lab4_4: ;
                            cursor = v_4;
                            goto golab2_2;
                        }
                        lab3_3: ;
                        cursor = v_4;
                        if (cursor >= limit)
                        {
                            goto lab1_1;
                        }
                        cursor++;
                    }
                    golab2_2: ;
                    continue;
                }
                lab1_1: ;
                cursor = v_3;
                break;
            }
            cursor = v_2;
            while (true)
            {
                int v_6 = cursor;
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
                                goto lab6_6;
                            }
                            cursor++;
                            break;
                    }
                    continue;
                }
                lab6_6: ;
                cursor = v_6;
                break;
            }
        }
        cursor = v_1;
        int v_7 = cursor;
        {
            I_p1 = limit;
            I_p2 = limit;
            int v_8 = cursor;
            {
                int c = cursor + 3;
                if (c > limit)
                {
                    goto lab7_7;
                }
                cursor = c;
            }
            I_x = cursor;
            cursor = v_8;
            if (!go_out_grouping(g_v, 97, 252))
            {
                goto lab7_7;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 252))
            {
                goto lab7_7;
            }
            cursor++;
            I_p1 = cursor;
            {
                if (I_p1 >= I_x)
                {
                    goto lab8_8;
                }
                I_p1 = I_x;
            }
            lab8_8: ;
            if (!go_out_grouping(g_v, 97, 252))
            {
                goto lab7_7;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 252))
            {
                goto lab7_7;
            }
            cursor++;
            I_p2 = cursor;
        }
        lab7_7: ;
        cursor = v_7;
        limit_backward = cursor;
        cursor = limit;
        {
            int v_9 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_2);
                if (among_var == 0)
                {
                    goto lab10_10;
                }
                bra = cursor;
                if (I_p1 > cursor)
                {
                    goto lab10_10;
                }
                switch (among_var)
                {
                    case 1:
                        {
                            if (!(eq_s_b("syst")))
                            {
                                goto lab11_11;
                            }
                            goto lab10_10;
                        }
                        lab11_11: ;
                        slice_del();
                        break;
                    case 2:
                        slice_del();
                        break;
                    case 3:
                        slice_del();
                        int v_10 = limit - cursor;
                        {
                            ket = cursor;
                            if (!(eq_s_b("s")))
                            {
                                cursor = limit - v_10;
                                goto lab12_12;
                            }
                            bra = cursor;
                            if (!(eq_s_b("nis")))
                            {
                                cursor = limit - v_10;
                                goto lab12_12;
                            }
                            slice_del();
                        }
                        lab12_12: ;
                        break;
                    case 4:
                        if (!(in_grouping_b(g_s_ending, 98, 116)))
                        {
                            goto lab10_10;
                        }
                        slice_del();
                        break;
                    case 5:
                        slice_from("l");
                        break;
                }
            }
            lab10_10: ;
            cursor = limit - v_9;
            int v_11 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_4);
                if (among_var == 0)
                {
                    goto lab13_13;
                }
                bra = cursor;
                if (I_p1 > cursor)
                {
                    goto lab13_13;
                }
                switch (among_var)
                {
                    case 1:
                        if (!(in_grouping_b(g_st_ending, 98, 116)))
                        {
                            goto lab13_13;
                        }
                        {
                            int c = cursor - 3;
                            if (c < limit_backward)
                            {
                                goto lab13_13;
                            }
                            cursor = c;
                        }
                        break;
                    case 2:
                        int v_12 = limit - cursor;
                        if (!(in_grouping_b(g_et_ending, 85, 228)))
                        {
                            goto lab13_13;
                        }
                        cursor = limit - v_12;
                        {
                            int v_13 = limit - cursor;
                            {
                                if (find_among_b(a_3) == 0)
                                {
                                    goto lab14_14;
                                }
                                goto lab13_13;
                            }
                            lab14_14: ;
                            cursor = limit - v_13;
                        }
                        break;
                }
                slice_del();
            }
            lab13_13: ;
            cursor = limit - v_11;
            int v_14 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_6);
                if (among_var == 0)
                {
                    goto lab15_15;
                }
                bra = cursor;
                if (I_p2 > cursor)
                {
                    goto lab15_15;
                }
                switch (among_var)
                {
                    case 1:
                        slice_del();
                        int v_15 = limit - cursor;
                        {
                            ket = cursor;
                            if (!(eq_s_b("ig")))
                            {
                                cursor = limit - v_15;
                                goto lab16_16;
                            }
                            bra = cursor;
                            {
                                if (!(eq_s_b("e")))
                                {
                                    goto lab17_17;
                                }
                                cursor = limit - v_15;
                                goto lab16_16;
                            }
                            lab17_17: ;
                            if (I_p2 > cursor)
                            {
                                cursor = limit - v_15;
                                goto lab16_16;
                            }
                            slice_del();
                        }
                        lab16_16: ;
                        break;
                    case 2:
                        {
                            if (!(eq_s_b("e")))
                            {
                                goto lab18_18;
                            }
                            goto lab15_15;
                        }
                        lab18_18: ;
                        slice_del();
                        break;
                    case 3:
                        slice_del();
                        int v_16 = limit - cursor;
                        {
                            ket = cursor;
                            {
                                {
                                    if (!(eq_s_b("er")))
                                    {
                                        goto lab21_21;
                                    }
                                    goto lab20_20;
                                }
                                lab21_21: ;
                                if (!(eq_s_b("en")))
                                {
                                    cursor = limit - v_16;
                                    goto lab19_19;
                                }
                            }
                            lab20_20: ;
                            bra = cursor;
                            if (I_p1 > cursor)
                            {
                                cursor = limit - v_16;
                                goto lab19_19;
                            }
                            slice_del();
                        }
                        lab19_19: ;
                        break;
                    case 4:
                        slice_del();
                        int v_17 = limit - cursor;
                        {
                            ket = cursor;
                            if (find_among_b(a_5) == 0)
                            {
                                cursor = limit - v_17;
                                goto lab22_22;
                            }
                            bra = cursor;
                            if (I_p2 > cursor)
                            {
                                cursor = limit - v_17;
                                goto lab22_22;
                            }
                            slice_del();
                        }
                        lab22_22: ;
                        break;
                }
            }
            lab15_15: ;
            cursor = limit - v_14;
            int v_18 = limit - cursor;
            {
                ket = cursor;
                if (find_among_b(a_7) == 0)
                {
                    goto lab23_23;
                }
                bra = cursor;
                if (cursor <= limit_backward)
                {
                    goto lab23_23;
                }
                cursor--;
                if (cursor <= limit_backward)
                {
                    goto lab23_23;
                }
                slice_del();
            }
            lab23_23: ;
            cursor = limit - v_18;
        }
        cursor = limit_backward;
        int v_19 = cursor;
        {
            while (true)
            {
                int v_20 = cursor;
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
                                goto lab25_25;
                            }
                            cursor++;
                            break;
                    }
                    continue;
                }
                lab25_25: ;
                cursor = v_20;
                break;
            }
        }
        cursor = v_19;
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
