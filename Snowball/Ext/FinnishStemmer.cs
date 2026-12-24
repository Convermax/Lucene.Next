// Generated from finnish.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class FinnishStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("pa", -1, 1),
        new Among("sti", -1, 2),
        new Among("kaan", -1, 1),
        new Among("han", -1, 1),
        new Among("kin", -1, 1),
        new Among("h\u00E4n", -1, 1),
        new Among("k\u00E4\u00E4n", -1, 1),
        new Among("ko", -1, 1),
        new Among("p\u00E4", -1, 1),
        new Among("k\u00F6", -1, 1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("lla", -1, -1),
        new Among("na", -1, -1),
        new Among("ssa", -1, -1),
        new Among("ta", -1, -1),
        new Among("lta", 3, -1),
        new Among("sta", 3, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("ll\u00E4", -1, -1),
        new Among("n\u00E4", -1, -1),
        new Among("ss\u00E4", -1, -1),
        new Among("t\u00E4", -1, -1),
        new Among("lt\u00E4", 3, -1),
        new Among("st\u00E4", 3, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("lle", -1, -1),
        new Among("ine", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("nsa", -1, 3),
        new Among("mme", -1, 3),
        new Among("nne", -1, 3),
        new Among("ni", -1, 2),
        new Among("si", -1, 1),
        new Among("an", -1, 4),
        new Among("en", -1, 6),
        new Among("\u00E4n", -1, 5),
        new Among("ns\u00E4", -1, 3)
    };

    private static readonly Among[] a_5 =
    {
        new Among("aa", -1, -1),
        new Among("ee", -1, -1),
        new Among("ii", -1, -1),
        new Among("oo", -1, -1),
        new Among("uu", -1, -1),
        new Among("\u00E4\u00E4", -1, -1),
        new Among("\u00F6\u00F6", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("'", -1, -1),
        new Among("ai", -1, -1),
        new Among("ei", -1, -1),
        new Among("ii", -1, -1),
        new Among("oi", -1, -1),
        new Among("ui", -1, -1),
        new Among("\u00E4i", -1, -1),
        new Among("\u00F6i", -1, -1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("a", -1, 2),
        new Among("lla", 0, -1),
        new Among("na", 0, -1),
        new Among("ssa", 0, -1),
        new Among("ta", 0, -1),
        new Among("lta", 4, -1),
        new Among("sta", 4, -1),
        new Among("tta", 4, 3),
        new Among("lle", -1, -1),
        new Among("ine", -1, -1),
        new Among("ksi", -1, -1),
        new Among("n", -1, 1),
        new Among("han", 11, -1, static s => ((FinnishStemmer)s).r_A()),
        new Among("den", 11, -1, static s => ((FinnishStemmer)s).r_VI()),
        new Among("seen", 11, -1, static s => ((FinnishStemmer)s).r_LV()),
        new Among("hen", 11, -1, static s => ((FinnishStemmer)s).r_E()),
        new Among("tten", 11, -1, static s => ((FinnishStemmer)s).r_VI()),
        new Among("hin", 11, -1, static s => ((FinnishStemmer)s).r_I()),
        new Among("siin", 11, -1, static s => ((FinnishStemmer)s).r_VI()),
        new Among("hon", 11, -1, static s => ((FinnishStemmer)s).r_O()),
        new Among("hun", 11, -1, static s => ((FinnishStemmer)s).r_U()),
        new Among("h\u00E4n", 11, -1, static s => ((FinnishStemmer)s).r_A_()),
        new Among("h\u00F6n", 11, -1, static s => ((FinnishStemmer)s).r_O_()),
        new Among("\u00E4", -1, 2),
        new Among("ll\u00E4", 23, -1),
        new Among("n\u00E4", 23, -1),
        new Among("ss\u00E4", 23, -1),
        new Among("t\u00E4", 23, -1),
        new Among("lt\u00E4", 27, -1),
        new Among("st\u00E4", 27, -1),
        new Among("tt\u00E4", 27, 3)
    };

    private static readonly Among[] a_8 =
    {
        new Among("eja", -1, -1),
        new Among("mma", -1, 1),
        new Among("imma", 1, -1),
        new Among("mpa", -1, 1),
        new Among("impa", 3, -1),
        new Among("mmi", -1, 1),
        new Among("immi", 5, -1),
        new Among("mpi", -1, 1),
        new Among("impi", 7, -1),
        new Among("ej\u00E4", -1, -1),
        new Among("mm\u00E4", -1, 1),
        new Among("imm\u00E4", 10, -1),
        new Among("mp\u00E4", -1, 1),
        new Among("imp\u00E4", 12, -1)
    };

    private static readonly Among[] a_9 =
    {
        new Among("i", -1, -1),
        new Among("j", -1, -1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("mma", -1, 1),
        new Among("imma", 0, -1)
    };

    private static readonly char[] g_AEI =
    {
        (char)17, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8
    };

    private static readonly char[] g_C = { (char)119, (char)223, (char)119, (char)1 };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)32
    };

    private static readonly char[] g_particle_end =
    {
        (char)17, (char)97, (char)24, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)8, (char)0, (char)32
    };
    private char[] S_x = new char[8];
    private int LS_x = 0;

    private bool r_LV()
    {
        return find_among_b(a_5) != 0;
    }

    private bool r_VI()
    {
        return find_among_b(a_6) != 0;
    }

    private bool r_A()
    {
        {
            {
                if (!(eq_s_b("a")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("'")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_E()
    {
        {
            {
                if (!(eq_s_b("e")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("'")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_I()
    {
        {
            {
                if (!(eq_s_b("i")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("'")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_O()
    {
        {
            {
                if (!(eq_s_b("o")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("'")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_U()
    {
        {
            {
                if (!(eq_s_b("u")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("'")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_A_()
    {
        {
            {
                if (!(eq_s_b("\u00E4")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            if (!(eq_s_b("'")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    private bool r_O_()
    {
        {
            {
                if (!(eq_s_b("\u00F6")))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            {
                if (!(eq_s_b("\u00F8")))
                {
                    goto lab2_2;
                }
                goto lab0_0;
            }
            lab2_2: ;
            if (!(eq_s_b("'")))
            {
                return false;
            }
        }
        lab0_0: ;
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        bool B_ending_removed;
        int I_p2;
        int I_p1;
        int v_1 = cursor;
        {
            I_p1 = limit;
            I_p2 = limit;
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
            I_p2 = cursor;
        }
        lab0_0: ;
        cursor = v_1;
        B_ending_removed = false;
        limit_backward = cursor;
        cursor = limit;
        int v_2 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab1_1;
            }
            int v_3 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_0);
            if (among_var == 0)
            {
                limit_backward = v_3;
                goto lab1_1;
            }
            bra = cursor;
            limit_backward = v_3;
            switch (among_var)
            {
                case 1:
                    if (!(in_grouping_b(g_particle_end, 97, 246)))
                    {
                        goto lab1_1;
                    }
                    break;
                case 2:
                    if (I_p2 > cursor)
                    {
                        goto lab1_1;
                    }
                    break;
            }
            slice_del();
        }
        lab1_1: ;
        cursor = limit - v_2;
        int v_4 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab2_2;
            }
            int v_5 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_4);
            if (among_var == 0)
            {
                limit_backward = v_5;
                goto lab2_2;
            }
            bra = cursor;
            limit_backward = v_5;
            switch (among_var)
            {
                case 1:
                    {
                        if (!(eq_s_b("k")))
                        {
                            goto lab3_3;
                        }
                        goto lab2_2;
                    }
                    lab3_3: ;
                    slice_del();
                    break;
                case 2:
                    slice_del();
                    ket = cursor;
                    if (!(eq_s_b("kse")))
                    {
                        goto lab2_2;
                    }
                    bra = cursor;
                    slice_from("ksi");
                    break;
                case 3:
                    slice_del();
                    break;
                case 4:
                    if (find_among_b(a_1) == 0)
                    {
                        goto lab2_2;
                    }
                    slice_del();
                    break;
                case 5:
                    if (find_among_b(a_2) == 0)
                    {
                        goto lab2_2;
                    }
                    slice_del();
                    break;
                case 6:
                    if (find_among_b(a_3) == 0)
                    {
                        goto lab2_2;
                    }
                    slice_del();
                    break;
            }
        }
        lab2_2: ;
        cursor = limit - v_4;
        int v_6 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab4_4;
            }
            int v_7 = limit_backward;
            limit_backward = I_p1;
            ket = cursor;
            among_var = find_among_b(a_7);
            if (among_var == 0)
            {
                limit_backward = v_7;
                goto lab4_4;
            }
            bra = cursor;
            limit_backward = v_7;
            switch (among_var)
            {
                case 1:
                    int v_8 = limit - cursor;
                    {
                        int v_9 = limit - cursor;
                        {
                            int v_10 = limit - cursor;
                            {
                                if (!r_LV())
                                {
                                    goto lab7_7;
                                }
                                goto lab6_6;
                            }
                            lab7_7: ;
                            cursor = limit - v_10;
                            if (!(eq_s_b("ie")))
                            {
                                cursor = limit - v_8;
                                goto lab5_5;
                            }
                        }
                        lab6_6: ;
                        cursor = limit - v_9;
                        if (cursor <= limit_backward)
                        {
                            cursor = limit - v_8;
                            goto lab5_5;
                        }
                        cursor--;
                        bra = cursor;
                    }
                    lab5_5: ;
                    break;
                case 2:
                    if (!(in_grouping_b(g_v, 97, 246)))
                    {
                        goto lab4_4;
                    }
                    if (!(in_grouping_b(g_C, 98, 122)))
                    {
                        goto lab4_4;
                    }
                    break;
                case 3:
                    if (!(eq_s_b("e")))
                    {
                        goto lab4_4;
                    }
                    break;
            }
            slice_del();
            B_ending_removed = true;
        }
        lab4_4: ;
        cursor = limit - v_6;
        int v_11 = limit - cursor;
        {
            if (cursor < I_p2)
            {
                goto lab8_8;
            }
            int v_12 = limit_backward;
            limit_backward = I_p2;
            ket = cursor;
            among_var = find_among_b(a_8);
            if (among_var == 0)
            {
                limit_backward = v_12;
                goto lab8_8;
            }
            bra = cursor;
            limit_backward = v_12;
            switch (among_var)
            {
                case 1:
                    {
                        if (!(eq_s_b("po")))
                        {
                            goto lab9_9;
                        }
                        goto lab8_8;
                    }
                    lab9_9: ;
                    break;
            }
            slice_del();
        }
        lab8_8: ;
        cursor = limit - v_11;
        {
            {
                if (!B_ending_removed)
                {
                    goto lab11_11;
                }
                int v_13 = limit - cursor;
                {
                    if (cursor < I_p1)
                    {
                        goto lab12_12;
                    }
                    int v_14 = limit_backward;
                    limit_backward = I_p1;
                    ket = cursor;
                    if (find_among_b(a_9) == 0)
                    {
                        limit_backward = v_14;
                        goto lab12_12;
                    }
                    bra = cursor;
                    limit_backward = v_14;
                    slice_del();
                }
                lab12_12: ;
                cursor = limit - v_13;
                goto lab10_10;
            }
            lab11_11: ;
            int v_15 = limit - cursor;
            {
                if (cursor < I_p1)
                {
                    goto lab13_13;
                }
                int v_16 = limit_backward;
                limit_backward = I_p1;
                ket = cursor;
                if (!(eq_s_b("t")))
                {
                    limit_backward = v_16;
                    goto lab13_13;
                }
                bra = cursor;
                int v_17 = limit - cursor;
                if (!(in_grouping_b(g_v, 97, 246)))
                {
                    limit_backward = v_16;
                    goto lab13_13;
                }
                cursor = limit - v_17;
                slice_del();
                limit_backward = v_16;
                if (cursor < I_p2)
                {
                    goto lab13_13;
                }
                int v_18 = limit_backward;
                limit_backward = I_p2;
                ket = cursor;
                among_var = find_among_b(a_10);
                if (among_var == 0)
                {
                    limit_backward = v_18;
                    goto lab13_13;
                }
                bra = cursor;
                limit_backward = v_18;
                switch (among_var)
                {
                    case 1:
                        {
                            if (!(eq_s_b("po")))
                            {
                                goto lab14_14;
                            }
                            goto lab13_13;
                        }
                        lab14_14: ;
                        break;
                }
                slice_del();
            }
            lab13_13: ;
            cursor = limit - v_15;
        }
        lab10_10: ;
        int v_19 = limit - cursor;
        {
            if (cursor < I_p1)
            {
                goto lab15_15;
            }
            int v_20 = limit_backward;
            limit_backward = I_p1;
            int v_21 = limit - cursor;
            {
                int v_22 = limit - cursor;
                if (!r_LV())
                {
                    goto lab16_16;
                }
                cursor = limit - v_22;
                ket = cursor;
                if (cursor <= limit_backward)
                {
                    goto lab16_16;
                }
                cursor--;
                bra = cursor;
                slice_del();
            }
            lab16_16: ;
            cursor = limit - v_21;
            int v_23 = limit - cursor;
            {
                ket = cursor;
                if (!(in_grouping_b(g_AEI, 97, 228)))
                {
                    goto lab17_17;
                }
                bra = cursor;
                if (!(in_grouping_b(g_C, 98, 122)))
                {
                    goto lab17_17;
                }
                slice_del();
            }
            lab17_17: ;
            cursor = limit - v_23;
            int v_24 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("j")))
                {
                    goto lab18_18;
                }
                bra = cursor;
                {
                    {
                        if (!(eq_s_b("o")))
                        {
                            goto lab20_20;
                        }
                        goto lab19_19;
                    }
                    lab20_20: ;
                    if (!(eq_s_b("u")))
                    {
                        goto lab18_18;
                    }
                }
                lab19_19: ;
                slice_del();
            }
            lab18_18: ;
            cursor = limit - v_24;
            int v_25 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("o")))
                {
                    goto lab21_21;
                }
                bra = cursor;
                if (!(eq_s_b("j")))
                {
                    goto lab21_21;
                }
                slice_del();
            }
            lab21_21: ;
            cursor = limit - v_25;
            limit_backward = v_20;
            int v_26 = limit - cursor;
            {
                if (!go_in_grouping_b(g_v, 97, 246))
                {
                    goto lab22_22;
                }
                ket = cursor;
                if (!(in_grouping_b(g_C, 98, 122)))
                {
                    goto lab22_22;
                }
                bra = cursor;
                slice_check();
                if (S_x.Length < ket - bra)
                {
                    S_x = current[bra..ket];
                }
                else
                {
                    Array.Copy(current, bra, S_x, 0, ket - bra);
                }
                LS_x = ket - bra;
                if (!(eq_s_b(new ReadOnlySpan<char>(S_x, 0, LS_x))))
                {
                    goto lab22_22;
                }
                slice_del();
            }
            lab22_22: ;
            cursor = limit - v_26;
            ket = cursor;
            if (!(eq_s_b("'")))
            {
                goto lab15_15;
            }
            bra = cursor;
            slice_del();
        }
        lab15_15: ;
        cursor = limit - v_19;
        cursor = limit_backward;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is FinnishStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(FinnishStemmer).FullName!.GetHashCode();
    }
}
