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
internal class Lev2ParametricDescription : Lucene.Util.Automaton.LevenshteinAutomata.ParametricDescription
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
            if (state < 11)
            {
                int loc = vector * 11 + state;
                offset += Unpack(offsetIncrs2, loc, 2);
                state = Unpack(toStates2, loc, 4) - 1;
            }
        }
        else if (position == w - 3)
        {
            if (state < 21)
            {
                int loc = vector * 21 + state;
                offset += Unpack(offsetIncrs3, loc, 2);
                state = Unpack(toStates3, loc, 5) - 1;
            }
        }
        else if (position == w - 4)
        {
            if (state < 30)
            {
                int loc = vector * 30 + state;
                offset += Unpack(offsetIncrs4, loc, 3);
                state = Unpack(toStates4, loc, 5) - 1;
            }
        }
        else
        {
            if (state < 30)
            {
                int loc = vector * 30 + state;
                offset += Unpack(offsetIncrs5, loc, 3);
                state = Unpack(toStates5, loc, 5) - 1;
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
    // 4 vectors; 11 states per vector; array length = 44
    private static readonly long[] toStates2 = new long[]
    {
        0x3a07603570707054L,
        0x522323232103773aL,
        0x352254543213L
    };
    private static readonly long[] offsetIncrs2 = new long[]
    {
        0x5555520880080000L,
        0x555555L
    };
    // 8 vectors; 21 states per vector; array length = 168
    private static readonly long[] toStates3 = new long[]
    {
        0x7000a560180380a4L,
        0xc015a0180a0194aL,
        unchecked((long)0x8032c58318a301c0L),
        unchecked((long)0x9d8350d403980318L),
        0x3006028ca73a8602L,
        unchecked((long)0xc51462640b21a807L),
        0x2310c4100c62194eL,
        unchecked((long)0xce35884218ce248dL),
        unchecked((long)0xa9285a0691882358L),
        0x1046b5a86b1252b5L,
        0x2110a33892521483L,
        unchecked((long)0xe62906208d63394eL),
        unchecked((long)0xd6a29c4921d6a4a0L),
        0x1aL
    };
    private static readonly long[] offsetIncrs3 = new long[]
    {
        unchecked((long)0xf0c000c8c0080000L),
        0xca808822003f303L,
        0x5555553fa02f0880L,
        0x5555555555555555L,
        0x5555555555555555L,
        0x5555L
    };
    // 16 vectors; 30 states per vector; array length = 480
    private static readonly long[] toStates4 = new long[]
    {
        0x7000a560180380a4L,
        unchecked((long)0xa000000280e0294aL),
        0x6c0b00e029000000L,
        unchecked((long)0x8c4350c59cdc6039L),
        0x600ad00c03380601L,
        0x2962c18c5180e00L,
        0x18c4000c6028c4L,
        unchecked((long)0x8a314603801802b4L),
        0x6328c4520c59c5L,
        0x60d43500e600c651L,
        0x280e339cea180a7L,
        0x4039800000a318c6L,
        unchecked((long)0xd57be96039ec3d0dL),
        0xc0338d6358c4352L,
        0x28c4c81643500e60L,
        0x3194a028c4339d8aL,
        0x590d403980018c4L,
        unchecked((long)0xc4522d57b68e3132L),
        0xc4100c6510d6538L,
        unchecked((long)0x9884218ce248d231L),
        0x318ce318c6398d83L,
        unchecked((long)0xa3609c370c431046L),
        unchecked((long)0xea3ad6958568f7beL),
        0x2d0348c411d47560L,
        unchecked((long)0x9ad43989295ad494L),
        0x3104635ad431ad63L,
        unchecked((long)0x8f73a6b5250b40d2L),
        0x57350eab9d693956L,
        unchecked((long)0x8ce24948520c411dL),
        0x294a398d85608442L,
        0x5694831046318ce5L,
        unchecked((long)0x958460f7b623609cL),
        unchecked((long)0xc411d475616258d6L),
        0x9243ad4941cc520L,
        0x5ad4529ce39ad456L,
        unchecked((long)0xb525073148310463L),
        0x27656939460f7358L,
        0x1d573516L
    };
    private static readonly long[] offsetIncrs4 = new long[]
    {
        0x610600010000000L,
        0x2040000000001000L,
        0x1044209245200L,
        unchecked((long)0x80d86d86006d80c0L),
        0x2001b6030000006dL,
        0x8200011b6237237L,
        0x12490612400410L,
        0x2449001040208000L,
        0x4d80820001044925L,
        0x6da4906da400L,
        unchecked((long)0x9252369001360208L),
        0x24924924924911b6L,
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
    // 32 vectors; 30 states per vector; array length = 960
    private static readonly long[] toStates5 = new long[]
    {
        0x7000a560180380a4L,
        unchecked((long)0xa000000280e0294aL),
        0x580600e029000000L,
        unchecked((long)0x80e0600e529c0029L),
        0x380a418c6388c631L,
        0x316737180e5b02c0L,
        0x300ce01806310d4L,
        unchecked((long)0xc60396c0b00e0290L),
        0xca328c4350c59cdL,
        unchecked((long)0x80e00600ad194656L),
        0x28c402962c18c51L,
        unchecked((long)0x802b40018c4000c6L),
        0xe58b06314603801L,
        unchecked((long)0x8d6b48c6b580e348L),
        0x28c5180e00600ad1L,
        0x18ca31148316716L,
        0x3801802b4031944L,
        unchecked((long)0xc4520c59c58a3146L),
        0xe61956748cab38L,
        0x39cea180a760d435L,
        0xa318c60280e3L,
        0x6029d8350d403980L,
        0x6b5a80e060d873a8L,
        0xf43500e618c638dL,
        0x10d4b55efa580e7bL,
        0x3980300ce358d63L,
        0x57be96039ec3d0d4L,
        0x4656567598c4352dL,
        unchecked((long)0x8c4c81643500e619L),
        0x194a028c4339d8a2L,
        0x590d403980018c43L,
        unchecked((long)0xe348d87628a31320L),
        0xe618d6b4d6b1880L,
        0x5eda38c4c8164350L,
        0x19443594e31148b5L,
        0x31320590d4039803L,
        0x7160c4522d57b68eL,
        unchecked((long)0xd2310c41195674d6L),
        unchecked((long)0x8d839884218ce248L),
        0x1046318ce318c639L,
        0x2108633892348c43L,
        unchecked((long)0xdebfbdef0f63b0f6L),
        unchecked((long)0xd8270dc310c41f7bL),
        unchecked((long)0x8eb5a5615a3defa8L),
        0x70c43104751d583aL,
        0x58568f7bea3609c3L,
        0x41f77ddb7bbeed69L,
        unchecked((long)0x9295ad4942d0348cL),
        unchecked((long)0xad431ad639ad4398L),
        0x5250b40d23104635L,
        unchecked((long)0xce0f6bd0f624a56bL),
        0x348c41f7b9cd7bdL,
        unchecked((long)0xe55a3dce9ad4942dL),
        0x4755cd43aae75a4L,
        0x73a6b5250b40d231L,
        unchecked((long)0xbd7bbcdd6939568fL),
        unchecked((long)0xe24948520c41f779L),
        0x4a398d856084428cL,
        0x14831046318ce529L,
        unchecked((long)0xb16c2110a3389252L),
        0x1f7bdebe739c8f63L,
        unchecked((long)0xed88d82715a520c4L),
        0x58589635a561183dL,
        0x9c569483104751dL,
        unchecked((long)0xc56958460f7b6236L),
        0x520c41f77ddb6719L,
        0x45609243ad4941ccL,
        0x4635ad4529ce39adL,
        unchecked((long)0x90eb525073148310L),
        unchecked((long)0xd6737b8f6bd16c24L),
        unchecked((long)0x941cc520c41f7b9cL),
        unchecked((long)0x95a4e5183dcd62d4L),
        0x483104755cd4589dL,
        0x460f7358b5250731L,
        unchecked((long)0xf779bd6717b56939L)
    };
    private static readonly long[] offsetIncrs5 = new long[]
    {
        0x610600010000000L,
        0x40000000001000L,
        0xb6d56da184180L,
        0x824914800810000L,
        0x2002040000000411L,
        0xc0000b2c5659245L,
        0x6d80d86d86006d8L,
        0x1b61801b60300000L,
        0x6d80c0000b5b76b6L,
        0x46d88dc8dc800L,
        0x6372372001b60300L,
        0x400410082000b1b7L,
        0x2080000012490612L,
        0x6d49241849001040L,
        unchecked((long)0x912400410082000bL),
        0x402080004112494L,
        0xb2c49252449001L,
        0x4906da4004d80820L,
        0x136020800006daL,
        unchecked((long)0x82000b5b69241b69L),
        0x6da4948da4004d80L,
        0x3690013602080004L,
        0x49249249b1b69252L,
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
        0x2492492492492492L
    };
    public Lev2ParametricDescription(int w) : base(w, 2, new int[] { 0, 1, 2, 0, 1, -1, 0, -1, 0, -1, 0, -1, -1, -1, -1, -2, -1, -2, -1, -2, -1, -2, -2, -2, -2, -2, -2, -2, -2, -2 })
    {
    }
}