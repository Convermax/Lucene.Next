// Generated from tamil.sbl by Snowball 3.2.1 - https://snowballstem.org/
// Translated to C# by tools/port/snowball2cs.cs.

namespace Snowball;

public class TamilStemmer : SnowballStemmer
{
    private static readonly Among[] a_0 =
    {
        new Among("\u0BB5\u0BC1", -1, 3),
        new Among("\u0BB5\u0BC2", -1, 4),
        new Among("\u0BB5\u0BCA", -1, 2),
        new Among("\u0BB5\u0BCB", -1, 1)
    };

    private static readonly Among[] a_1 =
    {
        new Among("\u0B95", -1, -1),
        new Among("\u0B99", -1, -1),
        new Among("\u0B9A", -1, -1),
        new Among("\u0B9E", -1, -1),
        new Among("\u0BA4", -1, -1),
        new Among("\u0BA8", -1, -1),
        new Among("\u0BAA", -1, -1),
        new Among("\u0BAE", -1, -1),
        new Among("\u0BAF", -1, -1),
        new Among("\u0BB5", -1, -1)
    };

    private static readonly Among[] a_2 =
    {
        new Among("\u0BBF", -1, -1),
        new Among("\u0BC0", -1, -1),
        new Among("\u0BC8", -1, -1)
    };

    private static readonly Among[] a_3 =
    {
        new Among("\u0BBE", -1, -1),
        new Among("\u0BBF", -1, -1),
        new Among("\u0BC0", -1, -1),
        new Among("\u0BC1", -1, -1),
        new Among("\u0BC2", -1, -1),
        new Among("\u0BC6", -1, -1),
        new Among("\u0BC7", -1, -1),
        new Among("\u0BC8", -1, -1)
    };

    private static readonly Among[] a_4 =
    {
        new Among("", -1, 2),
        new Among("\u0BC8", 0, 1),
        new Among("\u0BCD", 0, 1)
    };

    private static readonly Among[] a_5 =
    {
        new Among("\u0BA8\u0BCD\u0BA4", -1, 1),
        new Among("\u0BAF", -1, 1),
        new Among("\u0BB5", -1, 1),
        new Among("\u0BA9\u0BC1", -1, 8),
        new Among("\u0BC1\u0B95\u0BCD", -1, 7),
        new Among("\u0BC1\u0B95\u0BCD\u0B95\u0BCD", -1, 7),
        new Among("\u0B9F\u0BCD\u0B95\u0BCD", -1, 3),
        new Among("\u0BB1\u0BCD\u0B95\u0BCD", -1, 4),
        new Among("\u0B99\u0BCD", -1, 9),
        new Among("\u0B9F\u0BCD\u0B9F\u0BCD", -1, 5),
        new Among("\u0BA4\u0BCD\u0BA4\u0BCD", -1, 6),
        new Among("\u0BA8\u0BCD\u0BA4\u0BCD", -1, 1),
        new Among("\u0BA8\u0BCD", -1, 1),
        new Among("\u0B9F\u0BCD\u0BAA\u0BCD", -1, 3),
        new Among("\u0BAF\u0BCD", -1, 2),
        new Among("\u0BA9\u0BCD\u0BB1\u0BCD", -1, 4),
        new Among("\u0BB5\u0BCD", -1, 1)
    };

    private static readonly Among[] a_6 =
    {
        new Among("\u0B95", -1, -1),
        new Among("\u0B9A", -1, -1),
        new Among("\u0B9F", -1, -1),
        new Among("\u0BA4", -1, -1),
        new Among("\u0BAA", -1, -1),
        new Among("\u0BB1", -1, -1)
    };

    private static readonly Among[] a_7 =
    {
        new Among("\u0B9E", -1, -1),
        new Among("\u0BA3", -1, -1),
        new Among("\u0BA8", -1, -1),
        new Among("\u0BA9", -1, -1),
        new Among("\u0BAE", -1, -1),
        new Among("\u0BAF", -1, -1),
        new Among("\u0BB0", -1, -1),
        new Among("\u0BB2", -1, -1),
        new Among("\u0BB3", -1, -1),
        new Among("\u0BB4", -1, -1),
        new Among("\u0BB5", -1, -1)
    };

