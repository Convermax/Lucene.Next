// Generated from russian.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class RussianStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("\u0432", -1, 1),
        new Among("\u0438\u0432", 0, -1),
        new Among("\u044B\u0432", 0, -1),
        new Among("\u0432\u0448\u0438", -1, 1),
        new Among("\u0438\u0432\u0448\u0438", 3, -1),
        new Among("\u044B\u0432\u0448\u0438", 3, -1),
        new Among("\u0432\u0448\u0438\u0441\u044C", -1, 1),
        new Among("\u0438\u0432\u0448\u0438\u0441\u044C", 6, -1),
        new Among("\u044B\u0432\u0448\u0438\u0441\u044C", 6, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("\u0435\u0435", -1, -1),
        new Among("\u0438\u0435", -1, -1),
        new Among("\u043E\u0435", -1, -1),
        new Among("\u044B\u0435", -1, -1),
        new Among("\u0438\u043C\u0438", -1, -1),
        new Among("\u044B\u043C\u0438", -1, -1),
        new Among("\u0435\u0439", -1, -1),
        new Among("\u0438\u0439", -1, -1),
        new Among("\u043E\u0439", -1, -1),
        new Among("\u044B\u0439", -1, -1),
        new Among("\u0435\u043C", -1, -1),
        new Among("\u0438\u043C", -1, -1),
        new Among("\u043E\u043C", -1, -1),
        new Among("\u044B\u043C", -1, -1),
        new Among("\u0435\u0433\u043E", -1, -1),
        new Among("\u043E\u0433\u043E", -1, -1),
        new Among("\u0435\u043C\u0443", -1, -1),
        new Among("\u043E\u043C\u0443", -1, -1),
        new Among("\u0438\u0445", -1, -1),
        new Among("\u044B\u0445", -1, -1),
        new Among("\u0435\u044E", -1, -1),
        new Among("\u043E\u044E", -1, -1),
        new Among("\u0443\u044E", -1, -1),
        new Among("\u044E\u044E", -1, -1),
        new Among("\u0430\u044F", -1, -1),
        new Among("\u044F\u044F", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("\u0435\u043C", -1, 1),
        new Among("\u043D\u043D", -1, 1),
        new Among("\u0432\u0448", -1, 1),
        new Among("\u0438\u0432\u0448", 2, -1),
        new Among("\u044B\u0432\u0448", 2, -1),
        new Among("\u0449", -1, 1),
        new Among("\u044E\u0449", 5, 1),
        new Among("\u0443\u044E\u0449", 6, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("\u0441\u044C", -1, -1),
        new Among("\u0441\u044F", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("\u043B\u0430", -1, 1),
        new Among("\u0438\u043B\u0430", 0, -1),
        new Among("\u044B\u043B\u0430", 0, -1),
        new Among("\u043D\u0430", -1, 1),
        new Among("\u0435\u043D\u0430", 3, -1),
        new Among("\u0435\u0442\u0435", -1, 1),
        new Among("\u0438\u0442\u0435", -1, -1),
        new Among("\u0439\u0442\u0435", -1, 1),
        new Among("\u0435\u0439\u0442\u0435", 7, -1),
        new Among("\u0443\u0439\u0442\u0435", 7, -1),
        new Among("\u043B\u0438", -1, 1),
        new Among("\u0438\u043B\u0438", 10, -1),
        new Among("\u044B\u043B\u0438", 10, -1),
        new Among("\u0439", -1, 1),
        new Among("\u0435\u0439", 13, -1),
        new Among("\u0443\u0439", 13, -1),
        new Among("\u043B", -1, 1),
        new Among("\u0438\u043B", 16, -1),
        new Among("\u044B\u043B", 16, -1),
        new Among("\u0435\u043C", -1, 1),
        new Among("\u0438\u043C", -1, -1),
        new Among("\u044B\u043C", -1, -1),
        new Among("\u043D", -1, 1),
        new Among("\u0435\u043D", 22, -1),
        new Among("\u043B\u043E", -1, 1),
        new Among("\u0438\u043B\u043E", 24, -1),
        new Among("\u044B\u043B\u043E", 24, -1),
        new Among("\u043D\u043E", -1, 1),
        new Among("\u0435\u043D\u043E", 27, -1),
        new Among("\u043D\u043D\u043E", 27, 1),
        new Among("\u0435\u0442", -1, 1),
        new Among("\u0443\u0435\u0442", 30, -1),
        new Among("\u0438\u0442", -1, -1),
        new Among("\u044B\u0442", -1, -1),
        new Among("\u044E\u0442", -1, 1),
        new Among("\u0443\u044E\u0442", 34, -1),
        new Among("\u044F\u0442", -1, -1),
        new Among("\u043D\u044B", -1, 1),
        new Among("\u0435\u043D\u044B", 37, -1),
        new Among("\u0442\u044C", -1, 1),
        new Among("\u0438\u0442\u044C", 39, -1),
        new Among("\u044B\u0442\u044C", 39, -1),
        new Among("\u0435\u0448\u044C", -1, 1),
        new Among("\u0438\u0448\u044C", -1, -1),
        new Among("\u044E", -1, -1),
        new Among("\u0443\u044E", 44, -1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("\u0430", -1, -1),
        new Among("\u0435\u0432", -1, -1),
        new Among("\u043E\u0432", -1, -1),
        new Among("\u0435", -1, -1),
        new Among("\u0438\u0435", 3, -1),
        new Among("\u044C\u0435", 3, -1),
        new Among("\u0438", -1, -1),
        new Among("\u0435\u0438", 6, -1),
        new Among("\u0438\u0438", 6, -1),
        new Among("\u0430\u043C\u0438", 6, -1),
        new Among("\u044F\u043C\u0438", 6, -1),
        new Among("\u0438\u044F\u043C\u0438", 10, -1),
        new Among("\u0439", -1, -1),
        new Among("\u0435\u0439", 12, -1),
        new Among("\u0438\u0435\u0439", 13, -1),
        new Among("\u0438\u0439", 12, -1),
        new Among("\u043E\u0439", 12, -1),
        new Among("\u0430\u043C", -1, -1),
        new Among("\u0435\u043C", -1, -1),
        new Among("\u0438\u0435\u043C", 18, -1),
        new Among("\u043E\u043C", -1, -1),
        new Among("\u044F\u043C", -1, -1),
        new Among("\u0438\u044F\u043C", 21, -1),
        new Among("\u043E", -1, -1),
        new Among("\u0443", -1, -1),
        new Among("\u0430\u0445", -1, -1),
        new Among("\u044F\u0445", -1, -1),
        new Among("\u0438\u044F\u0445", 26, -1),
        new Among("\u044B", -1, -1),
        new Among("\u044C", -1, -1),
        new Among("\u044E", -1, -1),
        new Among("\u0438\u044E", 30, -1),
        new Among("\u044C\u044E", 30, -1),
        new Among("\u044F", -1, -1),
        new Among("\u0438\u044F", 33, -1),
        new Among("\u044C\u044F", 33, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("\u043E\u0441\u0442", -1, -1),
        new Among("\u043E\u0441\u0442\u044C", -1, -1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("\u0435\u0439\u0448\u0435", -1, 1),
        new Among("\u043D", -1, 2),
        new Among("\u0435\u0439\u0448", -1, 1),
        new Among("\u044C", -1, -1)
    };

    private static readonly char[] g_v = { (char)33, (char)65, (char)8, (char)232 };

    public override bool Stem()
    {
        int among_var;
        int I_p2;
        int I_pV;
        int v_1 = cursor;
        {
            while (true)
            {
                int v_2 = cursor;
                {
                    while (true)
                    {
                        int v_3 = cursor;
                        {
                            bra = cursor;
                            if (!(eq_s("\u0451")))
                            {
                                goto lab3_3;
                            }
                            ket = cursor;
                            cursor = v_3;
                            goto golab2_2;
                        }
                        lab3_3: ;
                        cursor = v_3;
                        if (cursor >= limit)
                        {
                            goto lab1_1;
                        }
                        cursor++;
                    }
                    golab2_2: ;
                    slice_from("\u0435");
                    continue;
                }
                lab1_1: ;
                cursor = v_2;
                break;
            }
        }
        cursor = v_1;
        {
            I_pV = limit;
            I_p2 = limit;
            int v_4 = cursor;
            {
                if (!go_out_grouping(g_v, 1072, 1103))
                {
                    goto lab5_5;
                }
                cursor++;
                I_pV = cursor;
                if (!go_in_grouping(g_v, 1072, 1103))
                {
                    goto lab5_5;
                }
                cursor++;
                if (!go_out_grouping(g_v, 1072, 1103))
                {
                    goto lab5_5;
                }
                cursor++;
                if (!go_in_grouping(g_v, 1072, 1103))
                {
                    goto lab5_5;
                }
                cursor++;
                I_p2 = cursor;
            }
            lab5_5: ;
            cursor = v_4;
        }
        limit_backward = cursor;
        cursor = limit;
        if (cursor < I_pV)
        {
            return false;
        }
        int v_5 = limit_backward;
        limit_backward = I_pV;
        int v_6 = limit - cursor;
        {
            {
                int v_7 = limit - cursor;
                {
                    ket = cursor;
                    among_var = find_among_b(a_0);
                    if (among_var == 0)
                    {
                        goto lab8_8;
                    }
                    bra = cursor;
                    switch (among_var)
                    {
                        case 1:
                            {
                                {
                                    if (!(eq_s_b("\u0430")))
                                    {
                                        goto lab10_10;
                                    }
                                    goto lab9_9;
                                }
                                lab10_10: ;
                                if (!(eq_s_b("\u044F")))
                                {
                                    goto lab8_8;
                                }
                            }
                            lab9_9: ;
                            break;
                    }
                    slice_del();
                    goto lab7_7;
                }
                lab8_8: ;
                cursor = limit - v_7;
                int v_8 = limit - cursor;
                {
                    ket = cursor;
                    if (find_among_b(a_3) == 0)
                    {
                        cursor = limit - v_8;
                        goto lab11_11;
                    }
                    bra = cursor;
                    slice_del();
                }
                lab11_11: ;
                {
                    int v_9 = limit - cursor;
                    {
                        ket = cursor;
                        if (find_among_b(a_1) == 0)
                        {
                            goto lab13_13;
                        }
                        bra = cursor;
                        slice_del();
                        int v_10 = limit - cursor;
                        {
                            ket = cursor;
                            among_var = find_among_b(a_2);
                            if (among_var == 0)
                            {
                                cursor = limit - v_10;
                                goto lab14_14;
                            }
                            bra = cursor;
                            switch (among_var)
                            {
                                case 1:
                                    {
                                        {
                                            if (!(eq_s_b("\u0430")))
                                            {
                                                goto lab16_16;
                                            }
                                            goto lab15_15;
                                        }
                                        lab16_16: ;
                                        if (!(eq_s_b("\u044F")))
                                        {
                                            cursor = limit - v_10;
                                            goto lab14_14;
                                        }
                                    }
                                    lab15_15: ;
                                    break;
                            }
                            slice_del();
                        }
                        lab14_14: ;
                        goto lab12_12;
                    }
                    lab13_13: ;
                    cursor = limit - v_9;
                    {
                        ket = cursor;
                        among_var = find_among_b(a_4);
                        if (among_var == 0)
                        {
                            goto lab17_17;
                        }
                        bra = cursor;
                        switch (among_var)
                        {
                            case 1:
                                {
                                    {
                                        if (!(eq_s_b("\u0430")))
                                        {
                                            goto lab19_19;
                                        }
                                        goto lab18_18;
                                    }
                                    lab19_19: ;
                                    if (!(eq_s_b("\u044F")))
                                    {
                                        goto lab17_17;
                                    }
                                }
                                lab18_18: ;
                                break;
                        }
                        slice_del();
                        goto lab12_12;
                    }
                    lab17_17: ;
                    cursor = limit - v_9;
                    ket = cursor;
                    if (find_among_b(a_5) == 0)
                    {
                        goto lab6_6;
                    }
                    bra = cursor;
                    slice_del();
                }
                lab12_12: ;
            }
            lab7_7: ;
        }
        lab6_6: ;
        cursor = limit - v_6;
        int v_11 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("\u0438")))
            {
                cursor = limit - v_11;
                goto lab20_20;
            }
            bra = cursor;
            slice_del();
        }
        lab20_20: ;
        int v_12 = limit - cursor;
        {
            ket = cursor;
            if (find_among_b(a_6) == 0)
            {
                goto lab21_21;
            }
            bra = cursor;
            if (I_p2 > cursor)
            {
                goto lab21_21;
            }
            slice_del();
        }
        lab21_21: ;
        cursor = limit - v_12;
        int v_13 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_7);
            if (among_var == 0)
            {
                goto lab22_22;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_del();
                    ket = cursor;
                    if (!(eq_s_b("\u043D")))
                    {
                        goto lab22_22;
                    }
                    bra = cursor;
                    if (!(eq_s_b("\u043D")))
                    {
                        goto lab22_22;
                    }
                    break;
                case 2:
                    if (!(eq_s_b("\u043D")))
                    {
                        goto lab22_22;
                    }
                    break;
            }
            slice_del();
        }
        lab22_22: ;
        cursor = limit - v_13;
        limit_backward = v_5;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is RussianStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(RussianStemmer).FullName!.GetHashCode();
    }
}
