// Generated from french.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class FrenchStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("col", -1, -1),
        new Among("ni", -1, 1),
        new Among("par", -1, -1),
        new Among("tap", -1, -1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("", -1, 7),
        new Among("H", 0, 6),
        new Among("He", 1, 4),
        new Among("Hi", 1, 5),
        new Among("I", 0, 1),
        new Among("U", 0, 2),
        new Among("Y", 0, 3)
    };

    private static readonly Among[] a_2 =
    {
        new Among("iqU", -1, 3),
        new Among("abl", -1, 3),
        new Among("I\u00E8r", -1, 4),
        new Among("i\u00E8r", -1, 4),
        new Among("eus", -1, 2),
        new Among("iv", -1, 1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("ic", -1, 2),
        new Among("abil", -1, 1),
        new Among("iv", -1, 3)
    };

    private static readonly Among[] a_4 =
    {
        new Among("iqUe", -1, 1),
        new Among("atrice", -1, 2),
        new Among("ance", -1, 1),
        new Among("ence", -1, 5),
        new Among("logie", -1, 3),
        new Among("able", -1, 1),
        new Among("isme", -1, 1),
        new Among("euse", -1, 12),
        new Among("iste", -1, 1),
        new Among("ive", -1, 8),
        new Among("if", -1, 8),
        new Among("usion", -1, 4),
        new Among("ation", -1, 2),
        new Among("ution", -1, 4),
        new Among("ateur", -1, 2),
        new Among("iqUes", -1, 1),
        new Among("atrices", -1, 2),
        new Among("ances", -1, 1),
        new Among("ences", -1, 5),
        new Among("logies", -1, 3),
        new Among("ables", -1, 1),
        new Among("ismes", -1, 1),
        new Among("euses", -1, 12),
        new Among("istes", -1, 1),
        new Among("ives", -1, 8),
        new Among("ifs", -1, 8),
        new Among("usions", -1, 4),
        new Among("ations", -1, 2),
        new Among("utions", -1, 4),
        new Among("ateurs", -1, 2),
        new Among("ments", -1, 16),
        new Among("ements", 30, 6),
        new Among("issements", 31, 13),
        new Among("it\u00E9s", -1, 7),
        new Among("ment", -1, 16),
        new Among("ement", 34, 6),
        new Among("issement", 35, 13),
        new Among("amment", 34, 14),
        new Among("emment", 34, 15),
        new Among("aux", -1, 10),
        new Among("eaux", 39, 9),
        new Among("eux", -1, 1),
        new Among("oux", -1, 11),
        new Among("it\u00E9", -1, 7)
    };

    private static readonly Among[] a_5 =
    {
        new Among("ira", -1, -1),
        new Among("ie", -1, -1),
        new Among("isse", -1, -1),
        new Among("issante", -1, -1),
        new Among("i", -1, -1),
        new Among("irai", 4, -1),
        new Among("ir", -1, -1),
        new Among("iras", -1, -1),
        new Among("ies", -1, -1),
        new Among("\u00EEmes", -1, -1),
        new Among("isses", -1, -1),
        new Among("issantes", -1, -1),
        new Among("\u00EEtes", -1, -1),
        new Among("is", -1, -1),
        new Among("irais", 13, -1),
        new Among("issais", 13, -1),
        new Among("irions", -1, -1),
        new Among("issions", -1, -1),
        new Among("irons", -1, -1),
        new Among("issons", -1, -1),
        new Among("issants", -1, -1),
        new Among("it", -1, -1),
        new Among("irait", 21, -1),
        new Among("issait", 21, -1),
        new Among("issant", -1, -1),
        new Among("iraIent", -1, -1),
        new Among("issaIent", -1, -1),
        new Among("irent", -1, -1),
        new Among("issent", -1, -1),
        new Among("iront", -1, -1),
        new Among("\u00EEt", -1, -1),
        new Among("iriez", -1, -1),
        new Among("issiez", -1, -1),
        new Among("irez", -1, -1),
        new Among("issez", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("al", -1, 1),
        new Among("\u00E9pl", -1, -1),
        new Among("auv", -1, -1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("a", -1, 2),
        new Among("era", 0, -1),
        new Among("aise", -1, 3),
        new Among("asse", -1, 2),
        new Among("ante", -1, 2),
        new Among("\u00E9e", -1, -1),
        new Among("ai", -1, 2),
        new Among("erai", 6, -1),
        new Among("er", -1, -1),
        new Among("as", -1, 2),
        new Among("eras", 9, -1),
        new Among("\u00E2mes", -1, 2),
        new Among("aises", -1, 3),
        new Among("asses", -1, 2),
        new Among("antes", -1, 2),
        new Among("\u00E2tes", -1, 2),
        new Among("\u00E9es", -1, -1),
        new Among("ais", -1, 3),
        new Among("eais", 17, -1),
        new Among("erais", 17, -1),
        new Among("ions", -1, 1),
        new Among("erions", 20, -1),
        new Among("assions", 20, 2),
        new Among("erons", -1, -1),
        new Among("ants", -1, 2),
        new Among("\u00E9s", -1, -1),
        new Among("ait", -1, 2),
        new Among("erait", 26, -1),
        new Among("ant", -1, 2),
        new Among("aIent", -1, 2),
        new Among("eraIent", 29, -1),
        new Among("\u00E8rent", -1, -1),
        new Among("assent", -1, 2),
        new Among("eront", -1, -1),
        new Among("\u00E2t", -1, 2),
        new Among("ez", -1, -1),
        new Among("iez", 35, -1),
        new Among("eriez", 36, -1),
        new Among("assiez", 36, 2),
        new Among("erez", 35, -1),
        new Among("\u00E9", -1, -1)
    };

    private static readonly Among[] a_8 =
    {
        new Among("e", -1, 3),
        new Among("I\u00E8re", 0, 2),
        new Among("i\u00E8re", 0, 2),
        new Among("ion", -1, 1),
        new Among("Ier", -1, 2),
        new Among("ier", -1, 2)
    };

    private static readonly Among[] a_9 =
    {
        new Among("ell", -1, -1),
        new Among("eill", -1, -1),
        new Among("enn", -1, -1),
        new Among("onn", -1, -1),
        new Among("ett", -1, -1)
    };

    private static readonly char[] g_v =
    {
        (char)17, (char)65, (char)16, (char)1, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)128, (char)130, (char)103, (char)8, (char)5
    };

    private static readonly char[] g_oux_ending = { (char)65, (char)85 };

    private static readonly char[] g_elision_char = { (char)131, (char)14, (char)131 };

    private static readonly char[] g_keep_with_s =
    {
        (char)1, (char)65, (char)20, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)128
    };

    public override bool Stem()
    {
        int among_var;
        int I_p2;
        int I_p1;
        int I_pV;
        int v_1 = cursor;
        {
            bra = cursor;
            {
                {
                    if (!(in_grouping(g_elision_char, 99, 122)))
                    {
                        goto lab2_2;
                    }
                    goto lab1_1;
                }
                lab2_2: ;
                if (!(eq_s("qu")))
                {
                    goto lab0_0;
                }
            }
            lab1_1: ;
            if (!(eq_s("'")))
            {
                goto lab0_0;
            }
            ket = cursor;
            if (cursor >= limit)
            {
                goto lab0_0;
            }
            slice_del();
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
                            {
                                int v_5 = cursor;
                                {
                                    if (!(in_grouping(g_v, 97, 251)))
                                    {
                                        goto lab8_8;
                                    }
                                    bra = cursor;
                                    {
                                        int v_6 = cursor;
                                        {
                                            if (!(eq_s("u")))
                                            {
                                                goto lab10_10;
                                            }
                                            ket = cursor;
                                            if (!(in_grouping(g_v, 97, 251)))
                                            {
                                                goto lab10_10;
                                            }
                                            slice_from("U");
                                            goto lab9_9;
                                        }
                                        lab10_10: ;
                                        cursor = v_6;
                                        {
                                            if (!(eq_s("i")))
                                            {
                                                goto lab11_11;
                                            }
                                            ket = cursor;
                                            if (!(in_grouping(g_v, 97, 251)))
                                            {
                                                goto lab11_11;
                                            }
                                            slice_from("I");
                                            goto lab9_9;
                                        }
                                        lab11_11: ;
                                        cursor = v_6;
                                        if (!(eq_s("y")))
                                        {
                                            goto lab8_8;
                                        }
                                        ket = cursor;
                                        slice_from("Y");
                                    }
                                    lab9_9: ;
                                    goto lab7_7;
                                }
                                lab8_8: ;
                                cursor = v_5;
                                {
                                    bra = cursor;
                                    if (!(eq_s("\u00EB")))
                                    {
                                        goto lab12_12;
                                    }
                                    ket = cursor;
                                    slice_from("He");
                                    goto lab7_7;
                                }
                                lab12_12: ;
                                cursor = v_5;
                                {
                                    bra = cursor;
                                    if (!(eq_s("\u00EF")))
                                    {
                                        goto lab13_13;
                                    }
                                    ket = cursor;
                                    slice_from("Hi");
                                    goto lab7_7;
                                }
                                lab13_13: ;
                                cursor = v_5;
                                {
                                    bra = cursor;
                                    if (!(eq_s("y")))
                                    {
                                        goto lab14_14;
                                    }
                                    ket = cursor;
                                    if (!(in_grouping(g_v, 97, 251)))
                                    {
                                        goto lab14_14;
                                    }
                                    slice_from("Y");
                                    goto lab7_7;
                                }
                                lab14_14: ;
                                cursor = v_5;
                                if (!(eq_s("q")))
                                {
                                    goto lab6_6;
                                }
                                bra = cursor;
                                if (!(eq_s("u")))
                                {
                                    goto lab6_6;
                                }
                                ket = cursor;
                                slice_from("U");
                            }
                            lab7_7: ;
                            cursor = v_4;
                            goto golab5_5;
                        }
                        lab6_6: ;
                        cursor = v_4;
                        if (cursor >= limit)
                        {
                            goto lab4_4;
                        }
                        cursor++;
                    }
                    golab5_5: ;
                    continue;
                }
                lab4_4: ;
                cursor = v_3;
                break;
            }
        }
        cursor = v_2;
        {
            I_pV = limit;
            I_p1 = limit;
            I_p2 = limit;
            int v_7 = cursor;
            {
                {
                    int v_8 = cursor;
                    {
                        if (!(in_grouping(g_v, 97, 251)))
                        {
                            goto lab18_18;
                        }
                        if (!(in_grouping(g_v, 97, 251)))
                        {
                            goto lab18_18;
                        }
                        if (cursor >= limit)
                        {
                            goto lab18_18;
                        }
                        cursor++;
                        goto lab17_17;
                    }
                    lab18_18: ;
                    cursor = v_8;
                    {
                        among_var = find_among(a_0);
                        if (among_var == 0)
                        {
                            goto lab19_19;
                        }
                        switch (among_var)
                        {
                            case 1:
                                if (!(in_grouping(g_v, 97, 251)))
                                {
                                    goto lab19_19;
                                }
                                break;
                        }
                        goto lab17_17;
                    }
                    lab19_19: ;
                    cursor = v_8;
                    if (cursor >= limit)
                    {
                        goto lab16_16;
                    }
                    cursor++;
                    if (!go_out_grouping(g_v, 97, 251))
                    {
                        goto lab16_16;
                    }
                    cursor++;
                }
                lab17_17: ;
                I_pV = cursor;
            }
            lab16_16: ;
            cursor = v_7;
            int v_9 = cursor;
            {
                if (!go_out_grouping(g_v, 97, 251))
                {
                    goto lab20_20;
                }
                cursor++;
                if (!go_in_grouping(g_v, 97, 251))
                {
                    goto lab20_20;
                }
                cursor++;
                I_p1 = cursor;
                if (!go_out_grouping(g_v, 97, 251))
                {
                    goto lab20_20;
                }
                cursor++;
                if (!go_in_grouping(g_v, 97, 251))
                {
                    goto lab20_20;
                }
                cursor++;
                I_p2 = cursor;
            }
            lab20_20: ;
            cursor = v_9;
        }
        limit_backward = cursor;
        cursor = limit;
        int v_10 = limit - cursor;
        {
            {
                int v_11 = limit - cursor;
                {
                    int v_12 = limit - cursor;
                    {
                        int v_13 = limit - cursor;
                        {
                            ket = cursor;
                            among_var = find_among_b(a_4);
                            if (among_var == 0)
                            {
                                goto lab25_25;
                            }
                            bra = cursor;
                            switch (among_var)
                            {
                                case 1:
                                    if (I_p2 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_del();
                                    break;
                                case 2:
                                    if (I_p2 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_del();
                                    int v_14 = limit - cursor;
                                    {
                                        ket = cursor;
                                        if (!(eq_s_b("ic")))
                                        {
                                            cursor = limit - v_14;
                                            goto lab26_26;
                                        }
                                        bra = cursor;
                                        {
                                            int v_15 = limit - cursor;
                                            {
                                                if (I_p2 > cursor)
                                                {
                                                    goto lab28_28;
                                                }
                                                slice_del();
                                                goto lab27_27;
                                            }
                                            lab28_28: ;
                                            cursor = limit - v_15;
                                            slice_from("iqU");
                                        }
                                        lab27_27: ;
                                    }
                                    lab26_26: ;
                                    break;
                                case 3:
                                    if (I_p2 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_from("log");
                                    break;
                                case 4:
                                    if (I_p2 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_from("u");
                                    break;
                                case 5:
                                    if (I_p2 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_from("ent");
                                    break;
                                case 6:
                                    if (I_pV > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_del();
                                    int v_16 = limit - cursor;
                                    {
                                        ket = cursor;
                                        among_var = find_among_b(a_2);
                                        if (among_var == 0)
                                        {
                                            cursor = limit - v_16;
                                            goto lab29_29;
                                        }
                                        bra = cursor;
                                        switch (among_var)
                                        {
                                            case 1:
                                                if (I_p2 > cursor)
                                                {
                                                    cursor = limit - v_16;
                                                    goto lab29_29;
                                                }
                                                slice_del();
                                                ket = cursor;
                                                if (!(eq_s_b("at")))
                                                {
                                                    cursor = limit - v_16;
                                                    goto lab29_29;
                                                }
                                                bra = cursor;
                                                if (I_p2 > cursor)
                                                {
                                                    cursor = limit - v_16;
                                                    goto lab29_29;
                                                }
                                                slice_del();
                                                break;
                                            case 2:
                                                {
                                                    int v_17 = limit - cursor;
                                                    {
                                                        if (I_p2 > cursor)
                                                        {
                                                            goto lab31_31;
                                                        }
                                                        slice_del();
                                                        goto lab30_30;
                                                    }
                                                    lab31_31: ;
                                                    cursor = limit - v_17;
                                                    if (I_p1 > cursor)
                                                    {
                                                        cursor = limit - v_16;
                                                        goto lab29_29;
                                                    }
                                                    slice_from("eux");
                                                }
                                                lab30_30: ;
                                                break;
                                            case 3:
                                                if (I_p2 > cursor)
                                                {
                                                    cursor = limit - v_16;
                                                    goto lab29_29;
                                                }
                                                slice_del();
                                                break;
                                            case 4:
                                                if (I_pV > cursor)
                                                {
                                                    cursor = limit - v_16;
                                                    goto lab29_29;
                                                }
                                                slice_from("i");
                                                break;
                                        }
                                    }
                                    lab29_29: ;
                                    break;
                                case 7:
                                    if (I_p2 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_del();
                                    int v_18 = limit - cursor;
                                    {
                                        ket = cursor;
                                        among_var = find_among_b(a_3);
                                        if (among_var == 0)
                                        {
                                            cursor = limit - v_18;
                                            goto lab32_32;
                                        }
                                        bra = cursor;
                                        switch (among_var)
                                        {
                                            case 1:
                                                {
                                                    int v_19 = limit - cursor;
                                                    {
                                                        if (I_p2 > cursor)
                                                        {
                                                            goto lab34_34;
                                                        }
                                                        slice_del();
                                                        goto lab33_33;
                                                    }
                                                    lab34_34: ;
                                                    cursor = limit - v_19;
                                                    slice_from("abl");
                                                }
                                                lab33_33: ;
                                                break;
                                            case 2:
                                                {
                                                    int v_20 = limit - cursor;
                                                    {
                                                        if (I_p2 > cursor)
                                                        {
                                                            goto lab36_36;
                                                        }
                                                        slice_del();
                                                        goto lab35_35;
                                                    }
                                                    lab36_36: ;
                                                    cursor = limit - v_20;
                                                    slice_from("iqU");
                                                }
                                                lab35_35: ;
                                                break;
                                            case 3:
                                                if (I_p2 > cursor)
                                                {
                                                    cursor = limit - v_18;
                                                    goto lab32_32;
                                                }
                                                slice_del();
                                                break;
                                        }
                                    }
                                    lab32_32: ;
                                    break;
                                case 8:
                                    if (I_p2 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_del();
                                    int v_21 = limit - cursor;
                                    {
                                        ket = cursor;
                                        if (!(eq_s_b("at")))
                                        {
                                            cursor = limit - v_21;
                                            goto lab37_37;
                                        }
                                        bra = cursor;
                                        if (I_p2 > cursor)
                                        {
                                            cursor = limit - v_21;
                                            goto lab37_37;
                                        }
                                        slice_del();
                                        ket = cursor;
                                        if (!(eq_s_b("ic")))
                                        {
                                            cursor = limit - v_21;
                                            goto lab37_37;
                                        }
                                        bra = cursor;
                                        {
                                            int v_22 = limit - cursor;
                                            {
                                                if (I_p2 > cursor)
                                                {
                                                    goto lab39_39;
                                                }
                                                slice_del();
                                                goto lab38_38;
                                            }
                                            lab39_39: ;
                                            cursor = limit - v_22;
                                            slice_from("iqU");
                                        }
                                        lab38_38: ;
                                    }
                                    lab37_37: ;
                                    break;
                                case 9:
                                    slice_from("eau");
                                    break;
                                case 10:
                                    if (I_p1 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_from("al");
                                    break;
                                case 11:
                                    if (!(in_grouping_b(g_oux_ending, 98, 112)))
                                    {
                                        goto lab25_25;
                                    }
                                    slice_from("ou");
                                    break;
                                case 12:
                                    {
                                        int v_23 = limit - cursor;
                                        {
                                            if (I_p2 > cursor)
                                            {
                                                goto lab41_41;
                                            }
                                            slice_del();
                                            goto lab40_40;
                                        }
                                        lab41_41: ;
                                        cursor = limit - v_23;
                                        if (I_p1 > cursor)
                                        {
                                            goto lab25_25;
                                        }
                                        slice_from("eux");
                                    }
                                    lab40_40: ;
                                    break;
                                case 13:
                                    if (I_p1 > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    if (!(out_grouping_b(g_v, 97, 251)))
                                    {
                                        goto lab25_25;
                                    }
                                    slice_del();
                                    break;
                                case 14:
                                    if (I_pV > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_from("ant");
                                    goto lab25_25;
                                case 15:
                                    if (I_pV > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    slice_from("ent");
                                    goto lab25_25;
                                case 16:
                                    int v_24 = limit - cursor;
                                    if (!(in_grouping_b(g_v, 97, 251)))
                                    {
                                        goto lab25_25;
                                    }
                                    if (I_pV > cursor)
                                    {
                                        goto lab25_25;
                                    }
                                    cursor = limit - v_24;
                                    slice_del();
                                    goto lab25_25;
                            }
                            goto lab24_24;
                        }
                        lab25_25: ;
                        cursor = limit - v_13;
                        {
                            if (cursor < I_pV)
                            {
                                goto lab42_42;
                            }
                            int v_25 = limit_backward;
                            limit_backward = I_pV;
                            ket = cursor;
                            if (find_among_b(a_5) == 0)
                            {
                                limit_backward = v_25;
                                goto lab42_42;
                            }
                            bra = cursor;
                            {
                                if (!(eq_s_b("H")))
                                {
                                    goto lab43_43;
                                }
                                limit_backward = v_25;
                                goto lab42_42;
                            }
                            lab43_43: ;
                            if (!(out_grouping_b(g_v, 97, 251)))
                            {
                                limit_backward = v_25;
                                goto lab42_42;
                            }
                            slice_del();
                            limit_backward = v_25;
                            goto lab24_24;
                        }
                        lab42_42: ;
                        cursor = limit - v_13;
                        if (cursor < I_pV)
                        {
                            goto lab23_23;
                        }
                        int v_26 = limit_backward;
                        limit_backward = I_pV;
                        ket = cursor;
                        among_var = find_among_b(a_7);
                        if (among_var == 0)
                        {
                            limit_backward = v_26;
                            goto lab23_23;
                        }
                        bra = cursor;
                        limit_backward = v_26;
                        switch (among_var)
                        {
                            case 1:
                                if (I_p2 > cursor)
                                {
                                    goto lab23_23;
                                }
                                break;
                            case 2:
                                int v_27 = limit - cursor;
                                {
                                    if (!(eq_s_b("e")))
                                    {
                                        cursor = limit - v_27;
                                        goto lab44_44;
                                    }
                                    if (I_pV > cursor)
                                    {
                                        cursor = limit - v_27;
                                        goto lab44_44;
                                    }
                                    bra = cursor;
                                }
                                lab44_44: ;
                                break;
                            case 3:
                                {
                                    int v_28 = limit - cursor;
                                    {
                                        among_var = find_among_b(a_6);
                                        if (among_var == 0)
                                        {
                                            goto lab45_45;
                                        }
                                        switch (among_var)
                                        {
                                            case 1:
                                                if (cursor <= limit_backward)
                                                {
                                                    goto lab45_45;
                                                }
                                                cursor--;
                                                if (cursor > limit_backward)
                                                {
                                                    goto lab45_45;
                                                }
                                                break;
                                        }
                                        goto lab23_23;
                                    }
                                    lab45_45: ;
                                    cursor = limit - v_28;
                                }
                                break;
                        }
                        slice_del();
                    }
                    lab24_24: ;
                    cursor = limit - v_12;
                    int v_29 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_30 = limit - cursor;
                            {
                                if (!(eq_s_b("Y")))
                                {
                                    goto lab48_48;
                                }
                                bra = cursor;
                                slice_from("i");
                                goto lab47_47;
                            }
                            lab48_48: ;
                            cursor = limit - v_30;
                            if (!(eq_s_b("\u00E7")))
                            {
                                cursor = limit - v_29;
                                goto lab46_46;
                            }
                            bra = cursor;
                            slice_from("c");
                        }
                        lab47_47: ;
                    }
                    lab46_46: ;
                    goto lab22_22;
                }
                lab23_23: ;
                cursor = limit - v_11;
                int v_31 = limit - cursor;
                {
                    ket = cursor;
                    if (!(eq_s_b("s")))
                    {
                        cursor = limit - v_31;
                        goto lab49_49;
                    }
                    bra = cursor;
                    int v_32 = limit - cursor;
                    {
                        {
                            if (!(eq_s_b("Hi")))
                            {
                                goto lab51_51;
                            }
                            goto lab50_50;
                        }
                        lab51_51: ;
                        if (!(out_grouping_b(g_keep_with_s, 97, 232)))
                        {
                            cursor = limit - v_31;
                            goto lab49_49;
                        }
                    }
                    lab50_50: ;
                    cursor = limit - v_32;
                    slice_del();
                }
                lab49_49: ;
                if (cursor < I_pV)
                {
                    goto lab21_21;
                }
                int v_33 = limit_backward;
                limit_backward = I_pV;
                ket = cursor;
                among_var = find_among_b(a_8);
                if (among_var == 0)
                {
                    limit_backward = v_33;
                    goto lab21_21;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        if (I_p2 > cursor)
                        {
                            limit_backward = v_33;
                            goto lab21_21;
                        }
                        {
                            {
                                if (!(eq_s_b("s")))
                                {
                                    goto lab53_53;
                                }
                                goto lab52_52;
                            }
                            lab53_53: ;
                            if (!(eq_s_b("t")))
                            {
                                limit_backward = v_33;
                                goto lab21_21;
                            }
                        }
                        lab52_52: ;
                        slice_del();
                        break;
                    case 2:
                        slice_from("i");
                        break;
                    case 3:
                        slice_del();
                        break;
                }
                limit_backward = v_33;
            }
            lab22_22: ;
        }
        lab21_21: ;
        cursor = limit - v_10;
        int v_34 = limit - cursor;
        {
            int v_35 = limit - cursor;
            if (find_among_b(a_9) == 0)
            {
                goto lab54_54;
            }
            cursor = limit - v_35;
            ket = cursor;
            if (cursor <= limit_backward)
            {
                goto lab54_54;
            }
            cursor--;
            bra = cursor;
            slice_del();
        }
        lab54_54: ;
        cursor = limit - v_34;
        int v_36 = limit - cursor;
        {
            {
                int v_37 = 1;
                while (true)
                {
                    {
                        if (!(out_grouping_b(g_v, 97, 251)))
                        {
                            goto lab56_56;
                        }
                        v_37--;
                        continue;
                    }
                    lab56_56: ;
                    break;
                }
                if (v_37 > 0)
                {
                    goto lab55_55;
                }
            }
            ket = cursor;
            {
                {
                    if (!(eq_s_b("\u00E9")))
                    {
                        goto lab58_58;
                    }
                    goto lab57_57;
                }
                lab58_58: ;
                if (!(eq_s_b("\u00E8")))
                {
                    goto lab55_55;
                }
            }
            lab57_57: ;
            bra = cursor;
            slice_from("e");
        }
        lab55_55: ;
        cursor = limit - v_36;
        cursor = limit_backward;
        int v_38 = cursor;
        {
            while (true)
            {
                int v_39 = cursor;
                {
                    bra = cursor;
                    among_var = find_among(a_1);
                    ket = cursor;
                    switch (among_var)
                    {
                        case 1:
                            slice_from("i");
                            break;
                        case 2:
                            slice_from("u");
                            break;
                        case 3:
                            slice_from("y");
                            break;
                        case 4:
                            slice_from("\u00EB");
                            break;
                        case 5:
                            slice_from("\u00EF");
                            break;
                        case 6:
                            slice_del();
                            break;
                        case 7:
                            if (cursor >= limit)
                            {
                                goto lab60_60;
                            }
                            cursor++;
                            break;
                    }
                    continue;
                }
                lab60_60: ;
                cursor = v_39;
                break;
            }
        }
        cursor = v_38;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is FrenchStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(FrenchStemmer).FullName!.GetHashCode();
    }
}