    private static readonly Among[] a_8 =
    {
        new Among("\u0BBE", -1, -1),
        new Among("\u0BBF", -1, -1),
        new Among("\u0BC0", -1, -1),
        new Among("\u0BC1", -1, -1),
        new Among("\u0BC2", -1, -1),
        new Among("\u0BC6", -1, -1),
        new Among("\u0BC7", -1, -1),
        new Among("\u0BC8", -1, -1),
        new Among("\u0BCD", -1, -1)
    };

    private static readonly Among[] a_9 =
    {
        new Among("\u0B85", -1, -1),
        new Among("\u0B87", -1, -1),
        new Among("\u0B89", -1, -1)
    };

    private static readonly Among[] a_10 =
    {
        new Among("\u0B95\u0BB3\u0BCD", -1, 4),
        new Among("\u0BC1\u0B99\u0BCD\u0B95\u0BB3\u0BCD", 0, 1),
        new Among("\u0B9F\u0BCD\u0B95\u0BB3\u0BCD", 0, 3),
        new Among("\u0BB1\u0BCD\u0B95\u0BB3\u0BCD", 0, 2)
    };

    private static readonly Among[] a_11 =
    {
        new Among("\u0BBE", -1, -1),
        new Among("\u0BC7", -1, -1),
        new Among("\u0BCB", -1, -1)
    };

    private static readonly Among[] a_12 =
    {
        new Among("\u0BAA\u0BBF", -1, -1),
        new Among("\u0BB5\u0BBF", -1, -1)
    };

    private static readonly Among[] a_13 =
    {
        new Among("\u0BAA\u0B9F\u0BCD\u0B9F", -1, 3),
        new Among("\u0BAA\u0B9F\u0BCD\u0B9F\u0BA3", -1, 3),
        new Among("\u0BA4\u0BBE\u0BA9", -1, 3),
        new Among("\u0BAA\u0B9F\u0BBF\u0BA4\u0BBE\u0BA9", 2, 3),
        new Among("\u0BC6\u0BA9", -1, 1),
        new Among("\u0BBE\u0B95\u0BBF\u0BAF", -1, 1),
        new Among("\u0B95\u0BC1\u0BB0\u0BBF\u0BAF", -1, 3),
        new Among("\u0BC1\u0B9F\u0BC8\u0BAF", -1, 1),
        new Among("\u0BB2\u0BCD\u0BB2", -1, 2),
        new Among("\u0BC1\u0BB3\u0BCD\u0BB3", -1, 1),
        new Among("\u0BBE\u0B95\u0BBF", -1, 1),
        new Among("\u0BAA\u0B9F\u0BBF", -1, 3),
        new Among("\u0BBF\u0BA9\u0BCD\u0BB1\u0BBF", -1, 1),
        new Among("\u0BAA\u0BB1\u0BCD\u0BB1\u0BBF", -1, 3),
        new Among("\u0BAA\u0B9F\u0BC1", -1, 3),
        new Among("\u0BB5\u0BBF\u0B9F\u0BC1", -1, 3),
        new Among("\u0BAA\u0B9F\u0BCD\u0B9F\u0BC1", -1, 3),
        new Among("\u0BB5\u0BBF\u0B9F\u0BCD\u0B9F\u0BC1", -1, 3),
        new Among("\u0BAA\u0B9F\u0BCD\u0B9F\u0BA4\u0BC1", -1, 3),
        new Among("\u0BC6\u0BA9\u0BCD\u0BB1\u0BC1", -1, 1),
        new Among("\u0BC1\u0B9F\u0BC8", -1, 1),
        new Among("\u0BBF\u0BB2\u0BCD\u0BB2\u0BC8", -1, 1),
        new Among("\u0BC1\u0B9F\u0BA9\u0BCD", -1, 1),
        new Among("\u0BBF\u0B9F\u0BAE\u0BCD", -1, 1),
        new Among("\u0BC6\u0BB2\u0BCD\u0BB2\u0BBE\u0BAE\u0BCD", -1, 3),
        new Among("\u0BC6\u0BA9\u0BC1\u0BAE\u0BCD", -1, 1)
    };

