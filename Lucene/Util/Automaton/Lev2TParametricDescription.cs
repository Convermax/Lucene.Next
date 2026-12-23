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
internal class Lev2TParametricDescription : Lucene.Util.Automaton.LevenshteinAutomata.ParametricDescription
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
            if (state < 3)
            {
                int loc = vector * 3 + state;
                offset += Unpack(offsetIncrs0, loc, 1);
                state = Unpack(toStates0, loc, 2) - 1;
            }
        }
        else if (position == w - 1)
        {
            if (state < 5)
            {
                int loc = vector * 5 + state;
                offset += Unpack(offsetIncrs1, loc, 1);
                state = Unpack(toStates1, loc, 3) - 1;
            }
        }
        else if (position == w - 2)
        {
            if (state < 13)
            {
                int loc = vector * 13 + state;
                offset += Unpack(offsetIncrs2, loc, 2);
                state = Unpack(toStates2, loc, 4) - 1;
            }
        }
        else if (position == w - 3)
        {
            if (state < 28)
            {
                int loc = vector * 28 + state;
                offset += Unpack(offsetIncrs3, loc, 2);
                state = Unpack(toStates3, loc, 5) - 1;
            }
        }
        else if (position == w - 4)
        {
            if (state < 45)
            {
                int loc = vector * 45 + state;
                offset += Unpack(offsetIncrs4, loc, 3);
                state = Unpack(toStates4, loc, 6) - 1;
            }
        }
        else
        {
            if (state < 45)
            {
                int loc = vector * 45 + state;
                offset += Unpack(offsetIncrs5, loc, 3);
                state = Unpack(toStates5, loc, 6) - 1;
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

    // 1 vectors; 3 states per vector; array length = 3
    private static readonly long[] toStates0 = new long[]
    {
        0xeL
    };
    private static readonly long[] offsetIncrs0 = new long[]
    {
        0x0L
    };
    // 2 vectors; 5 states per vector; array length = 10
    private static readonly long[] toStates1 = new long[]
    {
        0x1a688a2cL
    };
    private static readonly long[] offsetIncrs1 = new long[]
    {
        0x3e0L
    };
    // 4 vectors; 13 states per vector; array length = 52
    private static readonly long[] toStates2 = new long[]
    {
        0xdc0703570707054L,
        0x2323213a03dd3a3aL,
        0x2254543215435223L,
        0x5435L
    };
    private static readonly long[] offsetIncrs2 = new long[]
    {
        0x5558208800080000L,
        0x5555555555L
    };
    // 8 vectors; 28 states per vector; array length = 224
    private static readonly long[] toStates3 = new long[]
    {
        0x700a5701c0380a4L,
        0x180a000ca529c0L,
        unchecked((long)0xc5498e60a80af180L),
        unchecked((long)0x8c4300e85a546398L),
        unchecked((long)0xd8d43501ac18c601L),
        0x51976d6a863500adL,
        unchecked((long)0xc3501ac28ca0180aL),
        0x76dda8a5b0c5be16L,
        0xc41294a018c4519L,
        0x1086520ce248d231L,
        0x13946358ce31ac42L,
        0x6732d4942d0348c4L,
        unchecked((long)0xd635ad4b1ad224a5L),
        0xce24948520c4139L,
        0x58ce729d22110a52L,
        unchecked((long)0x941cc520c41394e3L),
        0x4729d22490e732d4L,
        0x39ce35adL
    };
    private static readonly long[] offsetIncrs3 = new long[]
    {
        0xc0c83000080000L,
        0x2200fcff300f3c30L,
        0x3c2200a8caa00a08L,
        0x55555555a8fea00aL,
        0x5555555555555555L,
        0x5555555555555555L,
        0x5555555555555555L
    };
    // 16 vectors; 45 states per vector; array length = 720
    private static readonly long[] toStates4 = new long[]
    {
        0x1453803801c0144L,
        unchecked((long)0xc000514514700038L),
        0x1400001401L,
        0x140000L,
        0x6301f00700510000L,
        0xa186178301f00d1L,
        0xc20c30c20ca0c3L,
        unchecked((long)0xc00c00cd0c30030cL),
        0x4c054014f0c00c30L,
        0x55150c34c30944c3L,
        0x430c014308300550L,
        0xc30850c00050c31L,
        0x50053c50c3143000L,
        unchecked((long)0x850d30c25130d301L),
        0xc21441430a08608L,
        0x2145003143142145L,
        0x4c1431451400c314L,
        0x28014d6c32832803L,
        0x1c50c76cd34a0c3L,
        0x430c30c31c314014L,
        0xc30050000001431L,
        unchecked((long)0xd36d0e40ca00d303L),
        unchecked((long)0xcb2abb2c90b0e400L),
        0x2c32ca2c70c20ca1L,
        0x31c00c00cd2c70cbL,
        0x558328034c2c32cL,
        0x6cd6ca14558309b7L,
        0x51c51401430850c7L,
        0xc30871430c714L,
        0xca00d3071451450L,
        unchecked((long)0xb9071560c26dc156L),
        unchecked((long)0xc70c21441cb2abb2L),
        0x1421c70cb1c51ca1L,
        0x30811c51c51c00c3L,
        unchecked((long)0xc51031c224324308L),
        0x5c33830d70820820L,
        0x30c30c30c33850c3L,
        0x451450c30c30c31cL,
        0xda0920d20c20c20L,
        0x365961145145914fL,
        unchecked((long)0xd964365351965865L),
        0x51964364365a6590L,
        unchecked((long)0x920b203243081505L),
        unchecked((long)0xd72422492c718b28L),
        0x2cb3872c35cb28b0L,
        unchecked((long)0xb0c32cb2972c30d7L),
        unchecked((long)0xc80c90c204e1c75cL),
        0x4504171c62ca2482L,
        0x33976585d65d9610L,
        0x4b5ca5d70d95cb5dL,
        0x1030813873975c36L,
        0x41451031c2245105L,
        unchecked((long)0xc35c338714e24208L),
        0x1c51c51451453851L,
        0x20451450c70c30c3L,
        0x4f0da09214f1440cL,
        0x6533944d04513d41L,
        unchecked((long)0xe15450551350e658L),
        0x551938364365a50L,
        0x2892071851030815L,
        0x714e2422441c718bL,
        0x4e1c73871c35cb28L,
        0x5c70c32cb28e1c51L,
        unchecked((long)0x81c61440c204e1c7L),
        unchecked((long)0xd04503ce1c62ca24L),
        0x39338e6585d63944L,
        0x364b5ca38e154387L,
        0x38739738L
    };
    private static readonly long[] offsetIncrs4 = new long[]
    {
        0xc0000010000000L,
        0x40000060061L,
        unchecked((long)0x8001000800000000L),
        0x8229048249248a4L,
        0x6c360300002092L,
        0x6db6036db61b6c30L,
        0x361b0180000db6c0L,
        unchecked((long)0xdb11b71b91b72000L),
        0x100820006db6236L,
        0x2492490612480012L,
        unchecked((long)0x8041000248200049L),
        0x4924a48924000900L,
        0x2080012510822492L,
        unchecked((long)0x9241b69200048360L),
        0x4000926806da4924L,
        0x291b49000241b010L,
        0x494934236d249249L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        0x249249249249L
    };
    // 32 vectors; 45 states per vector; array length = 1440
    private static readonly long[] toStates5 = new long[]
    {
        0x1453803801c0144L,
        unchecked((long)0xc000514514700038L),
        0x1400001401L,
        0x140000L,
        0x4e00e00700510000L,
        0x3451451c000e0051L,
        0x30cd00000d015000L,
        unchecked((long)0xc30c30d40c30c30cL),
        0x7c01c01440c30c30L,
        0x185e0c07c03458c0L,
        unchecked((long)0x830c30832830c286L),
        0x33430c00c30030L,
        0x70051030030c3003L,
        unchecked((long)0x8301f00d16301f00L),
        0xc20ca0c30a18617L,
        unchecked((long)0xb1450c51431420c3L),
        0x4f14314514314315L,
        0x4c30944c34c05401L,
        0x30830055055150c3L,
        unchecked((long)0xc00050c31430c014L),
        0xc31430000c30850L,
        0x25130d30150053c5L,
        unchecked((long)0xc03541545430d30cL),
        0x1cb2cd0c300d0c90L,
        0x72c30cb2c91cb0c3L,
        unchecked((long)0xc34c054014f1cb2cL),
        unchecked((long)0x8218221434c30944L),
        0x50851430851050c2L,
        0x30c50851400c50cL,
        0x150053c50c51450L,
        0x8850d30c25130d3L,
        0x450c21441430a086L,
        0x1c91c70c51cb1c21L,
        0x34c1cb1c71c314bL,
        unchecked((long)0xc328014d6c328328L),
        0x1401c50c76cd34a0L,
        0x31430c30c31c3140L,
        0x30c300500000014L,
        0x535b0ca0ca00d3L,
        0x514369b34d2830caL,
        0x5965965a0c500d01L,
        0x6435030c30d46546L,
        unchecked((long)0xdb4390328034c659L),
        unchecked((long)0xcaaecb242c390034L),
        0xcb28b1c30832872L,
        0x700300334b1c32cbL,
        unchecked((long)0xe40ca00d30b0cb0cL),
        unchecked((long)0xb2c90b0e400d36d0L),
        unchecked((long)0xa2c70c20ca1cb2abL),
        0x4315b5ce6575d95cL,
        0x28034c5d95c53831L,
        unchecked((long)0xa14558309b705583L),
        0x401430850c76cd6cL,
        0x871430c71451c51L,
        unchecked((long)0xd3071451450000c3L),
        0x560c26dc1560ca00L,
        0xc914369b35b2851L,
        0x465939451a14500dL,
        unchecked((long)0x945075030cb2c939L),
        0x9b70558328034c3L,
        0x72caaecae41c5583L,
        unchecked((long)0xc71472871c308510L),
        0x1470030c50871c32L,
        unchecked((long)0xc1560ca00d307147L),
        unchecked((long)0xabb2b9071560c26dL),
        0x38a1c70c21441cb2L,
        0x314b1c938e657394L,
        0x4308308139438738L,
        0x820c51031c22432L,
        0x50c35c33830d7082L,
        unchecked((long)0xc31c30c30c30c338L),
        0xc20451450c30c30L,
        0x31440c70890c90c2L,
        unchecked((long)0xea0df0c3a8208208L),
        unchecked((long)0xa28a28a28a231430L),
        0x1861868a28a28a1eL,
        unchecked((long)0xc368248348308308L),
        0x4d96584514516453L,
        0x36590d94d4659619L,
        0x546590d90d969964L,
        0x920d20c20c20541L,
        unchecked((long)0x961145145914f0daL),
        unchecked((long)0xe89d351965865365L),
        unchecked((long)0x9e89e89e99e7a279L),
        unchecked((long)0xb203243081821827L),
        0x422492c718b28920L,
        0x3872c35cb28b0d72L,
        0x32cb2972c30d72cbL,
        unchecked((long)0xc90c204e1c75cb0cL),
        0x24b1c62ca2482c80L,
        unchecked((long)0xb0ea2e42c3a89089L),
        unchecked((long)0xa4966a289669a31cL),
        0x8175e7a59a8a269L,
        0x718b28920b203243L,
        0x175976584114105cL,
        0x5c36572d74ce5d96L,
        unchecked((long)0xe1ce5d70d92d7297L),
        unchecked((long)0xca2482c80c90c204L),
        0x5d96104504171c62L,
        0x79669533976585d6L,
        0x659689e6964965a2L,
        0x24510510308175e7L,
        unchecked((long)0xe2420841451031c2L),
        0x453851c35c338714L,
        0xc30c31c51c51451L,
        0x41440c20451450c7L,
        unchecked((long)0x821051440c708914L),
        0x1470ea0df1c58c90L,
        unchecked((long)0x8a1e85e861861863L),
        0x30818618687a8a2L,
        0x5053c36824853c51L,
        unchecked((long)0x96194ce51341144fL),
        unchecked((long)0x943855141544d439L),
        0x5415464e0d90d96L,
        unchecked((long)0xf0da09214f1440c2L),
        0x533944d04513d414L,
        unchecked((long)0x86082181350e6586L),
        0x18277689e89e981dL,
        unchecked((long)0x8920718510308182L),
        0x14e2422441c718b2L,
        unchecked((long)0xe1c73871c35cb287L),
        unchecked((long)0xc70c32cb28e1c514L),
        0x1c61440c204e1c75L,
        unchecked((long)0x90891071c62ca248L),
        unchecked((long)0xa31c70ea2e41c58cL),
        unchecked((long)0xa269a475e86175e7L),
        0x510308175e7a57a8L,
        0xf38718b28920718L,
        0x39961758e5134114L,
        0x728e38550e1ce4ceL,
        unchecked((long)0xc204e1ce5ce0d92dL),
        0x1c62ca2481c61440L,
        unchecked((long)0x85d63944d04503ceL),
        0x5d86075e75338e65L,
        0x75e7657689e69647L
    };
    private static readonly long[] offsetIncrs5 = new long[]
    {
        0xc0000010000000L,
        0x40000060061L,
        0x6000000800000000L,
        unchecked((long)0xdb6ab6db6b003080L),
        0x80040000002db6L,
        0x1148241249245240L,
        0x4002000000104904L,
        unchecked((long)0xa4b2592492292000L),
        0xd80c00009649658L,
        unchecked((long)0x80db6d86db0c001bL),
        unchecked((long)0xc06000036db01b6dL),
        0x6db6c36d86000d86L,
        0x300001b6ddadb6edL,
        unchecked((long)0xe37236e40006c360L),
        0xdb6c46db6236L,
        unchecked((long)0xb91b72000361b018L),
        0x6db7636dbb1b71L,
        0x6124800120100820L,
        0x2482000492492490L,
        unchecked((long)0x9240009008041000L),
        0x555b6a4924924830L,
        0x2000480402080012L,
        unchecked((long)0x8411249249252449L),
        0x24020104000928L,
        0x5892492492922490L,
        0x120d808200049456L,
        0x6924924906da4800L,
        0x6c041000249a01bL,
        unchecked((long)0x924924836d240009L),
        0x6020800124d5adb4L,
        0x2492523692000483L,
        0x104000926846da49L,
        0x49291b49000241b0L,
        unchecked((long)0x92494935636d2492L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x4924924924924924L,
        0x2492492492492492L,
        unchecked((long)0x9249249249249249L),
        0x24924924L
    };
    public Lev2TParametricDescription(int w) : base(w, 2, new int[] { 0, 1, 2, 0, 1, -1, 0, -1, 0, -1, 0, -1, 0, -1, -1, -1, -1, -1, -2, -1, -1, -2, -1, -2, -1, -1, -1, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2, -2 })
    {
    }
}