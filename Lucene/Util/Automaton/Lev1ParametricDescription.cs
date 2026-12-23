using static Lucene.Util.Automaton.LevenshteinAutomata;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util.Automaton;
internal class Lev1ParametricDescription : Lucene.Util.Automaton.LevenshteinAutomata.ParametricDescription
{
    internal override int Transition(int absState, int position, int vector)
    {
        // null absState should never be passed in
        if (Asserts.Enabled && !(absState != -1))
            throw new InvalidOperationException("absState!=-1");
        // decode absState -> state, offset
        int state = absState / (w + 1);
        int offset = absState % (w + 1);
        if (Asserts.Enabled && !(offset >= 0))
            throw new InvalidOperationException("offset>=0");
        if (position == w)
        {
            if (state < 2)
            {
                int loc = vector * 2 + state;
                offset += Unpack(offsetIncrs0, loc, 1);
                state = Unpack(toStates0, loc, 2) - 1;
            }
        }
        else if (position == w - 1)
        {
            if (state < 3)
            {
                int loc = vector * 3 + state;
                offset += Unpack(offsetIncrs1, loc, 1);
                state = Unpack(toStates1, loc, 2) - 1;
            }
        }
        else if (position == w - 2)
        {
            if (state < 5)
            {
                int loc = vector * 5 + state;
                offset += Unpack(offsetIncrs2, loc, 2);
                state = Unpack(toStates2, loc, 3) - 1;
            }
        }
        else
        {
            if (state < 5)
            {
                int loc = vector * 5 + state;
                offset += Unpack(offsetIncrs3, loc, 2);
                state = Unpack(toStates3, loc, 3) - 1;
            }
        }

        if (state == -1)
        {
            // null state
            return -1;
        }
        else
        {
            // translate back to abs
            return state * (w + 1) + offset;
        }
    }

    /*
     *  1 vectors; 2 states per vector; array length = 2
     *   Parametric transitions for LEV1  (position = w)
     *  ┏━━━━━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┓
     *  ┃ char vector ┃ State 0 ┃ State 1 ┃
     *  ┡━━━━━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━┩
     *  │ ()          │ (1, 0)  │ (-1, 0) │
     *  └─────────────┴─────────┴─────────┘
     */
    private static readonly long[] toStates0 = new long[]
    {
        0x2L
    };
    private static readonly long[] offsetIncrs0 = new long[]
    {
        0x0L
    };
    /*
     *   2 vectors; 3 states per vector; array length = 6
     *   Parametric transitions for LEV1 (position = w-1)
     *  ┏━━━━━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┓
     *  ┃ char vector ┃ State 0 ┃ State 1 ┃ State 2 ┃
     *  ┡━━━━━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━┩
     *  │ (0)         │ (2, 0)  │ (-1, 0) │ (-1, 0) │
     *  │ (1)         │ (0, 1)  │ (1, 1)  │ (1, 1)  │
     *  └─────────────┴─────────┴─────────┴─────────┘
     */
    private static readonly long[] toStates1 = new long[]
    {
        0xa43L
    };
    private static readonly long[] offsetIncrs1 = new long[]
    {
        0x38L
    };
    /*
     *   4 vectors; 5 states per vector; array length = 20
     *   Parametric transitions for LEV1 ( position == w-2 )
     *  ┏━━━━━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┓
     *  ┃ char vector ┃ State 0 ┃ State 1 ┃ State 2 ┃ State 3 ┃ State 4 ┃
     *  ┡━━━━━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━┩
     *  │ (0,0)       │ (2, 0)  │ (-1, 0) │ (-1, 0) │ (-1, 0) │ (-1, 0) │
     *  │ (0,1)       │ (3, 0)  │ (-1, 0) │ (1, 2)  │ (1, 2)  │ (-1, 0) │
     *  │ (1,0)       │ (0, 1)  │ (1, 1)  │ (1, 1)  │ (1, 1)  │ (1, 1)  │
     *  │ (1,1)       │ (0, 1)  │ (1, 1)  │ (2, 1)  │ (2, 1)  │ (1, 1)  │
     *  └─────────────┴─────────┴─────────┴─────────┴─────────┴─────────┘
     */
    private static readonly long[] toStates2 = new long[]
    {
        0x4da292442420003L
    };
    private static readonly long[] offsetIncrs2 = new long[]
    {
        0x5555528000L
    };
    /*
     *   8 vectors; 5 states per vector; array length = 40
     *   Parametric transitions for LEV1 (0 <= position <= w-3 )
     *  ┏━━━━━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┳━━━━━━━━━┓
     *  ┃ char vector ┃ State 0 ┃ State 1 ┃ State 2 ┃ State 3 ┃ State 4 ┃
     *  ┡━━━━━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━╇━━━━━━━━━┩
     *  │ (0,0,0)     │ (2, 0)  │ (-1, 0) │ (-1, 0) │ (-1, 0) │ (-1, 0) │
     *  │ (0,0,1)     │ (2, 0)  │ (-1, 0) │ (-1, 0) │ (1, 3)  │ (1, 3)  │
     *  │ (0,1,0)     │ (3, 0)  │ (-1, 0) │ (1, 2)  │ (1, 2)  │ (-1, 0) │
     *  │ (0,1,1)     │ (3, 0)  │ (-1, 0) │ (1, 2)  │ (2, 2)  │ (1, 3)  │
     *  │ (1,0,0)     │ (0, 1)  │ (1, 1)  │ (1, 1)  │ (1, 1)  │ (1, 1)  │
     *  │ (1,0,1)     │ (0, 1)  │ (1, 1)  │ (1, 1)  │ (4, 1)  │ (4, 1)  │
     *  │ (1,1,0)     │ (0, 1)  │ (1, 1)  │ (2, 1)  │ (2, 1)  │ (1, 1)  │
     *  │ (1,1,1)     │ (0, 1)  │ (1, 1)  │ (2, 1)  │ (3, 1)  │ (4, 1)  │
     *  └─────────────┴─────────┴─────────┴─────────┴─────────┴─────────┘
     */
    private static readonly long[] toStates3 = new long[]
    {
        0x14d0812112018003L,
        0xb1a29b46d48a49L
    };
    private static readonly long[] offsetIncrs3 = new long[]
    {
        0x555555e80a0f0000L,
        0x5555L
    };
    public Lev1ParametricDescription(int w) : base(w, 1, new int[] { 0, 1, 0, -1, -1 })
    {
    }
}