    private static readonly Among[] a_14 =
    {
        new Among("\u0BB5\u0BBF\u0B9F", -1, 2),
        new Among("\u0BC0", -1, 7),
        new Among("\u0BCA\u0B9F\u0BC1", -1, 2),
        new Among("\u0BCB\u0B9F\u0BC1", -1, 2),
        new Among("\u0BA4\u0BC1", -1, 6),
        new Among("\u0BBF\u0BB0\u0BC1\u0BA8\u0BCD\u0BA4\u0BC1", 4, 2),
        new Among("\u0BBF\u0BA9\u0BCD\u0BB1\u0BC1", -1, 2),
        new Among("\u0BC1\u0B9F\u0BC8", -1, 2),
        new Among("\u0BA9\u0BC8", -1, 1),
        new Among("\u0B95\u0BA3\u0BCD", -1, 1),
        new Among("\u0BBF\u0BA9\u0BCD", -1, 3),
        new Among("\u0BAE\u0BC1\u0BA9\u0BCD", -1, 1),
        new Among("\u0BBF\u0B9F\u0BAE\u0BCD", -1, 4),
        new Among("\u0BBF\u0BB1\u0BCD", -1, 2),
        new Among("\u0BAE\u0BC7\u0BB1\u0BCD", -1, 1),
        new Among("\u0BB2\u0BCD", -1, 5),
        new Among("\u0BBE\u0BAE\u0BB2\u0BCD", 15, 2),
        new Among("\u0BBE\u0BB2\u0BCD", 15, 2),
        new Among("\u0BBF\u0BB2\u0BCD", 15, 2),
        new Among("\u0BAE\u0BC7\u0BB2\u0BCD", 15, 1),
        new Among("\u0BC1\u0BB3\u0BCD", -1, 2),
        new Among("\u0B95\u0BC0\u0BB4\u0BCD", -1, 1)
    };

    private static readonly Among[] a_15 =
    {
        new Among("", -1, -1),
        new Among("\u0B95", 0, 1),
        new Among("\u0BCD\u0B95", 1, -1),
        new Among("\u0B9A", 0, 1),
        new Among("\u0BCD\u0B9A", 3, -1),
        new Among("\u0B9F", 0, 1),
        new Among("\u0BCD\u0B9F", 5, -1),
        new Among("\u0BA4", 0, 1),
        new Among("\u0BCD\u0BA4", 7, -1),
        new Among("\u0BAA", 0, 1),
        new Among("\u0BCD\u0BAA", 9, -1),
        new Among("\u0BB1", 0, 1),
        new Among("\u0BCD\u0BB1", 11, -1)
    };

    private static readonly Among[] a_16 =
    {
        new Among("\u0B85", -1, -1),
        new Among("\u0B86", -1, -1),
        new Among("\u0B87", -1, -1),
        new Among("\u0B88", -1, -1),
        new Among("\u0B89", -1, -1),
        new Among("\u0B8A", -1, -1),
        new Among("\u0B8E", -1, -1),
        new Among("\u0B8F", -1, -1),
        new Among("\u0B90", -1, -1),
        new Among("\u0B92", -1, -1),
        new Among("\u0B93", -1, -1),
        new Among("\u0B94", -1, -1)
    };

