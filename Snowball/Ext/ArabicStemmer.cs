// Generated from arabic.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class ArabicStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("\u0640", -1, 1),
        new Among("\u064B", -1, 1),
        new Among("\u064C", -1, 1),
        new Among("\u064D", -1, 1),
        new Among("\u064E", -1, 1),
        new Among("\u064F", -1, 1),
        new Among("\u0650", -1, 1),
        new Among("\u0651", -1, 1),
        new Among("\u0652", -1, 1),
        new Among("\u0660", -1, 2),
        new Among("\u0661", -1, 3),
        new Among("\u0662", -1, 4),
        new Among("\u0663", -1, 5),
        new Among("\u0664", -1, 6),
        new Among("\u0665", -1, 7),
        new Among("\u0666", -1, 8),
        new Among("\u0667", -1, 9),
        new Among("\u0668", -1, 10),
        new Among("\u0669", -1, 11),
        new Among("\uFE80", -1, 12),
        new Among("\uFE81", -1, 16),
        new Among("\uFE82", -1, 16),
        new Among("\uFE83", -1, 13),
        new Among("\uFE84", -1, 13),
        new Among("\uFE85", -1, 17),
        new Among("\uFE86", -1, 17),
        new Among("\uFE87", -1, 14),
        new Among("\uFE88", -1, 14),
        new Among("\uFE89", -1, 15),
        new Among("\uFE8A", -1, 15),
        new Among("\uFE8B", -1, 15),
        new Among("\uFE8C", -1, 15),
        new Among("\uFE8D", -1, 18),
        new Among("\uFE8E", -1, 18),
        new Among("\uFE8F", -1, 19),
        new Among("\uFE90", -1, 19),
        new Among("\uFE91", -1, 19),
        new Among("\uFE92", -1, 19),
        new Among("\uFE93", -1, 20),
        new Among("\uFE94", -1, 20),
        new Among("\uFE95", -1, 21),
        new Among("\uFE96", -1, 21),
        new Among("\uFE97", -1, 21),
        new Among("\uFE98", -1, 21),
        new Among("\uFE99", -1, 22),
        new Among("\uFE9A", -1, 22),
        new Among("\uFE9B", -1, 22),
        new Among("\uFE9C", -1, 22),
        new Among("\uFE9D", -1, 23),
        new Among("\uFE9E", -1, 23),
        new Among("\uFE9F", -1, 23),
        new Among("\uFEA0", -1, 23),
        new Among("\uFEA1", -1, 24),
        new Among("\uFEA2", -1, 24),
        new Among("\uFEA3", -1, 24),
        new Among("\uFEA4", -1, 24),
        new Among("\uFEA5", -1, 25),
        new Among("\uFEA6", -1, 25),
        new Among("\uFEA7", -1, 25),
        new Among("\uFEA8", -1, 25),
        new Among("\uFEA9", -1, 26),
        new Among("\uFEAA", -1, 26),
        new Among("\uFEAB", -1, 27),
        new Among("\uFEAC", -1, 27),
        new Among("\uFEAD", -1, 28),
        new Among("\uFEAE", -1, 28),
        new Among("\uFEAF", -1, 29),
        new Among("\uFEB0", -1, 29),
        new Among("\uFEB1", -1, 30),
        new Among("\uFEB2", -1, 30),
        new Among("\uFEB3", -1, 30),
        new Among("\uFEB4", -1, 30),
        new Among("\uFEB5", -1, 31),
        new Among("\uFEB6", -1, 31),
        new Among("\uFEB7", -1, 31),
        new Among("\uFEB8", -1, 31),
        new Among("\uFEB9", -1, 32),
        new Among("\uFEBA", -1, 32),
        new Among("\uFEBB", -1, 32),
        new Among("\uFEBC", -1, 32),
        new Among("\uFEBD", -1, 33),
        new Among("\uFEBE", -1, 33),
        new Among("\uFEBF", -1, 33),
        new Among("\uFEC0", -1, 33),
        new Among("\uFEC1", -1, 34),
        new Among("\uFEC2", -1, 34),
        new Among("\uFEC3", -1, 34),
        new Among("\uFEC4", -1, 34),
        new Among("\uFEC5", -1, 35),
        new Among("\uFEC6", -1, 35),
        new Among("\uFEC7", -1, 35),
        new Among("\uFEC8", -1, 35),
        new Among("\uFEC9", -1, 36),
        new Among("\uFECA", -1, 36),
        new Among("\uFECB", -1, 36),
        new Among("\uFECC", -1, 36),
        new Among("\uFECD", -1, 37),
        new Among("\uFECE", -1, 37),
        new Among("\uFECF", -1, 37),
        new Among("\uFED0", -1, 37),
        new Among("\uFED1", -1, 38),
        new Among("\uFED2", -1, 38),
        new Among("\uFED3", -1, 38),
        new Among("\uFED4", -1, 38),
        new Among("\uFED5", -1, 39),
        new Among("\uFED6", -1, 39),
        new Among("\uFED7", -1, 39),
        new Among("\uFED8", -1, 39),
        new Among("\uFED9", -1, 40),
        new Among("\uFEDA", -1, 40),
        new Among("\uFEDB", -1, 40),
        new Among("\uFEDC", -1, 40),
        new Among("\uFEDD", -1, 41),
        new Among("\uFEDE", -1, 41),
        new Among("\uFEDF", -1, 41),
        new Among("\uFEE0", -1, 41),
        new Among("\uFEE1", -1, 42),
        new Among("\uFEE2", -1, 42),
        new Among("\uFEE3", -1, 42),
        new Among("\uFEE4", -1, 42),
        new Among("\uFEE5", -1, 43),
        new Among("\uFEE6", -1, 43),
        new Among("\uFEE7", -1, 43),
        new Among("\uFEE8", -1, 43),
        new Among("\uFEE9", -1, 44),
        new Among("\uFEEA", -1, 44),
        new Among("\uFEEB", -1, 44),
        new Among("\uFEEC", -1, 44),
        new Among("\uFEED", -1, 45),
        new Among("\uFEEE", -1, 45),
        new Among("\uFEEF", -1, 46),
        new Among("\uFEF0", -1, 46),
        new Among("\uFEF1", -1, 47),
        new Among("\uFEF2", -1, 47),
        new Among("\uFEF3", -1, 47),
        new Among("\uFEF4", -1, 47),
        new Among("\uFEF5", -1, 51),
        new Among("\uFEF6", -1, 51),
        new Among("\uFEF7", -1, 49),
        new Among("\uFEF8", -1, 49),
        new Among("\uFEF9", -1, 50),
        new Among("\uFEFA", -1, 50),
        new Among("\uFEFB", -1, 48),
        new Among("\uFEFC", -1, 48)
    };

    private static readonly Among[] a_1 =
    {
        new Among("\u0622", -1, -1),
        new Among("\u0623", -1, -1),
        new Among("\u0624", -1, -1),
        new Among("\u0625", -1, -1),
        new Among("\u0626", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("\u0622", -1, 1),
        new Among("\u0623", -1, 1),
        new Among("\u0624", -1, 2),
        new Among("\u0625", -1, 1),
        new Among("\u0626", -1, 3)
    };

    private static readonly Among[] a_3 =
    {
        new Among("\u0627\u0644", -1, 2),
        new Among("\u0628\u0627\u0644", -1, 1),
        new Among("\u0643\u0627\u0644", -1, 1),
        new Among("\u0644\u0644", -1, 2)
    };

    private static readonly Among[] a_4 =
    {
        new Among("\u0623\u0622", -1, 2),
        new Among("\u0623\u0623", -1, 1),
        new Among("\u0623\u0624", -1, 1),
        new Among("\u0623\u0625", -1, 4),
        new Among("\u0623\u0627", -1, 3)
    };

    private static readonly Among[] a_5 =
    {
        new Among("\u0641", -1, -1),
        new Among("\u0648", -1, -1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("\u0627\u0644", -1, 2),
        new Among("\u0628\u0627\u0644", -1, 1),
        new Among("\u0643\u0627\u0644", -1, 1),
        new Among("\u0644\u0644", -1, 2)
    };

    private static readonly Among[] a_7 =
    {
        new Among("\u0628", -1, 1),
        new Among("\u0628\u0627", 0, -1),
        new Among("\u0628\u0628", 0, 2),
        new Among("\u0643\u0643", -1, 3)
    };

    private static readonly Among[] a_8 =
    {
        new Among("\u0633\u0623", -1, 4),
        new Among("\u0633\u062A", -1, 2),
        new Among("\u0633\u0646", -1, 3),
        new Among("\u0633\u064A", -1, 1)
    };

    private static readonly Among[] a_9 =
    {
        new Among("\u062A\u0633\u062A", -1, -1),
        new Among("\u0646\u0633\u062A", -1, -1),
        new Among("\u064A\u0633\u062A", -1, -1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("\u0643\u0645\u0627", -1, 3),
        new Among("\u0647\u0645\u0627", -1, 3),
        new Among("\u0646\u0627", -1, 2),
        new Among("\u0647\u0627", -1, 2),
        new Among("\u0643", -1, 1),
        new Among("\u0643\u0645", -1, 2),
        new Among("\u0647\u0645", -1, 2),
        new Among("\u0647\u0646", -1, 2),
        new Among("\u0647", -1, 1),
        new Among("\u064A", -1, 1)
    };

    private static readonly Among[] a_11 =
    {
        new Among("\u0627", -1, -1),
        new Among("\u0648", -1, -1),
        new Among("\u064A", -1, -1)
    };

    private static readonly Among[] a_12 =
    {
        new Among("\u0643\u0645\u0627", -1, 3),
        new Among("\u0647\u0645\u0627", -1, 3),
        new Among("\u0646\u0627", -1, 2),
        new Among("\u0647\u0627", -1, 2),
        new Among("\u0643", -1, 1),
        new Among("\u0643\u0645", -1, 2),
        new Among("\u0647\u0645", -1, 2),
        new Among("\u0643\u0646", -1, 2),
        new Among("\u0647\u0646", -1, 2),
        new Among("\u0647", -1, 1),
        new Among("\u0643\u0645\u0648", -1, 3),
        new Among("\u0646\u064A", -1, 2)
    };

    private static readonly Among[] a_13 =
    {
        new Among("\u0627", -1, 1),
        new Among("\u062A\u0627", 0, 2),
        new Among("\u062A\u0645\u0627", 0, 3),
        new Among("\u0646\u0627", 0, 2),
        new Among("\u062A", -1, 1),
        new Among("\u0646", -1, 1),
        new Among("\u0627\u0646", 5, 3),
        new Among("\u062A\u0646", 5, 2),
        new Among("\u0648\u0646", 5, 3),
        new Among("\u064A\u0646", 5, 3),
        new Among("\u064A", -1, 1)
    };

    private static readonly Among[] a_14 =
    {
        new Among("\u0648\u0627", -1, -1),
        new Among("\u062A\u0645", -1, -1)
    };

    private static readonly Among[] a_15 =
    {
        new Among("\u0648", -1, 1),
        new Among("\u062A\u0645\u0648", 0, 2)
    };

    private bool r_Suffix_Noun_Step2a()
    {
        ket = cursor;
        if (find_among_b(a_11) == 0)
        {
            return false;
        }
        bra = cursor;
        if (length < 5)
        {
            return false;
        }
        slice_del();
        return true;
    }

    private bool r_Suffix_Noun_Step2b()
    {
        ket = cursor;
        if (!(eq_s_b("\u0627\u062A")))
        {
            return false;
        }
        bra = cursor;
        if (length < 5)
        {
            return false;
        }
        slice_del();
        return true;
    }

    private bool r_Suffix_Noun_Step2c1()
    {
        ket = cursor;
        if (!(eq_s_b("\u062A")))
        {
            return false;
        }
        bra = cursor;
        if (length < 4)
        {
            return false;
        }
        slice_del();
        return true;
    }

    private bool r_Suffix_Verb_Step2a()
    {
        int among_var;
        ket = cursor;
        among_var = find_among_b(a_13);
        if (among_var == 0)
        {
            return false;
        }
        bra = cursor;
        switch (among_var)
        {
            case 1:
                if (length < 4)
                {
                    return false;
                }
                break;
            case 2:
                if (length < 5)
                {
                    return false;
                }
                break;
            case 3:
                if (length < 6)
                {
                    return false;
                }
                break;
        }
        slice_del();
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        bool B_is_defined;
        bool B_is_verb;
        bool B_is_noun;
        B_is_noun = true;
        B_is_verb = true;
        B_is_defined = false;
        int v_1 = cursor;
        {
            bra = cursor;
            among_var = find_among(a_3);
            if (among_var == 0)
            {
                goto lab0_0;
            }
            ket = cursor;
            switch (among_var)
            {
                case 1:
                    if (length < 5)
                    {
                        goto lab0_0;
                    }
                    break;
                case 2:
                    if (length < 4)
                    {
                        goto lab0_0;
                    }
                    break;
            }
            B_is_noun = true;
            B_is_verb = false;
            B_is_defined = true;
        }
        lab0_0: ;
        cursor = v_1;
        {
            int v_2 = cursor;
            {
                while (true)
                {
                    int v_3 = cursor;
                    {
                        {
                            int v_4 = cursor;
                            {
                                bra = cursor;
                                among_var = find_among(a_0);
                                if (among_var == 0)
                                {
                                    goto lab5_5;
                                }
                                ket = cursor;
                                switch (among_var)
                                {
                                    case 1:
                                        slice_del();
                                        break;
                                    case 2:
                                        slice_from("0");
                                        break;
                                    case 3:
                                        slice_from("1");
                                        break;
                                    case 4:
                                        slice_from("2");
                                        break;
                                    case 5:
                                        slice_from("3");
                                        break;
                                    case 6:
                                        slice_from("4");
                                        break;
                                    case 7:
                                        slice_from("5");
                                        break;
                                    case 8:
                                        slice_from("6");
                                        break;
                                    case 9:
                                        slice_from("7");
                                        break;
                                    case 10:
                                        slice_from("8");
                                        break;
                                    case 11:
                                        slice_from("9");
                                        break;
                                    case 12:
                                        slice_from("\u0621");
                                        break;
                                    case 13:
                                        slice_from("\u0623");
                                        break;
                                    case 14:
                                        slice_from("\u0625");
                                        break;
                                    case 15:
                                        slice_from("\u0626");
                                        break;
                                    case 16:
                                        slice_from("\u0622");
                                        break;
                                    case 17:
                                        slice_from("\u0624");
                                        break;
                                    case 18:
                                        slice_from("\u0627");
                                        break;
                                    case 19:
                                        slice_from("\u0628");
                                        break;
                                    case 20:
                                        slice_from("\u0629");
                                        break;
                                    case 21:
                                        slice_from("\u062A");
                                        break;
                                    case 22:
                                        slice_from("\u062B");
                                        break;
                                    case 23:
                                        slice_from("\u062C");
                                        break;
                                    case 24:
                                        slice_from("\u062D");
                                        break;
                                    case 25:
                                        slice_from("\u062E");
                                        break;
                                    case 26:
                                        slice_from("\u062F");
                                        break;
                                    case 27:
                                        slice_from("\u0630");
                                        break;
                                    case 28:
                                        slice_from("\u0631");
                                        break;
                                    case 29:
                                        slice_from("\u0632");
                                        break;
                                    case 30:
                                        slice_from("\u0633");
                                        break;
                                    case 31:
                                        slice_from("\u0634");
                                        break;
                                    case 32:
                                        slice_from("\u0635");
                                        break;
                                    case 33:
                                        slice_from("\u0636");
                                        break;
                                    case 34:
                                        slice_from("\u0637");
                                        break;
                                    case 35:
                                        slice_from("\u0638");
                                        break;
                                    case 36:
                                        slice_from("\u0639");
                                        break;
                                    case 37:
                                        slice_from("\u063A");
                                        break;
                                    case 38:
                                        slice_from("\u0641");
                                        break;
                                    case 39:
                                        slice_from("\u0642");
                                        break;
                                    case 40:
                                        slice_from("\u0643");
                                        break;
                                    case 41:
                                        slice_from("\u0644");
                                        break;
                                    case 42:
                                        slice_from("\u0645");
                                        break;
                                    case 43:
                                        slice_from("\u0646");
                                        break;
                                    case 44:
                                        slice_from("\u0647");
                                        break;
                                    case 45:
                                        slice_from("\u0648");
                                        break;
                                    case 46:
                                        slice_from("\u0649");
                                        break;
                                    case 47:
                                        slice_from("\u064A");
                                        break;
                                    case 48:
                                        slice_from("\u0644\u0627");
                                        break;
                                    case 49:
                                        slice_from("\u0644\u0623");
                                        break;
                                    case 50:
                                        slice_from("\u0644\u0625");
                                        break;
                                    case 51:
                                        slice_from("\u0644\u0622");
                                        break;
                                }
                                goto lab4_4;
                            }
                            lab5_5: ;
                            cursor = v_4;
                            if (cursor >= limit)
                            {
                                goto lab3_3;
                            }
                            cursor++;
                        }
                        lab4_4: ;
                        continue;
                    }
                    lab3_3: ;
                    cursor = v_3;
                    break;
                }
            }
            cursor = v_2;
        }
        limit_backward = cursor;
        cursor = limit;
        int v_5 = limit - cursor;
        {
            {
                int v_6 = limit - cursor;
                {
                    if (!B_is_verb)
                    {
                        goto lab8_8;
                    }
                    {
                        int v_7 = limit - cursor;
                        {
                            {
                                int v_8 = 1;
                                while (true)
                                {
                                    int v_9 = limit - cursor;
                                    {
                                        ket = cursor;
                                        among_var = find_among_b(a_12);
                                        if (among_var == 0)
                                        {
                                            goto lab11_11;
                                        }
                                        bra = cursor;
                                        switch (among_var)
                                        {
                                            case 1:
                                                if (length < 4)
                                                {
                                                    goto lab11_11;
                                                }
                                                break;
                                            case 2:
                                                if (length < 5)
                                                {
                                                    goto lab11_11;
                                                }
                                                break;
                                            case 3:
                                                if (length < 6)
                                                {
                                                    goto lab11_11;
                                                }
                                                break;
                                        }
                                        slice_del();
                                        v_8--;
                                        continue;
                                    }
                                    lab11_11: ;
                                    cursor = limit - v_9;
                                    break;
                                }
                                if (v_8 > 0)
                                {
                                    goto lab10_10;
                                }
                            }
                            {
                                int v_10 = limit - cursor;
                                {
                                    if (!r_Suffix_Verb_Step2a())
                                    {
                                        goto lab13_13;
                                    }
                                    goto lab12_12;
                                }
                                lab13_13: ;
                                cursor = limit - v_10;
                                {
                                    ket = cursor;
                                    among_var = find_among_b(a_15);
                                    if (among_var == 0)
                                    {
                                        goto lab14_14;
                                    }
                                    bra = cursor;
                                    switch (among_var)
                                    {
                                        case 1:
                                            if (length < 4)
                                            {
                                                goto lab14_14;
                                            }
                                            break;
                                        case 2:
                                            if (length < 6)
                                            {
                                                goto lab14_14;
                                            }
                                            break;
                                    }
                                    slice_del();
                                    goto lab12_12;
                                }
                                lab14_14: ;
                                cursor = limit - v_10;
                                if (cursor <= limit_backward)
                                {
                                    goto lab10_10;
                                }
                                cursor--;
                            }
                            lab12_12: ;
                            goto lab9_9;
                        }
                        lab10_10: ;
                        cursor = limit - v_7;
                        {
                            ket = cursor;
                            if (find_among_b(a_14) == 0)
                            {
                                goto lab15_15;
                            }
                            bra = cursor;
                            if (length < 5)
                            {
                                goto lab15_15;
                            }
                            slice_del();
                            goto lab9_9;
                        }
                        lab15_15: ;
                        cursor = limit - v_7;
                        if (!r_Suffix_Verb_Step2a())
                        {
                            goto lab8_8;
                        }
                    }
                    lab9_9: ;
                    goto lab7_7;
                }
                lab8_8: ;
                cursor = limit - v_6;
                {
                    if (!B_is_noun)
                    {
                        goto lab16_16;
                    }
                    int v_11 = limit - cursor;
                    {
                        {
                            int v_12 = limit - cursor;
                            {
                                ket = cursor;
                                if (!(eq_s_b("\u0629")))
                                {
                                    goto lab19_19;
                                }
                                bra = cursor;
                                if (length < 4)
                                {
                                    goto lab19_19;
                                }
                                slice_del();
                                goto lab18_18;
                            }
                            lab19_19: ;
                            cursor = limit - v_12;
                            {
                                if (B_is_defined)
                                {
                                    goto lab20_20;
                                }
                                ket = cursor;
                                among_var = find_among_b(a_10);
                                if (among_var == 0)
                                {
                                    goto lab20_20;
                                }
                                bra = cursor;
                                switch (among_var)
                                {
                                    case 1:
                                        if (length < 4)
                                        {
                                            goto lab20_20;
                                        }
                                        break;
                                    case 2:
                                        if (length < 5)
                                        {
                                            goto lab20_20;
                                        }
                                        break;
                                    case 3:
                                        if (length < 6)
                                        {
                                            goto lab20_20;
                                        }
                                        break;
                                }
                                slice_del();
                                {
                                    int v_13 = limit - cursor;
                                    {
                                        if (!r_Suffix_Noun_Step2a())
                                        {
                                            goto lab22_22;
                                        }
                                        goto lab21_21;
                                    }
                                    lab22_22: ;
                                    cursor = limit - v_13;
                                    {
                                        if (!r_Suffix_Noun_Step2b())
                                        {
                                            goto lab23_23;
                                        }
                                        goto lab21_21;
                                    }
                                    lab23_23: ;
                                    cursor = limit - v_13;
                                    {
                                        if (!r_Suffix_Noun_Step2c1())
                                        {
                                            goto lab24_24;
                                        }
                                        goto lab21_21;
                                    }
                                    lab24_24: ;
                                    cursor = limit - v_13;
                                    if (cursor <= limit_backward)
                                    {
                                        goto lab20_20;
                                    }
                                    cursor--;
                                }
                                lab21_21: ;
                                goto lab18_18;
                            }
                            lab20_20: ;
                            cursor = limit - v_12;
                            {
                                ket = cursor;
                                if (!(eq_s_b("\u0646")))
                                {
                                    goto lab25_25;
                                }
                                bra = cursor;
                                if (length < 6)
                                {
                                    goto lab25_25;
                                }
                                slice_del();
                                {
                                    int v_14 = limit - cursor;
                                    {
                                        if (!r_Suffix_Noun_Step2a())
                                        {
                                            goto lab27_27;
                                        }
                                        goto lab26_26;
                                    }
                                    lab27_27: ;
                                    cursor = limit - v_14;
                                    {
                                        if (!r_Suffix_Noun_Step2b())
                                        {
                                            goto lab28_28;
                                        }
                                        goto lab26_26;
                                    }
                                    lab28_28: ;
                                    cursor = limit - v_14;
                                    if (!r_Suffix_Noun_Step2c1())
                                    {
                                        goto lab25_25;
                                    }
                                }
                                lab26_26: ;
                                goto lab18_18;
                            }
                            lab25_25: ;
                            cursor = limit - v_12;
                            {
                                if (B_is_defined)
                                {
                                    goto lab29_29;
                                }
                                if (!r_Suffix_Noun_Step2a())
                                {
                                    goto lab29_29;
                                }
                                goto lab18_18;
                            }
                            lab29_29: ;
                            cursor = limit - v_12;
                            if (!r_Suffix_Noun_Step2b())
                            {
                                cursor = limit - v_11;
                                goto lab17_17;
                            }
                        }
                        lab18_18: ;
                    }
                    lab17_17: ;
                    ket = cursor;
                    if (!(eq_s_b("\u064A")))
                    {
                        goto lab16_16;
                    }
                    bra = cursor;
                    if (length < 3)
                    {
                        goto lab16_16;
                    }
                    slice_del();
                    goto lab7_7;
                }
                lab16_16: ;
                cursor = limit - v_6;
                ket = cursor;
                if (!(eq_s_b("\u0649")))
                {
                    goto lab6_6;
                }
                bra = cursor;
                slice_from("\u064A");
            }
            lab7_7: ;
        }
        lab6_6: ;
        cursor = limit - v_5;
        cursor = limit_backward;
        int v_15 = cursor;
        {
            int v_16 = cursor;
            {
                bra = cursor;
                among_var = find_among(a_4);
                if (among_var == 0)
                {
                    cursor = v_16;
                    goto lab31_31;
                }
                ket = cursor;
                if (length < 4)
                {
                    cursor = v_16;
                    goto lab31_31;
                }
                switch (among_var)
                {
                    case 1:
                        slice_from("\u0623");
                        break;
                    case 2:
                        slice_from("\u0622");
                        break;
                    case 3:
                        slice_from("\u0627");
                        break;
                    case 4:
                        slice_from("\u0625");
                        break;
                }
            }
            lab31_31: ;
            int v_17 = cursor;
            {
                bra = cursor;
                if (find_among(a_5) == 0)
                {
                    cursor = v_17;
                    goto lab32_32;
                }
                ket = cursor;
                if (length < 4)
                {
                    cursor = v_17;
                    goto lab32_32;
                }
                {
                    if (!(eq_s("\u0627")))
                    {
                        goto lab33_33;
                    }
                    cursor = v_17;
                    goto lab32_32;
                }
                lab33_33: ;
                slice_del();
            }
            lab32_32: ;
            {
                int v_18 = cursor;
                {
                    bra = cursor;
                    among_var = find_among(a_6);
                    if (among_var == 0)
                    {
                        goto lab35_35;
                    }
                    ket = cursor;
                    switch (among_var)
                    {
                        case 1:
                            if (length < 6)
                            {
                                goto lab35_35;
                            }
                            break;
                        case 2:
                            if (length < 5)
                            {
                                goto lab35_35;
                            }
                            break;
                    }
                    slice_del();
                    goto lab34_34;
                }
                lab35_35: ;
                cursor = v_18;
                {
                    if (!B_is_noun)
                    {
                        goto lab36_36;
                    }
                    bra = cursor;
                    among_var = find_among(a_7);
                    if (among_var == 0)
                    {
                        goto lab36_36;
                    }
                    ket = cursor;
                    switch (among_var)
                    {
                        case 1:
                            if (length < 4)
                            {
                                goto lab36_36;
                            }
                            slice_del();
                            break;
                        case 2:
                            if (length < 4)
                            {
                                goto lab36_36;
                            }
                            slice_from("\u0628");
                            break;
                        case 3:
                            if (length < 4)
                            {
                                goto lab36_36;
                            }
                            slice_from("\u0643");
                            break;
                    }
                    goto lab34_34;
                }
                lab36_36: ;
                cursor = v_18;
                if (!B_is_verb)
                {
                    goto lab30_30;
                }
                int v_19 = cursor;
                {
                    bra = cursor;
                    among_var = find_among(a_8);
                    if (among_var == 0)
                    {
                        cursor = v_19;
                        goto lab37_37;
                    }
                    ket = cursor;
                    if (length < 5)
                    {
                        cursor = v_19;
                        goto lab37_37;
                    }
                    switch (among_var)
                    {
                        case 1:
                            slice_from("\u064A");
                            break;
                        case 2:
                            slice_from("\u062A");
                            break;
                        case 3:
                            slice_from("\u0646");
                            break;
                        case 4:
                            slice_from("\u0623");
                            break;
                    }
                }
                lab37_37: ;
                bra = cursor;
                if (find_among(a_9) == 0)
                {
                    goto lab30_30;
                }
                ket = cursor;
                if (length < 5)
                {
                    goto lab30_30;
                }
                B_is_verb = true;
                B_is_noun = false;
                slice_from("\u0627\u0633\u062A");
            }
            lab34_34: ;
        }
        lab30_30: ;
        cursor = v_15;
        {
            int v_20 = cursor;
            {
                limit_backward = cursor;
                cursor = limit;
                ket = cursor;
                if (find_among_b(a_1) == 0)
                {
                    goto lab39_39;
                }
                bra = cursor;
                slice_from("\u0621");
                cursor = limit_backward;
            }
            lab39_39: ;
            cursor = v_20;
            int v_21 = cursor;
            {
                while (true)
                {
                    int v_22 = cursor;
                    {
                        {
                            int v_23 = cursor;
                            {
                                bra = cursor;
                                among_var = find_among(a_2);
                                if (among_var == 0)
                                {
                                    goto lab43_43;
                                }
                                ket = cursor;
                                switch (among_var)
                                {
                                    case 1:
                                        slice_from("\u0627");
                                        break;
                                    case 2:
                                        slice_from("\u0648");
                                        break;
                                    case 3:
                                        slice_from("\u064A");
                                        break;
                                }
                                goto lab42_42;
                            }
                            lab43_43: ;
                            cursor = v_23;
                            if (cursor >= limit)
                            {
                                goto lab41_41;
                            }
                            cursor++;
                        }
                        lab42_42: ;
                        continue;
                    }
                    lab41_41: ;
                    cursor = v_22;
                    break;
                }
            }
            cursor = v_21;
        }
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is ArabicStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(ArabicStemmer).FullName!.GetHashCode();
    }
}
