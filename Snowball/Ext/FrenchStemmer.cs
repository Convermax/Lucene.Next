// Generated from french.sbl by Snowball 3.0.0 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.py.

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
        new Among("ira", -1, 1),
        new Among("ie", -1, 1),
        new Among("isse", -1, 1),
        new Among("issante", -1, 1),
        new Among("i", -1, 1),
        new Among("irai", 4, 1),
        new Among("ir", -1, 1),
        new Among("iras", -1, 1),
        new Among("ies", -1, 1),
        new Among("\u00EEmes", -1, 1),
        new Among("isses", -1, 1),
        new Among("issantes", -1, 1),
        new Among("\u00EEtes", -1, 1),
        new Among("is", -1, 1),
        new Among("irais", 13, 1),
        new Among("issais", 13, 1),
        new Among("irions", -1, 1),
        new Among("issions", -1, 1),
        new Among("irons", -1, 1),
        new Among("issons", -1, 1),
        new Among("issants", -1, 1),
        new Among("it", -1, 1),
        new Among("irait", 21, 1),
        new Among("issait", 21, 1),
        new Among("issant", -1, 1),
        new Among("iraIent", -1, 1),
        new Among("issaIent", -1, 1),
        new Among("irent", -1, 1),
        new Among("issent", -1, 1),
        new Among("iront", -1, 1),
        new Among("\u00EEt", -1, 1),
        new Among("iriez", -1, 1),
        new Among("issiez", -1, 1),
        new Among("irez", -1, 1),
        new Among("issez", -1, 1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("al", -1, 1),
        new Among("\u00E9pl", -1, -1),
        new Among("auv", -1, -1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("a", -1, 3),
        new Among("era", 0, 2),
        new Among("aise", -1, 4),
        new Among("asse", -1, 3),
        new Among("ante", -1, 3),
        new Among("\u00E9e", -1, 2),
        new Among("ai", -1, 3),
        new Among("erai", 6, 2),
        new Among("er", -1, 2),
        new Among("as", -1, 3),
        new Among("eras", 9, 2),
        new Among("\u00E2mes", -1, 3),
        new Among("aises", -1, 4),
        new Among("asses", -1, 3),
        new Among("antes", -1, 3),
        new Among("\u00E2tes", -1, 3),
        new Among("\u00E9es", -1, 2),
        new Among("ais", -1, 4),
        new Among("eais", 17, 2),
        new Among("erais", 17, 2),
        new Among("ions", -1, 1),
        new Among("erions", 20, 2),
        new Among("assions", 20, 3),
        new Among("erons", -1, 2),
        new Among("ants", -1, 3),
        new Among("\u00E9s", -1, 2),
        new Among("ait", -1, 3),
        new Among("erait", 26, 2),
        new Among("ant", -1, 3),
        new Among("aIent", -1, 3),
        new Among("eraIent", 29, 2),
        new Among("\u00E8rent", -1, 2),
        new Among("assent", -1, 3),
        new Among("eront", -1, 2),
        new Among("\u00E2t", -1, 3),
        new Among("ez", -1, 2),
        new Among("iez", 35, 2),
        new Among("eriez", 36, 2),
        new Among("assiez", 36, 3),
        new Among("erez", 35, 2),
        new Among("\u00E9", -1, 2)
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

    private static readonly char[] g_elision_char = { (char)131, (char)14, (char)3 };

    private static readonly char[] g_keep_with_s =
    {
        (char)1, (char)65, (char)20, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0, (char)0,
        (char)0, (char)0, (char)0, (char)0, (char)128
    };
    private int I_p2;
    private int I_p1;
    private int I_pV;

    private bool r_elisions()
    {
        bra = cursor;
        {
            int v_1 = cursor;
            {
                if (!(in_grouping(g_elision_char, 99, 116)))
                {
                    goto lab1_1;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = v_1;
            if (!(eq_s("qu")))
            {
                return false;
            }
        }
        lab0_0: ;
        if (!(eq_s("'")))
        {
            return false;
        }
        ket = cursor;
        {
            if (cursor < limit)
            {
                goto lab2_2;
            }
            return false;
        }
        lab2_2: ;
        slice_del();
        return true;
    }

    private bool r_prelude()
    {
        while (true)
        {
            int v_1 = cursor;
            {
                while (true)
                {
                    int v_2 = cursor;
                    {
                        {
                            int v_3 = cursor;
                            {
                                if (!(in_grouping(g_v, 97, 251)))
                                {
                                    goto lab4_4;
                                }
                                bra = cursor;
                                {
                                    int v_4 = cursor;
                                    {
                                        if (!(eq_s("u")))
                                        {
                                            goto lab6_6;
                                        }
                                        ket = cursor;
                                        if (!(in_grouping(g_v, 97, 251)))
                                        {
                                            goto lab6_6;
                                        }
                                        slice_from("U");
                                        goto lab5_5;
                                    }
                                    lab6_6: ;
                                    cursor = v_4;
                                    {
                                        if (!(eq_s("i")))
                                        {
                                            goto lab7_7;
                                        }
                                        ket = cursor;
                                        if (!(in_grouping(g_v, 97, 251)))
                                        {
                                            goto lab7_7;
                                        }
                                        slice_from("I");
                                        goto lab5_5;
                                    }
                                    lab7_7: ;
                                    cursor = v_4;
                                    if (!(eq_s("y")))
                                    {
                                        goto lab4_4;
                                    }
                                    ket = cursor;
                                    slice_from("Y");
                                }
                                lab5_5: ;
                                goto lab3_3;
                            }
                            lab4_4: ;
                            cursor = v_3;
                            {
                                bra = cursor;
                                if (!(eq_s("\u00EB")))
                                {
                                    goto lab8_8;
                                }
                                ket = cursor;
                                slice_from("He");
                                goto lab3_3;
                            }
                            lab8_8: ;
                            cursor = v_3;
                            {
                                bra = cursor;
                                if (!(eq_s("\u00EF")))
                                {
                                    goto lab9_9;
                                }
                                ket = cursor;
                                slice_from("Hi");
                                goto lab3_3;
                            }
                            lab9_9: ;
                            cursor = v_3;
                            {
                                bra = cursor;
                                if (!(eq_s("y")))
                                {
                                    goto lab10_10;
                                }
                                ket = cursor;
                                if (!(in_grouping(g_v, 97, 251)))
                                {
                                    goto lab10_10;
                                }
                                slice_from("Y");
                                goto lab3_3;
                            }
                            lab10_10: ;
                            cursor = v_3;
                            if (!(eq_s("q")))
                            {
                                goto lab2_2;
                            }
                            bra = cursor;
                            if (!(eq_s("u")))
                            {
                                goto lab2_2;
                            }
                            ket = cursor;
                            slice_from("U");
                        }
                        lab3_3: ;
                        cursor = v_2;
                        goto golab1_1;
                    }
                    lab2_2: ;
                    cursor = v_2;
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
            cursor = v_1;
            break;
        }
        return true;
    }

    private bool r_mark_regions()
    {
        int among_var;
        I_pV = limit;
        I_p1 = limit;
        I_p2 = limit;
        int v_1 = cursor;
        {
            {
                int v_2 = cursor;
                {
                    if (!(in_grouping(g_v, 97, 251)))
                    {
                        goto lab2_2;
                    }
                    if (!(in_grouping(g_v, 97, 251)))
                    {
                        goto lab2_2;
                    }
                    if (cursor >= limit)
                    {
                        goto lab2_2;
                    }
                    cursor++;
                    goto lab1_1;
                }
                lab2_2: ;
                cursor = v_2;
                {
                    among_var = find_among(a_0);
                    if (among_var == 0)
                    {
                        goto lab3_3;
                    }
                    switch (among_var)
                    {
                        case 1:
                            if (!(in_grouping(g_v, 97, 251)))
                            {
                                goto lab3_3;
                            }
                            break;
                    }
                    goto lab1_1;
                }
                lab3_3: ;
                cursor = v_2;
                if (cursor >= limit)
                {
                    goto lab0_0;
                }
                cursor++;
                if (!go_out_grouping(g_v, 97, 251))
                {
                    goto lab0_0;
                }
                cursor++;
            }
            lab1_1: ;
            I_pV = cursor;
        }
        lab0_0: ;
        cursor = v_1;
        int v_3 = cursor;
        {
            if (!go_out_grouping(g_v, 97, 251))
            {
                goto lab4_4;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 251))
            {
                goto lab4_4;
            }
            cursor++;
            I_p1 = cursor;
            if (!go_out_grouping(g_v, 97, 251))
            {
                goto lab4_4;
            }
            cursor++;
            if (!go_in_grouping(g_v, 97, 251))
            {
                goto lab4_4;
            }
            cursor++;
            I_p2 = cursor;
        }
        lab4_4: ;
        cursor = v_3;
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

    private bool r_RV()
    {
        return I_pV <= cursor;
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
        ket = cursor;
        among_var = find_among_b(a_4);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                if (!r_R2())
                {
                    return false;
                }
                slice_del();
                break;
            case 2:
                if (!r_R2())
                {
                    return false;
                }
                slice_del();
                int v_1 = limit - cursor;
                {
                    ket = cursor;
                    if (!(eq_s_b("ic")))
                    {
                        cursor = limit - v_1;
                        goto lab0_0;
                    }
                    bra = cursor;
                    {
                        int v_2 = limit - cursor;
                        {
                            if (!r_R2())
                            {
                                goto lab2_2;
                            }
                            slice_del();
                            goto lab1_1;
                        }
                        lab2_2: ;
                        cursor = limit - v_2;
                        slice_from("iqU");
                    }
                    lab1_1: ;
                }
                lab0_0: ;
                break;
            case 3:
                if (!r_R2())
                {
                    return false;
                }
                slice_from("log");
                break;
            case 4:
                if (!r_R2())
                {
                    return false;
                }
                slice_from("u");
                break;
            case 5:
                if (!r_R2())
                {
                    return false;
                }
                slice_from("ent");
                break;
            case 6:
                if (!r_RV())
                {
                    return false;
                }
                slice_del();
                int v_3 = limit - cursor;
                {
                    ket = cursor;
                    among_var = find_among_b(a_2);
                    if (among_var == 0)
                    {
                        cursor = limit - v_3;
                        goto lab3_3;
                    }
                    bra = cursor;
                    switch (among_var)
                    {
                        case 1:
                            if (!r_R2())
                            {
                                cursor = limit - v_3;
                                goto lab3_3;
                            }
                            slice_del();
                            ket = cursor;
                            if (!(eq_s_b("at")))
                            {
                                cursor = limit - v_3;
                                goto lab3_3;
                            }
                            bra = cursor;
                            if (!r_R2())
                            {
                                cursor = limit - v_3;
                                goto lab3_3;
                            }
                            slice_del();
                            break;
                        case 2:
                            {
                                int v_4 = limit - cursor;
                                {
                                    if (!r_R2())
                                    {
                                        goto lab5_5;
                                    }
                                    slice_del();
                                    goto lab4_4;
                                }
                                lab5_5: ;
                                cursor = limit - v_4;
                                if (!r_R1())
                                {
                                    cursor = limit - v_3;
                                    goto lab3_3;
                                }
                                slice_from("eux");
                            }
                            lab4_4: ;
                            break;
                        case 3:
                            if (!r_R2())
                            {
                                cursor = limit - v_3;
                                goto lab3_3;
                            }
                            slice_del();
                            break;
                        case 4:
                            if (!r_RV())
                            {
                                cursor = limit - v_3;
                                goto lab3_3;
                            }
                            slice_from("i");
                            break;
                    }
                }
                lab3_3: ;
                break;
            case 7:
                if (!r_R2())
                {
                    return false;
                }
                slice_del();
                int v_5 = limit - cursor;
                {
                    ket = cursor;
                    among_var = find_among_b(a_3);
                    if (among_var == 0)
                    {
                        cursor = limit - v_5;
                        goto lab6_6;
                    }
                    bra = cursor;
                    switch (among_var)
                    {
                        case 1:
                            {
                                int v_6 = limit - cursor;
                                {
                                    if (!r_R2())
                                    {
                                        goto lab8_8;
                                    }
                                    slice_del();
                                    goto lab7_7;
                                }
                                lab8_8: ;
                                cursor = limit - v_6;
                                slice_from("abl");
                            }
                            lab7_7: ;
                            break;
                        case 2:
                            {
                                int v_7 = limit - cursor;
                                {
                                    if (!r_R2())
                                    {
                                        goto lab10_10;
                                    }
                                    slice_del();
                                    goto lab9_9;
                                }
                                lab10_10: ;
                                cursor = limit - v_7;
                                slice_from("iqU");
                            }
                            lab9_9: ;
                            break;
                        case 3:
                            if (!r_R2())
                            {
                                cursor = limit - v_5;
                                goto lab6_6;
                            }
                            slice_del();
                            break;
                    }
                }
                lab6_6: ;
                break;
            case 8:
                if (!r_R2())
                {
                    return false;
                }
                slice_del();
                int v_8 = limit - cursor;
                {
                    ket = cursor;
                    if (!(eq_s_b("at")))
                    {
                        cursor = limit - v_8;
                        goto lab11_11;
                    }
                    bra = cursor;
                    if (!r_R2())
                    {
                        cursor = limit - v_8;
                        goto lab11_11;
                    }
                    slice_del();
                    ket = cursor;
                    if (!(eq_s_b("ic")))
                    {
                        cursor = limit - v_8;
                        goto lab11_11;
                    }
                    bra = cursor;
                    {
                        int v_9 = limit - cursor;
                        {
                            if (!r_R2())
                            {
                                goto lab13_13;
                            }
                            slice_del();
                            goto lab12_12;
                        }
                        lab13_13: ;
                        cursor = limit - v_9;
                        slice_from("iqU");
                    }
                    lab12_12: ;
                }
                lab11_11: ;
                break;
            case 9:
                slice_from("eau");
                break;
            case 10:
                if (!r_R1())
                {
                    return false;
                }
                slice_from("al");
                break;
            case 11:
                if (!(in_grouping_b(g_oux_ending, 98, 112)))
                {
                    return false;
                }
                slice_from("ou");
                break;
            case 12:
                {
                    int v_10 = limit - cursor;
                    {
                        if (!r_R2())
                        {
                            goto lab15_15;
                        }
                        slice_del();
                        goto lab14_14;
                    }
                    lab15_15: ;
                    cursor = limit - v_10;
                    if (!r_R1())
                    {
                        return false;
                    }
                    slice_from("eux");
                }
                lab14_14: ;
                break;
            case 13:
                if (!r_R1())
                {
                    return false;
                }
                if (!(out_grouping_b(g_v, 97, 251)))
                {
                    return false;
                }
                slice_del();
                break;
            case 14:
                if (!r_RV())
                {
                    return false;
                }
                slice_from("ant");
                return false;
            case 15:
                if (!r_RV())
                {
                    return false;
                }
                slice_from("ent");
                return false;
            case 16:
                int v_11 = limit - cursor;
                if (!(in_grouping_b(g_v, 97, 251)))
                {
                    return false;
                }
                if (!r_RV())
                {
                    return false;
                }
                cursor = limit - v_11;
                slice_del();
                return false;
        }
        return true;
    }

    private bool r_i_verb_suffix()
    {
        if (cursor < I_pV)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_pV;
        ket = cursor;
        if (find_among_b(a_5) == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        {
            int v_2 = limit - cursor;
            {
                if (!(eq_s_b("H")))
                {
                    goto lab0_0;
                }
                limit_backward = v_1;
                return false;
            }
            lab0_0: ;
            cursor = limit - v_2;
        }
        if (!(out_grouping_b(g_v, 97, 251)))
        {
            limit_backward = v_1;
            return false;
        }
        slice_del();
        limit_backward = v_1;
        return true;
    }

    private bool r_verb_suffix()
    {
        int among_var;
        if (cursor < I_pV)
        {
            return false;
        }
        int v_1 = limit_backward;
        limit_backward = I_pV;
        ket = cursor;
        among_var = find_among_b(a_7);
        if (among_var == 0)
        {
            limit_backward = v_1;
            return false;
        }
        bra = cursor;
        limit_backward = v_1;
        switch (among_var)
        {
            case 1:
                if (!r_R2())
                {
                    return false;
                }
                slice_del();
                break;
            case 2:
                slice_del();
                break;
            case 3:
                int v_2 = limit - cursor;
                {
                    if (!(eq_s_b("e")))
                    {
                        cursor = limit - v_2;
                        goto lab0_0;
                    }
                    if (!r_RV())
                    {
                        cursor = limit - v_2;
                        goto lab0_0;
                    }
                    bra = cursor;
                }
                lab0_0: ;
                slice_del();
                break;
            case 4:
                {
                    int v_3 = limit - cursor;
                    {
                        among_var = find_among_b(a_6);
                        if (among_var == 0)
                        {
                            goto lab1_1;
                        }
                        switch (among_var)
                        {
                            case 1:
                                if (cursor <= limit_backward)
                                {
                                    goto lab1_1;
                                }
                                cursor--;
                                if (cursor > limit_backward)
                                {
                                    goto lab1_1;
                                }
                                break;
                        }
                        return false;
                    }
                    lab1_1: ;
                    cursor = limit - v_3;
                }
                slice_del();
                break;
        }
        return true;
    }

    private bool r_residual_suffix()
    {
        int among_var;
        int v_1 = limit - cursor;
        {
            ket = cursor;
            if (!(eq_s_b("s")))
            {
                cursor = limit - v_1;
                goto lab0_0;
            }
            bra = cursor;
            int v_2 = limit - cursor;
            {
                int v_3 = limit - cursor;
                {
                    if (!(eq_s_b("Hi")))
                    {
                        goto lab2_2;
                    }
                    goto lab1_1;
                }
                lab2_2: ;
                cursor = limit - v_3;
                if (!(out_grouping_b(g_keep_with_s, 97, 232)))
                {
                    cursor = limit - v_1;
                    goto lab0_0;
                }
            }
            lab1_1: ;
            cursor = limit - v_2;
            slice_del();
        }
        lab0_0: ;
        if (cursor < I_pV)
        {
            return false;
        }
        int v_4 = limit_backward;
        limit_backward = I_pV;
        ket = cursor;
        among_var = find_among_b(a_8);
        if (among_var == 0)
        {
            limit_backward = v_4;
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                if (!r_R2())
                {
                    limit_backward = v_4;
                    return false;
                }
                {
                    int v_5 = limit - cursor;
                    {
                        if (!(eq_s_b("s")))
                        {
                            goto lab4_4;
                        }
                        goto lab3_3;
                    }
                    lab4_4: ;
                    cursor = limit - v_5;
                    if (!(eq_s_b("t")))
                    {
                        limit_backward = v_4;
                        return false;
                    }
                }
                lab3_3: ;
                slice_del();
                break;
            case 2:
                slice_from("i");
                break;
            case 3:
                slice_del();
                break;
        }
        limit_backward = v_4;
        return true;
    }

    private bool r_un_double()
    {
        int v_1 = limit - cursor;
        if (find_among_b(a_9) == 0)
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

    private bool r_un_accent()
    {
        {
            int v_1 = 1;
            while (true)
            {
                {
                    if (!(out_grouping_b(g_v, 97, 251)))
                    {
                        goto lab0_0;
                    }
                    v_1--;
                    continue;
                }
                lab0_0: ;
                break;
            }
            if (v_1 > 0)
            {
                return false;
            }
        }
        ket = cursor;
        {
            int v_2 = limit - cursor;
            {
                if (!(eq_s_b("\u00E9")))
                {
                    goto lab2_2;
                }
                goto lab1_1;
            }
            lab2_2: ;
            cursor = limit - v_2;
            if (!(eq_s_b("\u00E8")))
            {
                return false;
            }
        }
        lab1_1: ;
        bra = cursor;
        slice_from("e");
        return true;
    }

    public override bool Stem()
    {
        int v_1 = cursor;
        r_elisions();
        cursor = v_1;
        int v_2 = cursor;
        r_prelude();
        cursor = v_2;
        r_mark_regions();
        limit_backward = cursor;
        cursor = limit;
        int v_3 = limit - cursor;
        {
            {
                int v_4 = limit - cursor;
                {
                    int v_5 = limit - cursor;
                    {
                        int v_6 = limit - cursor;
                        {
                            if (!r_standard_suffix())
                            {
                                goto lab4_4;
                            }
                            goto lab3_3;
                        }
                        lab4_4: ;
                        cursor = limit - v_6;
                        {
                            if (!r_i_verb_suffix())
                            {
                                goto lab5_5;
                            }
                            goto lab3_3;
                        }
                        lab5_5: ;
                        cursor = limit - v_6;
                        if (!r_verb_suffix())
                        {
                            goto lab2_2;
                        }
                    }
                    lab3_3: ;
                    cursor = limit - v_5;
                    int v_7 = limit - cursor;
                    {
                        ket = cursor;
                        {
                            int v_8 = limit - cursor;
                            {
                                if (!(eq_s_b("Y")))
                                {
                                    goto lab8_8;
                                }
                                bra = cursor;
                                slice_from("i");
                                goto lab7_7;
                            }
                            lab8_8: ;
                            cursor = limit - v_8;
                            if (!(eq_s_b("\u00E7")))
                            {
                                cursor = limit - v_7;
                                goto lab6_6;
                            }
                            bra = cursor;
                            slice_from("c");
                        }
                        lab7_7: ;
                    }
                    lab6_6: ;
                    goto lab1_1;
                }
                lab2_2: ;
                cursor = limit - v_4;
                if (!r_residual_suffix())
                {
                    goto lab0_0;
                }
            }
            lab1_1: ;
        }
        lab0_0: ;
        cursor = limit - v_3;
        int v_9 = limit - cursor;
        r_un_double();
        cursor = limit - v_9;
        int v_10 = limit - cursor;
        r_un_accent();
        cursor = limit - v_10;
        cursor = limit_backward;
        int v_11 = cursor;
        r_postlude();
        cursor = v_11;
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