    private static readonly Among[] a_17 =
    {
        new Among("\u0B95", -1, 1),
        new Among("\u0BA4", -1, 1),
        new Among("\u0BA9", -1, 1),
        new Among("\u0BAA", -1, 1),
        new Among("\u0BAF", -1, 1),
        new Among("\u0BBE", -1, 5),
        new Among("\u0B95\u0BC1", -1, 6),
        new Among("\u0BAA\u0B9F\u0BC1", -1, 1),
        new Among("\u0BA4\u0BC1", -1, 3),
        new Among("\u0BBF\u0BB1\u0BCD\u0BB1\u0BC1", -1, 1),
        new Among("\u0BA9\u0BC8", -1, 1),
        new Among("\u0BB5\u0BC8", -1, 1),
        new Among("\u0BA9\u0BA9\u0BCD", -1, 1),
        new Among("\u0BAA\u0BA9\u0BCD", -1, 1),
        new Among("\u0BB5\u0BA9\u0BCD", -1, 2),
        new Among("\u0BBE\u0BA9\u0BCD", -1, 4),
        new Among("\u0BA9\u0BBE\u0BA9\u0BCD", 15, 1),
        new Among("\u0BAE\u0BBF\u0BA9\u0BCD", -1, 1),
        new Among("\u0BA9\u0BC6\u0BA9\u0BCD", -1, 1),
        new Among("\u0BC7\u0BA9\u0BCD", -1, 5),
        new Among("\u0BA9\u0BAE\u0BCD", -1, 1),
        new Among("\u0BAA\u0BAE\u0BCD", -1, 1),
        new Among("\u0BBE\u0BAE\u0BCD", -1, 5),
        new Among("\u0B95\u0BC1\u0BAE\u0BCD", -1, 1),
        new Among("\u0B9F\u0BC1\u0BAE\u0BCD", -1, 5),
        new Among("\u0BA4\u0BC1\u0BAE\u0BCD", -1, 1),
        new Among("\u0BB1\u0BC1\u0BAE\u0BCD", -1, 1),
        new Among("\u0BC6\u0BAE\u0BCD", -1, 5),
        new Among("\u0BC7\u0BAE\u0BCD", -1, 5),
        new Among("\u0BCB\u0BAE\u0BCD", -1, 5),
        new Among("\u0BBE\u0BAF\u0BCD", -1, 5),
        new Among("\u0BA9\u0BB0\u0BCD", -1, 1),
        new Among("\u0BAA\u0BB0\u0BCD", -1, 1),
        new Among("\u0BC0\u0BAF\u0BB0\u0BCD", -1, 5),
        new Among("\u0BB5\u0BB0\u0BCD", -1, 1),
        new Among("\u0BBE\u0BB0\u0BCD", -1, 5),
        new Among("\u0BA9\u0BBE\u0BB0\u0BCD", 35, 1),
        new Among("\u0BAE\u0BBE\u0BB0\u0BCD", 35, 1),
        new Among("\u0B95\u0BCA\u0BA3\u0BCD\u0B9F\u0BBF\u0BB0\u0BCD", -1, 1),
        new Among("\u0BA9\u0BBF\u0BB0\u0BCD", -1, 5),
        new Among("\u0BC0\u0BB0\u0BCD", -1, 5),
        new Among("\u0BA9\u0BB3\u0BCD", -1, 1),
        new Among("\u0BAA\u0BB3\u0BCD", -1, 1),
        new Among("\u0BB5\u0BB3\u0BCD", -1, 1),
        new Among("\u0BBE\u0BB3\u0BCD", -1, 5),
        new Among("\u0BA9\u0BBE\u0BB3\u0BCD", 44, 1)
    };

    private static readonly Among[] a_18 =
    {
        new Among("\u0B95\u0BBF\u0BB1", -1, -1),
        new Among("\u0B95\u0BBF\u0BA9\u0BCD\u0BB1", -1, -1),
        new Among("\u0BBE\u0BA8\u0BBF\u0BA9\u0BCD\u0BB1", -1, -1),
        new Among("\u0B95\u0BBF\u0BB1\u0BCD", -1, -1),
        new Among("\u0B95\u0BBF\u0BA9\u0BCD\u0BB1\u0BCD", -1, -1),
        new Among("\u0BBE\u0BA8\u0BBF\u0BA9\u0BCD\u0BB1\u0BCD", -1, -1)
    };
    private bool B_found_vetrumai_urupu;

    private bool r_fix_va_start()
    {
        int among_var;
        bra = cursor;
        among_var = find_among(a_0);
        if (among_var == 0)
        {
            return false;
        }
        ket = cursor;
        switch (among_var)
        {
            case 1:
                slice_from("\u0B93");
                break;
            case 2:
                slice_from("\u0B92");
                break;
            case 3:
                slice_from("\u0B89");
                break;
            case 4:
                slice_from("\u0B8A");
                break;
        }
        return true;
    }

    private bool r_fix_endings()
    {
        int v_1 = cursor;
        {
            while (true)
            {
                int v_2 = cursor;
                {
                    if (!r_fix_ending())
                    {
                        goto lab1_1;
                    }
                    continue;
                }
                lab1_1: ;
                cursor = v_2;
                break;
            }
        }
        cursor = v_1;
        return true;
    }

