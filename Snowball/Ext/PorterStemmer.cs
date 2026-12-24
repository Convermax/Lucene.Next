// Generated from porter.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

namespace Snowball;

public class PorterStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("s", -1, 3),
        new Among("ies", 0, 2),
        new Among("sses", 0, 1),
        new Among("ss", 0, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("", -1, 3),
        new Among("bb", 0, 2),
        new Among("dd", 0, 2),
        new Among("ff", 0, 2),
        new Among("gg", 0, 2),
        new Among("bl", 0, 1),
        new Among("mm", 0, 2),
        new Among("nn", 0, 2),
        new Among("pp", 0, 2),
        new Among("rr", 0, 2),
        new Among("at", 0, 1),
        new Among("tt", 0, 2),
        new Among("iz", 0, 1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ed", -1, 2),
        new Among("eed", 0, 1),
        new Among("ing", -1, 2)
    };

    private static readonly Among[] a_3 =
    {
        new Among("anci", -1, 3),
        new Among("enci", -1, 2),
        new Among("abli", -1, 4),
        new Among("eli", -1, 6),
        new Among("alli", -1, 9),
        new Among("ousli", -1, 11),
        new Among("entli", -1, 5),
        new Among("aliti", -1, 9),
        new Among("biliti", -1, 13),
        new Among("iviti", -1, 12),
        new Among("tional", -1, 1),
        new Among("ational", 10, 8),
        new Among("alism", -1, 9),
        new Among("ation", -1, 8),
        new Among("ization", 13, 7),
        new Among("izer", -1, 7),
        new Among("ator", -1, 8),
        new Among("iveness", -1, 12),
        new Among("fulness", -1, 10),
        new Among("ousness", -1, 11)
    };

    private static readonly Among[] a_4 =
    {
        new Among("icate", -1, 2),
        new Among("ative", -1, 3),
        new Among("alize", -1, 1),
        new Among("iciti", -1, 2),
        new Among("ical", -1, 2),
        new Among("ful", -1, 3),
        new Among("ness", -1, 3)
    };

    private static readonly Among[] a_5 =
    {
        new Among("ic", -1, -1),
        new Among("ance", -1, -1),
        new Among("ence", -1, -1),
        new Among("able", -1, -1),
        new Among("ible", -1, -1),
        new Among("ate", -1, -1),
        new Among("ive", -1, -1),
        new Among("ize", -1, -1),
        new Among("iti", -1, -1),
        new Among("al", -1, -1),
        new Among("ism", -1, -1),
        new Among("ion", -1, 1),
        new Among("er", -1, -1),
        new Among("ous", -1, -1),
        new Among("ant", -1, -1),
        new Among("ent", -1, -1),
        new Among("ment", 15, -1),
        new Among("ement", 16, -1),
        new Among("ou", -1, -1)
    };

    private static readonly char[] g_v = { (char)17, (char)65, (char)16, (char)1 };

    private static readonly char[] g_v_WXY = { (char)1, (char)17, (char)65, (char)208, (char)1 };

    private bool r_shortv()
    {
        if (!(out_grouping_b(g_v_WXY, 89, 121)))
        {
            return false;
        }
        if (!(in_grouping_b(g_v, 97, 121)))
        {
            return false;
        }
        return out_grouping_b(g_v, 97, 121);
    }

    public override bool Stem()
    {
        int among_var;
        bool B_Y_found;
        int I_p2;
        int I_p1;
        B_Y_found = false;
        int v_1 = cursor;
        {
            bra = cursor;
            if (!(eq_s("y")))
            {
                goto lab0_0;
            }
            ket = cursor;
            slice_from("Y");
            B_Y_found = true;
        }
        lab0_0: ;
        cursor = v_1;
        int v_2 = cursor;
        {
            while (true)
            {
                int v_3 = cursor;
                {
                    while (true)
                    {
                        int v_4 = cursor;
                        {
                            if (!(in_grouping(g_v, 97, 121)))
                            {
                                goto lab4_4;
                            }
                            bra = cursor;
                            if (!(eq_s("y")))
                            {
                                goto lab4_4;
                            }
                            ket = cursor;
                            cursor = v_4;
                            goto golab3_3;
                        }
                        lab4_4: ;
                        cursor = v_4;
                        if (cursor >= limit)
                        {
                            goto lab2_2;
                        }
                        cursor++;
                    }
                    golab3_3: ;
                    slice_from("Y");
                    B_Y_found = true;
                    continue;
                }
                lab2_2: ;
                cursor = v_3;
                break;
            }
        }
        cursor = v_2;
        I_p1 = limit;
        I_p2 = limit;
        int v_5 = cursor;
        {
            if (!go_out_grouping(g_v, 97, 121))
            {
                goto lab5_5;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 121))
            {
                goto lab5_5;
            }
            cursor++;
            I_p1 = cursor;
            if (!go_out_grouping(g_v, 97, 121))
            {
                goto lab5_5;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 121))
            {
                goto lab5_5;
            }
            cursor++;
            I_p2 = cursor;
        }
        lab5_5: ;
        cursor = v_5;
        limit_backward = cursor;
        cursor = limit;
        int v_6 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_0);
            if (among_var == 0)
            {
                goto lab6_6;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_from("ss");
                    break;
                case 2:
                    slice_from("i");
                    break;
                case 3:
                    slice_del();
                    break;
            }
        }
        lab6_6: ;
        cursor = limit - v_6;
        int v_7 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_2);
            if (among_var == 0)
            {
                goto lab7_7;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    if (I_p1 > cursor)
                    {
                        goto lab7_7;
                    }
                    slice_from("ee");
                    break;
                case 2:
                    int v_8 = limit - cursor;
                    if (!go_out_grouping_b(g_v, 97, 121))
                    {
                        goto lab7_7;
                    }
                    cursor--;
                    cursor = limit - v_8;
                    slice_del();
                    int v_9 = limit - cursor;
                    among_var = find_among_b(a_1);
                    cursor = limit - v_9;
                    switch (among_var)
                    {
                        case 1:
                            {
                                int c = cursor;
                                insert(cursor, cursor, "e");
                                cursor = c;
                            }
                            break;
                        case 2:
                            ket = cursor;
                            if (cursor <= limit_backward)
                            {
                                goto lab7_7;
                            }
                            cursor--;
                            bra = cursor;
                            slice_del();
                            break;
                        case 3:
                            if (cursor != I_p1)
                            {
                                goto lab7_7;
                            }
                            int v_10 = limit - cursor;
                            if (!r_shortv())
                            {
                                goto lab7_7;
                            }
                            cursor = limit - v_10;
                            {
                                int c = cursor;
                                insert(cursor, cursor, "e");
                                cursor = c;
                            }
                            break;
                    }
                    break;
            }
        }
        lab7_7: ;
        cursor = limit - v_7;
        int v_11 = limit - cursor;
        {
            ket = cursor;
            {
                {
                    if (!(eq_s_b("y")))
                    {
                        goto lab10_10;
                    }
                    goto lab9_9;
                }
                lab10_10: ;
                if (!(eq_s_b("Y")))
                {
                    goto lab8_8;
                }
            }
            lab9_9: ;
            bra = cursor;
            if (!go_out_grouping_b(g_v, 97, 121))
            {
                goto lab8_8;
            }
            cursor--;
            slice_from("i");
        }
        lab8_8: ;
        cursor = limit - v_11;
        int v_12 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_3);
            if (among_var == 0)
            {
                goto lab11_11;
            }
            bra = cursor;
            if (I_p1 > cursor)
            {
                goto lab11_11;
            }
            switch (among_var)
            {
                case 1:
                    slice_from("tion");
                    break;
                case 2:
                    slice_from("ence");
                    break;
                case 3:
                    slice_from("ance");
                    break;
                case 4:
                    slice_from("able");
                    break;
                case 5:
                    slice_from("ent");
                    break;
                case 6:
                    slice_from("e");
                    break;
                case 7:
                    slice_from("ize");
                    break;
                case 8:
                    slice_from("ate");
                    break;
                case 9:
                    slice_from("al");
                    break;
                case 10:
                    slice_from("ful");
                    break;
                case 11:
                    slice_from("ous");
                    break;
                case 12:
                    slice_from("ive");
                    break;
                case 13:
                    slice_from("ble");
                    break;
            }
        }
        lab11_11: ;
        cursor = limit - v_12;
        int v_13 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_4);
            if (among_var == 0)
            {
                goto lab12_12;
            }
            bra = cursor;
            if (I_p1 > cursor)
            {
                goto lab12_12;
            }
            switch (among_var)
            {
                case 1:
                    slice_from("al");
                    break;
                case 2:
                    slice_from("ic");
                    break;
                case 3:
                    slice_del();
                    break;
            }
        }
        lab12_12: ;
        cursor = limit - v_13;
        int v_14 = limit - cursor;
        {
            ket = cursor;
            among_var = find_among_b(a_5);
            if (among_var == 0)
            {
                goto lab13_13;
            }
            bra = cursor;
            if (I_p2 > cursor)
            {
                goto lab13_13;
            }
            switch (among_var)
            {
                case 1:
                    {
                        {
                            if (!(eq_s_b("s")))
                            {
                                goto lab15_15;
                            }
                            goto lab14_14;
                        }
                        lab15_15: ;
                        if (!(eq_s_b("t")))
                        {
                            goto lab13_13;
                        }
                    }
                    lab14_14: ;
                    break;
            }
            slice_del();
        }
        lab13_13: ;
        cursor = limit - v_14;
        int v_15 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("e")))
            {
                goto lab16_16;
            }
            bra = cursor;
            {
                {
                    if (I_p2 > cursor)
                    {
                        goto lab18_18;
                    }
                    goto lab17_17;
                }
                lab18_18: ;
                if (I_p1 > cursor)
                {
                    goto lab16_16;
                }
                {
                    int v_16 = limit - cursor;
                    {
                        if (!r_shortv())
                        {
                            goto lab19_19;
                        }
                        goto lab16_16;
                    }
                    lab19_19: ;
                    cursor = limit - v_16;
                }
            }
            lab17_17: ;
            slice_del();
        }
        lab16_16: ;
        cursor = limit - v_15;
        int v_17 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("l")))
            {
                goto lab20_20;
            }
            bra = cursor;
            if (I_p2 > cursor)
            {
                goto lab20_20;
            }
            if (!(eq_s_b("l")))
            {
                goto lab20_20;
            }
            slice_del();
        }
        lab20_20: ;
        cursor = limit - v_17;
        cursor = limit_backward;
        int v_18 = cursor;
        {
            if (!B_Y_found)
            {
                goto lab21_21;
            }
            while (true)
            {
                int v_19 = cursor;
                {
                    while (true)
                    {
                        int v_20 = cursor;
                        {
                            bra = cursor;
                            if (!(eq_s("Y")))
                            {
                                goto lab24_24;
                            }
                            ket = cursor;
                            cursor = v_20;
                            goto golab23_23;
                        }
                        lab24_24: ;
                        cursor = v_20;
                        if (cursor >= limit)
                        {
                            goto lab22_22;
                        }
                        cursor++;
                    }
                    golab23_23: ;
                    slice_from("y");
                    continue;
                }
                lab22_22: ;
                cursor = v_19;
                break;
            }
        }
        lab21_21: ;
        cursor = v_18;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is PorterStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(PorterStemmer).FullName!.GetHashCode();
    }
}