    private bool r_fix_ending()
    {
        int among_var;
        if (length < 4)
        {
            return false;
        }
        limit_backward = cursor;
        cursor = limit;
        {
            int v_1 = limit - cursor;
            {
                ket = cursor;
                among_var = find_among_b(a_5);
                if (among_var == 0)
                {
                    goto lab1_1;
                }
                bra = cursor;
                switch (among_var)
                {
                    case 1:
                        slice_del();
                        break;
                    case 2:
                        int v_2 = limit - cursor;
                        if (find_among_b(a_2) == 0)
                        {
                            goto lab1_1;
                        }
                        cursor = limit - v_2;
                        slice_del();
                        break;
                    case 3:
                        slice_from("\u0BB3\u0BCD");
                        break;
                    case 4:
                        slice_from("\u0BB2\u0BCD");
                        break;
                    case 5:
                        slice_from("\u0B9F\u0BC1");
                        break;
                    case 6:
                        if (!B_found_vetrumai_urupu)
                        {
                            goto lab1_1;
                        }
                        {
                            if (!(eq_s_b("\u0BC8")))
                            {
                                goto lab2_2;
                            }
                            goto lab1_1;
                        }
                        lab2_2: ;
                        slice_from("\u0BAE\u0BCD");
                        break;
                    case 7:
                        slice_from("\u0BCD");
                        break;
                    case 8:
                        {
                            int v_3 = limit - cursor;
                            {
                                if (find_among_b(a_3) == 0)
                                {
                                    goto lab3_3;
                                }
                                goto lab1_1;
                            }
                            lab3_3: ;
                            cursor = limit - v_3;
                        }
                        slice_del();
                        break;
                    case 9:
                        among_var = find_among_b(a_4);
                        switch (among_var)
                        {
                            case 1:
                                slice_del();
                                break;
                            case 2:
                                slice_from("\u0BAE\u0BCD");
                                break;
                        }
                        break;
                }
                goto lab0_0;
            }
            lab1_1: ;
            cursor = limit - v_1;
            ket = cursor;
            if (!(eq_s_b("\u0BCD")))
            {
                return false;
            }
            {
                int v_4 = limit - cursor;
                {
                    if (find_among_b(a_6) == 0)
                    {
                        goto lab5_5;
                    }
                    int v_5 = limit - cursor;
                    {
                        if (!(eq_s_b("\u0BCD")))
                        {
                            cursor = limit - v_5;
                            goto lab6_6;
                        }
                        if (find_among_b(a_6) == 0)
                        {
                            cursor = limit - v_5;
                            goto lab6_6;
                        }
                    }
                    lab6_6: ;
                    bra = cursor;
                    slice_del();
                    goto lab4_4;
                }
                lab5_5: ;
                cursor = limit - v_4;
                {
                    if (find_among_b(a_7) == 0)
                    {
                        goto lab7_7;
                    }
                    bra = cursor;
                    if (!(eq_s_b("\u0BCD")))
                    {
                        goto lab7_7;
                    }
                    slice_del();
                    goto lab4_4;
                }
                lab7_7: ;
                cursor = limit - v_4;
                int v_6 = limit - cursor;
                if (find_among_b(a_8) == 0)
                {
                    return false;
                }
                cursor = limit - v_6;
                bra = cursor;
                slice_del();
            }
            lab4_4: ;
        }
        lab0_0: ;
        cursor = limit_backward;
        return true;
    }

    public override bool Stem()
    {
        int among_var;
        bool B_found_a_match;
        B_found_vetrumai_urupu = false;
        int v_1 = cursor;
        r_fix_ending();
        cursor = v_1;
        if (length < 5)
        {
            return false;
        }
        int v_2 = cursor;
        {
            bra = cursor;
            if (!(eq_s("\u0B8E")))
            {
                goto lab0_0;
            }
            if (find_among(a_1) == 0)
            {
                goto lab0_0;
            }
            if (!(eq_s("\u0BCD")))
            {
                goto lab0_0;
            }
            ket = cursor;
            slice_del();
            int v_3 = cursor;
            r_fix_va_start();
            cursor = v_3;
        }
        lab0_0: ;
        cursor = v_2;
        int v_4 = cursor;
        {
            bra = cursor;
            if (find_among(a_9) == 0)
            {
                goto lab1_1;
            }
            if (find_among(a_1) == 0)
            {
                goto lab1_1;
            }
            if (!(eq_s("\u0BCD")))
            {
                goto lab1_1;
            }
            ket = cursor;
            slice_del();
            int v_5 = cursor;
            r_fix_va_start();
            cursor = v_5;
        }
        lab1_1: ;
        cursor = v_4;
        {
            if (length < 5)
            {
                goto lab2_2;
            }
            limit_backward = cursor;
            cursor = limit;
            int v_6 = limit - cursor;
            {
                ket = cursor;
                if (find_among_b(a_11) == 0)
                {
                    goto lab3_3;
                }
                bra = cursor;
                slice_from("\u0BCD");
            }
            lab3_3: ;
            cursor = limit - v_6;
            cursor = limit_backward;
            r_fix_endings();
        }
        lab2_2: ;
        int v_7 = cursor;
        {
            if (length < 5)
            {
                goto lab4_4;
            }
            limit_backward = cursor;
            cursor = limit;
            ket = cursor;
            if (!(eq_s_b("\u0BC1\u0BAE\u0BCD")))
            {
                goto lab4_4;
            }
            bra = cursor;
            slice_from("\u0BCD");
            cursor = limit_backward;
            int v_8 = cursor;
            r_fix_ending();
            cursor = v_8;
        }
        lab4_4: ;
        cursor = v_7;
        int v_9 = cursor;
        {
            if (length < 5)
            {
                goto lab5_5;
            }
            limit_backward = cursor;
            cursor = limit;
            ket = cursor;
            among_var = find_among_b(a_13);
            if (among_var == 0)
            {
                goto lab5_5;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    slice_from("\u0BCD");
                    break;
                case 2:
                    {
                        int v_10 = limit - cursor;
                        {
                            if (find_among_b(a_3) == 0)
                            {
                                goto lab6_6;
                            }
                            goto lab5_5;
                        }
                        lab6_6: ;
                        cursor = limit - v_10;
                    }
                    slice_from("\u0BCD");
                    break;
                case 3:
                    slice_del();
                    break;
            }
            cursor = limit_backward;
            r_fix_endings();
        }
        lab5_5: ;
        cursor = v_9;
        int v_11 = cursor;
        {
            B_found_vetrumai_urupu = false;
            if (length < 5)
            {
                goto lab7_7;
            }
            limit_backward = cursor;
            cursor = limit;
            {
                int v_12 = limit - cursor;
                {
                    int v_13 = limit - cursor;
                    ket = cursor;
                    among_var = find_among_b(a_14);
                    if (among_var == 0)
                    {
                        goto lab9_9;
                    }
                    bra = cursor;
                    switch (among_var)
                    {
                        case 1:
                            slice_del();
                            break;
                        case 2:
                            slice_from("\u0BCD");
                            break;
                        case 3:
                            {
                                if (!(eq_s_b("\u0BAE")))
                                {
                                    goto lab10_10;
                                }
                                goto lab9_9;
                            }
                            lab10_10: ;
                            slice_from("\u0BCD");
                            break;
                        case 4:
                            if (length < 7)
                            {
                                goto lab9_9;
                            }
                            slice_from("\u0BCD");
                            break;
                        case 5:
                            {
                                int v_14 = limit - cursor;
                                {
                                    if (find_among_b(a_3) == 0)
                                    {
                                        goto lab11_11;
                                    }
                                    goto lab9_9;
                                }
                                lab11_11: ;
                                cursor = limit - v_14;
                            }
                            slice_from("\u0BCD");
                            break;
                        case 6:
                            {
                                int v_15 = limit - cursor;
                                {
                                    if (find_among_b(a_3) == 0)
                                    {
                                        goto lab12_12;
                                    }
                                    goto lab9_9;
                                }
                                lab12_12: ;
                                cursor = limit - v_15;
                            }
                            slice_del();
                            break;
                        case 7:
                            slice_from("\u0BBF");
                            break;
                    }
                    cursor = limit - v_13;
                    goto lab8_8;
                }
                lab9_9: ;
                cursor = limit - v_12;
                int v_16 = limit - cursor;
                ket = cursor;
                if (!(eq_s_b("\u0BC8")))
                {
                    goto lab7_7;
                }
                bra = cursor;
                among_var = find_among_b(a_15);
                switch (among_var)
                {
                    case 1:
                        goto lab7_7;
                }
                slice_from("\u0BCD");
                cursor = limit - v_16;
            }
            lab8_8: ;
            B_found_vetrumai_urupu = true;
            int v_17 = limit - cursor;
            {
                ket = cursor;
                if (!(eq_s_b("\u0BBF\u0BA9\u0BCD")))
                {
                    goto lab13_13;
                }
                bra = cursor;
                slice_from("\u0BCD");
            }
            lab13_13: ;
            cursor = limit - v_17;
            cursor = limit_backward;
            r_fix_endings();
        }
        lab7_7: ;
        cursor = v_11;
        int v_18 = cursor;
        {
            limit_backward = cursor;
            cursor = limit;
            ket = cursor;
            among_var = find_among_b(a_10);
            if (among_var == 0)
            {
                goto lab14_14;
            }
            bra = cursor;
            switch (among_var)
            {
                case 1:
                    {
                        int v_19 = limit - cursor;
                        {
                            if (find_among_b(a_6) == 0)
                            {
                                goto lab16_16;
                            }
                            slice_from("\u0BC1\u0B99\u0BCD");
                            goto lab15_15;
                        }
                        lab16_16: ;
                        cursor = limit - v_19;
                        slice_from("\u0BCD");
                    }
                    lab15_15: ;
                    break;
                case 2:
                    slice_from("\u0BB2\u0BCD");
                    break;
                case 3:
                    slice_from("\u0BB3\u0BCD");
                    break;
                case 4:
                    slice_del();
                    break;
            }
            cursor = limit_backward;
        }
        lab14_14: ;
        cursor = v_18;
        int v_20 = cursor;
        {
            if (length < 5)
            {
                goto lab17_17;
            }
            limit_backward = cursor;
            cursor = limit;
            ket = cursor;
            if (find_among_b(a_12) == 0)
            {
                goto lab17_17;
            }
            bra = cursor;
            slice_del();
            cursor = limit_backward;
        }
        lab17_17: ;
        cursor = v_20;
        int v_21 = cursor;
        {
            while (true)
            {
                int v_22 = cursor;
                {
                    B_found_a_match = false;
                    if (length < 5)
                    {
                        goto lab19_19;
                    }
                    limit_backward = cursor;
                    cursor = limit;
                    int v_23 = limit - cursor;
                    {
                        int v_24 = limit - cursor;
                        ket = cursor;
                        among_var = find_among_b(a_17);
                        if (among_var == 0)
                        {
                            goto lab20_20;
                        }
                        bra = cursor;
                        switch (among_var)
                        {
                            case 1:
                                slice_del();
                                break;
                            case 2:
                                {
                                    int v_25 = limit - cursor;
                                    {
                                        if (find_among_b(a_16) == 0)
                                        {
                                            goto lab21_21;
                                        }
                                        goto lab20_20;
                                    }
                                    lab21_21: ;
                                    cursor = limit - v_25;
                                }
                                slice_del();
                                break;
                            case 3:
                                {
                                    int v_26 = limit - cursor;
                                    {
                                        if (find_among_b(a_3) == 0)
                                        {
                                            goto lab22_22;
                                        }
                                        goto lab20_20;
                                    }
                                    lab22_22: ;
                                    cursor = limit - v_26;
                                }
                                slice_del();
                                break;
                            case 4:
                                {
                                    if (!(eq_s_b("\u0B9A")))
                                    {
                                        goto lab23_23;
                                    }
                                    goto lab20_20;
                                }
                                lab23_23: ;
                                slice_from("\u0BCD");
                                break;
                            case 5:
                                slice_from("\u0BCD");
                                break;
                            case 6:
                                int v_27 = limit - cursor;
                                if (!(eq_s_b("\u0BCD")))
                                {
                                    goto lab20_20;
                                }
                                cursor = limit - v_27;
                                slice_del();
                                break;
                        }
                        B_found_a_match = true;
                        cursor = limit - v_24;
                    }
                    lab20_20: ;
                    cursor = limit - v_23;
                    int v_28 = limit - cursor;
                    {
                        ket = cursor;
                        if (find_among_b(a_18) == 0)
                        {
                            goto lab24_24;
                        }
                        bra = cursor;
                        slice_del();
                        B_found_a_match = true;
                    }
                    lab24_24: ;
                    cursor = limit - v_28;
                    cursor = limit_backward;
                    r_fix_endings();
                    if (!B_found_a_match)
                    {
                        goto lab19_19;
                    }
                    continue;
                }
                lab19_19: ;
                cursor = v_22;
                break;
            }
        }
        cursor = v_21;
        return true;
    }

    public override bool Equals(object? o)
    {
        return o is TamilStemmer;
    }

    public override int GetHashCode()
    {
        return typeof(TamilStemmer).FullName!.GetHashCode();
    }
}
