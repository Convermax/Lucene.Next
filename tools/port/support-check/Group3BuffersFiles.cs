using System.Diagnostics;
using System.Globalization;
using System.Text;
using Lucene.Support;

namespace SupportCheck;

internal static class Group3BuffersFiles
{
    public static void Run(CheckOut @out)
    {
        CheckByteBuffer(@out);
        CheckBufferViews(@out);
        CheckCrc32(@out);
        CheckDeflaterInflater(@out);
        CheckFilesFsUtils(@out);
        CheckChannelsStreams(@out);
    }

    public static void BenchHotPaths()
    {
        var rng = new Rng(0x5555_1234L);
        byte[] data64k = new byte[65536];
        for (int i = 0; i < data64k.Length; i++) data64k[i] = (byte)rng.NextInt();

        var crc = new CRC32();
        for (int i = 0; i < 200; i++)
            crc.Update(data64k, 0, data64k.Length);
        crc.Reset();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 4000; i++)
            crc.Update(data64k, 0, data64k.Length);
        long crcBulkMs = sw.ElapsedMilliseconds;
        long crcSink = crc.GetValue();

        for (int i = 0; i < 200_000; i++)
            crc.Update(i);
        crc.Reset();
        sw.Restart();
        for (int i = 0; i < 4_000_000; i++)
            crc.Update(i);
        long crcByteMs = sw.ElapsedMilliseconds;
        crcSink ^= crc.GetValue();

        var bbCrc = ByteBuffer.Wrap(data64k);
        for (int i = 0; i < 200; i++)
        {
            bbCrc.Position = 0;
            crc.Update(bbCrc);
        }
        crc.Reset();
        sw.Restart();
        for (int i = 0; i < 4000; i++)
        {
            bbCrc.Position = 0;
            crc.Update(bbCrc);
        }
        long crcBbMs = sw.ElapsedMilliseconds;
        crcSink ^= crc.GetValue();

        byte[] raw = new byte[4096];
        for (int i = 0; i < raw.Length; i++) raw[i] = (byte)rng.NextInt();
        var bb = ByteBuffer.Wrap(raw);
        long sink = 0;

        long MeasureBb(ByteOrder order, Action<ByteBuffer> fn)
        {
            bb.Order = order;
            for (int i = 0; i < 200; i++)
                fn(bb);
            var t = Stopwatch.StartNew();
            for (int i = 0; i < 20_000; i++)
                fn(bb);
            return t.ElapsedMilliseconds;
        }

        long getIntLe = MeasureBb(ByteOrder.LittleEndian, b => { for (int o = 0; o < 4096; o += 4) sink += b.GetInt(o); });
        long getIntBe = MeasureBb(ByteOrder.BigEndian, b => { for (int o = 0; o < 4096; o += 4) sink += b.GetInt(o); });
        long getLongLe = MeasureBb(ByteOrder.LittleEndian, b => { for (int o = 0; o < 4096; o += 8) sink += b.GetLong(o); });
        long getLongBe = MeasureBb(ByteOrder.BigEndian, b => { for (int o = 0; o < 4096; o += 8) sink += b.GetLong(o); });
        long putIntLe = MeasureBb(ByteOrder.LittleEndian, b => { b.Position = 0; for (int o = 0; o < 1024; o++) b.PutInt(o); });
        long putIntBe = MeasureBb(ByteOrder.BigEndian, b => { b.Position = 0; for (int o = 0; o < 1024; o++) b.PutInt(o); });
        long putLongLe = MeasureBb(ByteOrder.LittleEndian, b => { b.Position = 0; for (int o = 0; o < 512; o++) b.PutLong(o); });
        long putLongBe = MeasureBb(ByteOrder.BigEndian, b => { b.Position = 0; for (int o = 0; o < 512; o++) b.PutLong(o); });

        byte[] bulkDst = new byte[4096];
        for (int i = 0; i < 200; i++)
        {
            bb.Position = 0;
            bb.Get(bulkDst, 0, bulkDst.Length);
        }
        sw.Restart();
        for (int i = 0; i < 200_000; i++)
        {
            bb.Position = 0;
            bb.Get(bulkDst, 0, bulkDst.Length);
        }
        long getBulkRelMs = sw.ElapsedMilliseconds;
        sink ^= bulkDst[0];

        for (int i = 0; i < 200; i++)
            bb.Get(0, bulkDst, 0, bulkDst.Length);
        sw.Restart();
        for (int i = 0; i < 200_000; i++)
            bb.Get(0, bulkDst, 0, bulkDst.Length);
        long getBulkAbsMs = sw.ElapsedMilliseconds;
        sink ^= bulkDst[1];

        long[] ldst = new long[512];
        int[] idst = new int[1024];
        float[] fdst = new float[1024];
        long viewLongLe = MeasureBb(ByteOrder.LittleEndian, b => { b.Position = 0; b.AsLongBuffer().Get(ldst, 0, 512); });
        long viewLongBe = MeasureBb(ByteOrder.BigEndian, b => { b.Position = 0; b.AsLongBuffer().Get(ldst, 0, 512); });
        long viewIntLe = MeasureBb(ByteOrder.LittleEndian, b => { b.Position = 0; b.AsIntBuffer().Get(idst, 0, 1024); });
        long viewIntBe = MeasureBb(ByteOrder.BigEndian, b => { b.Position = 0; b.AsIntBuffer().Get(idst, 0, 1024); });
        long viewFloatLe = MeasureBb(ByteOrder.LittleEndian, b => { b.Position = 0; b.AsFloatBuffer().Get(fdst, 0, 1024); });
        long viewFloatBe = MeasureBb(ByteOrder.BigEndian, b => { b.Position = 0; b.AsFloatBuffer().Get(fdst, 0, 1024); });

        Console.WriteLine($"CRC32: bulk64k={crcBulkMs}ms byte={crcByteMs}ms bb={crcBbMs}ms (sink={crcSink})");
        Console.WriteLine($"ByteBuffer: getIntLE={getIntLe}ms getIntBE={getIntBe}ms getLongLE={getLongLe}ms getLongBE={getLongBe}ms putIntLE={putIntLe}ms putIntBE={putIntBe}ms putLongLE={putLongLe}ms putLongBE={putLongBe}ms getBulkRel={getBulkRelMs}ms getBulkAbs={getBulkAbsMs}ms");
        Console.WriteLine($"Views: longLE={viewLongLe}ms longBE={viewLongBe}ms intLE={viewIntLe}ms intBE={viewIntBe}ms floatLE={viewFloatLe}ms floatBE={viewFloatBe}ms (sink={sink ^ ldst[0] ^ idst[0]})");
    }

    private static void MixBytes(CheckOut @out, byte[] arr, int off, int len)
    {
        @out.Mix(len);
        for (int i = 0; i < len; i++) @out.Mix(arr[off + i] & 0xFF);
    }

    private static string FmtOrder(ByteOrder o) => o == ByteOrder.LittleEndian ? "LE" : "BE";

    private static string FmtArray<T>(T[] arr) => "[" + string.Join(", ", arr.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture))) + "]";

    private static void CheckByteBuffer(CheckOut @out)
    {
        @out.Section("ByteBuffer");
        var rng = new Rng(0x3131_0001L);

        byte[] raw = new byte[32];
        for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(i * 7 + 3);
        ByteBuffer w1 = ByteBuffer.Wrap(raw);
        @out.Line("wrap.cap", w1.Capacity);
        @out.Line("wrap.pos", w1.Position);
        @out.Line("wrap.lim", w1.Limit);
        @out.Line("wrap.rem", w1.Remaining);
        @out.Line("wrap.hasRem", w1.HasRemaining);
        @out.Line("wrap.ro", w1.IsReadOnly);
        @out.Line("wrap.hasArr", w1.HasArray);
        @out.Line("wrap.order", FmtOrder(w1.Order));
        @out.Count(8);

        ByteBuffer w2 = ByteBuffer.Wrap(raw, 4, 12);
        @out.Line("wrapSlice.cap", w2.Capacity);
        @out.Line("wrapSlice.pos", w2.Position);
        @out.Line("wrapSlice.lim", w2.Limit);
        @out.Line("wrapSlice.rem", w2.Remaining);
        @out.Line("wrapSlice.arrOff", w2.ArrayOffset);
        @out.Count(5);

        @out.Line("wrap.badOff", @out.Catch(() => ByteBuffer.Wrap(raw, -1, 1)));
        @out.Line("wrap.badLen", @out.Catch(() => ByteBuffer.Wrap(raw, 0, -1)));
        @out.Line("wrap.overflow", @out.Catch(() => ByteBuffer.Wrap(raw, 30, 5)));
        @out.Line("wrap.null", @out.Catch(() => ByteBuffer.Wrap(null!, 0, 0)));
        @out.Line("alloc.neg", @out.Catch(() => ByteBuffer.Allocate(-1)));
        ByteBuffer a0 = ByteBuffer.Allocate(16);
        byte[] zeros = new byte[16];
        a0.Get(zeros);
        bool allZero = true;
        foreach (byte bt in zeros) if (bt != 0) allZero = false;
        @out.Line("alloc.zeroed", allZero);
        @out.Line("alloc.arrLenEqCap", a0.Array.Length == a0.Capacity);
        @out.Count(2);

        ByteBuffer b = ByteBuffer.Allocate(64);
        @out.Line("pos.neg", @out.Catch(() => b.Position = -1));
        @out.Line("pos.gtLim", @out.Catch(() => b.Position = 65));
        @out.Line("lim.neg", @out.Catch(() => b.Limit = -1));
        @out.Line("lim.gtCap", @out.Catch(() => b.Limit = 65));
        b.Position = 20;
        b.Limit = 10;
        @out.Line("lim.clampsPos", b.Position);
        b.Clear();
        @out.Line("clear.pos", b.Position);
        @out.Line("clear.lim", b.Limit);
        b.Put((byte)1).Put((byte)2).Put((byte)3);
        b.Flip();
        @out.Line("flip.pos", b.Position);
        @out.Line("flip.lim", b.Limit);
        b.Get();
        b.Rewind();
        @out.Line("rewind.pos", b.Position);
        @out.Line("rewind.lim", b.Limit);
        @out.Count(7);

        b.Clear();
        b.Order = ByteOrder.LittleEndian;
        ByteBuffer dup = b.Duplicate();
        @out.Line("dup.order", FmtOrder(dup.Order));
        @out.Line("dup.eq", b.Equals(dup));
        @out.Line("dup.hashEq", b.GetHashCode() == dup.GetHashCode());
        ByteBuffer ro = b.AsReadOnlyBuffer();
        @out.Line("ro.order", FmtOrder(ro.Order));
        @out.Line("ro.isRo", ro.IsReadOnly);
        @out.Line("ro.hasArr", ro.HasArray);
        string bStr = b.ToString();
        @out.Line("bb.strSuffix", bStr[bStr.IndexOf('[')..]);
        string sbStr = b.AsShortBuffer().ToString();
        @out.Line("sb.strSuffix", sbStr[sbStr.IndexOf('[')..]);
        string ibStr = b.AsIntBuffer().ToString();
        @out.Line("ib.strSuffix", ibStr[ibStr.IndexOf('[')..]);
        string lbStr = b.AsLongBuffer().ToString();
        @out.Line("lb.strSuffix", lbStr[lbStr.IndexOf('[')..]);
        string fbStr = b.AsFloatBuffer().ToString();
        @out.Line("fb.strSuffix", fbStr[fbStr.IndexOf('[')..]);
        @out.Count(5);
        @out.Line("ro.putByte", @out.Catch(() => ro.Put((byte)5)));
        @out.Line("ro.putInt", @out.Catch(() => ro.PutInt(5)));
        @out.Line("ro.putShort", @out.Catch(() => ro.PutShort((short)5)));
        @out.Line("ro.putLong", @out.Catch(() => ro.PutLong(5L)));
        @out.Line("ro.putFloat", @out.Catch(() => ro.PutFloat(1.5f)));
        @out.Line("ro.putArr", @out.Catch(() => ro.Put(new byte[2], 0, 2)));
        @out.Line("ro.putBuf", @out.Catch(() => ro.Put(ByteBuffer.Allocate(2))));
        @out.Count(4);

        b.Clear();
        b.Put((byte)10).Put((byte)20).Put((byte)30).Put((byte)40);
        b.Position = 1;
        b.Limit = 3;
        @out.Line("put.self", @out.Catch(() => b.Put(b)));

        ByteBuffer e1 = ByteBuffer.Wrap(new byte[] { 9, 1, 2, 3, 8 });
        ByteBuffer e2 = ByteBuffer.Wrap(new byte[] { 1, 2, 3 });
        e1.Position = 1;
        e1.Limit = 4;
        @out.Line("eq.slice", e1.Equals(e2));
        @out.Line("hash.slice", e1.GetHashCode() == e2.GetHashCode());
        @out.Line("hash.123", e2.GetHashCode());
        @out.Line("hash.ff12", ByteBuffer.Wrap(new byte[] { 0xFF, 1, 2 }).GetHashCode());
        @out.Count(2);

        ByteBuffer edge = ByteBuffer.Allocate(16);
        edge.Position = 15;
        @out.Line("getInt.underflow", @out.Catch(() => edge.GetInt()));
        @out.Line("getShort.underflow", @out.Catch(() => edge.GetShort()));
        @out.Line("getLong.underflow", @out.Catch(() => edge.GetLong()));
        byte[] tmp = new byte[4];
        @out.Line("getArr.underflow", @out.Catch(() => edge.Get(tmp, 0, 2)));
        @out.Line("getArr.destOob", @out.Catch(() => edge.Get(tmp, 3, 2)));
        @out.Line("getArr.negOff", @out.Catch(() => edge.Get(tmp, -1, 1)));
        @out.Line("getArr.negLen", @out.Catch(() => edge.Get(tmp, 0, -1)));
        @out.Line("getIdxArr.negIdx", @out.Catch(() => edge.Get(-1, tmp, 0, 1)));
        @out.Line("getIdxArr.negLen", @out.Catch(() => edge.Get(0, tmp, 0, -1)));
        @out.Line("getIdxArr.destOob", @out.Catch(() => edge.Get(0, tmp, 3, 2)));
        @out.Line("putArr.overflow", @out.Catch(() => edge.Put(tmp, 0, 2)));
        @out.Line("putArr.negLen", @out.Catch(() => edge.Put(tmp, 0, -1)));
        @out.Line("putArr.srcOob", @out.Catch(() => edge.Put(tmp, 3, 2)));
        // Documented in docs/java-to-csharp.md: ByteBuffer.Get(int) throws ArgumentOutOfRangeException (caught by ByteBuffersDataInput.ReadByte)
        @out.Line("getIdx.negThrew", @out.Catch(() => edge.Get(-1)) != "OK");
        @out.Line("getIdx.limThrew", @out.Catch(() => edge.Get(16)) != "OK");
        @out.Line("getIntIdx.neg", @out.Catch(() => edge.GetInt(-1)));
        @out.Line("getIntIdx.lim", @out.Catch(() => edge.GetInt(16)));
        @out.Line("putShortIdx.neg", @out.Catch(() => edge.PutShort(-1, (short)1)));
        @out.Line("putShortIdx.lim", @out.Catch(() => edge.PutShort(16, (short)1)));
        edge.Limit = 16;
        edge.Position = 15;
        @out.Line("putInt.overflow", @out.Catch(() => edge.PutInt(42)));
        @out.Line("putShort.overflow", @out.Catch(() => edge.PutShort((short)42)));
        @out.Line("putLong.overflow", @out.Catch(() => edge.PutLong(42L)));
        @out.Line("putFloat.overflow", @out.Catch(() => edge.PutFloat(1.0f)));
        @out.Line("put.overflow", @out.Catch(() => { edge.Position = 16; edge.Put((byte)1); }));
        @out.Line("put.overflowPosUnchanged", edge.Position);
        @out.Count(1);

        ByteBuffer rb = ByteBuffer.Allocate(128);
        byte[] scratch = new byte[32];
        for (int i = 0; i < 5000; i++)
        {
            int op = rng.NextInt(14);
            switch (op)
            {
                case 0: rb.Order = rng.NextBoolean() ? ByteOrder.BigEndian : ByteOrder.LittleEndian; @out.Count(); break;
                case 1: rb.Clear(); @out.Count(); break;
                case 2: rb.Flip(); @out.Count(); break;
                case 3: rb.Rewind(); @out.Count(); break;
                case 4:
                    int lim = rng.NextInt(rb.Capacity + 2) - 1;
                    @out.Mix(@out.Catch(() => rb.Limit = lim));
                    break;
                case 5:
                    int pos = rng.NextInt(rb.Limit + 2) - 1;
                    @out.Mix(@out.Catch(() => rb.Position = pos));
                    break;
                case 6:
                    byte v = (byte)rng.NextInt();
                    @out.Mix(@out.Catch(() => rb.Put(v)));
                    break;
                case 7:
                    short sv = (short)rng.NextInt();
                    @out.Mix(@out.Catch(() => rb.PutShort(sv)));
                    break;
                case 8:
                    int iv = rng.NextInt();
                    @out.Mix(@out.Catch(() => rb.PutInt(iv)));
                    break;
                case 9:
                    long lv = rng.NextLong();
                    @out.Mix(@out.Catch(() => rb.PutLong(lv)));
                    break;
                case 10:
                    float fv = BitConverter.Int32BitsToSingle(rng.NextInt());
                    @out.Mix(@out.Catch(() => rb.PutFloat(fv)));
                    break;
                case 11: @out.Mix(@out.CatchVal(() => rb.GetInt(), x => x.ToString(CultureInfo.InvariantCulture))); break;
                case 12: @out.Mix(@out.CatchVal(() => rb.GetLong(), x => x.ToString(CultureInfo.InvariantCulture))); break;
                default: @out.Mix(@out.CatchVal(() => rb.GetShort(), x => x.ToString(CultureInfo.InvariantCulture))); break;
            }
            @out.Mix(rb.Position);
            @out.Mix(rb.Limit);
        }
        rb.Clear();
        for (int i = 0; i < rb.Capacity; i++) @out.Mix(rb.Get(i) & 0xFF);
        @out.Count(rb.Capacity);
        @out.DigestLine("bb.rand");

        rb.Clear();
        rb.Order = ByteOrder.BigEndian;
        rb.PutFloat(0, 3.25f);
        @out.MixFloat(rb.GetFloat(0));
        rb.Order = ByteOrder.LittleEndian;
        rb.PutFloat(4, -7.5f);
        @out.MixFloat(rb.GetFloat(4));
        rb.PutShort(8, (short)-12345);
        @out.Mix(rb.GetShort(8));
        rb.Get(0, scratch, 2, 10);
        MixBytes(@out, scratch, 2, 10);
        @out.Count(7);
        @out.DigestLine("bb.abs");

        ByteBuffer src = ByteBuffer.Allocate(16);
        src.Order = ByteOrder.LittleEndian;
        src.PutLong(0x0102030405060708L);
        src.PutInt(0x11223344);
        src.Flip();
        ByteBuffer dst = ByteBuffer.Allocate(20);
        dst.Put(src);
        @out.Line("putBuf.srcPos", src.Position);
        @out.Line("putBuf.dstPos", dst.Position);
        dst.Flip();
        MixBytes(@out, dst.Array, 0, dst.Limit);
        @out.Count(3);
        @out.DigestLine("bb.putBuf");

        @out.EndSection("ByteBuffer");
    }

    private static void CheckBufferViews(CheckOut @out)
    {
        @out.Section("BufferViews");
        var rng = new Rng(0x3131_0002L);
        int[] lens = [0, 1, 2, 3, 4, 7, 8, 9, 13, 15, 16, 17, 32, 64];
        ByteOrder[] orders = [ByteOrder.BigEndian, ByteOrder.LittleEndian];

        foreach (ByteOrder order in orders)
        {
            foreach (int n in lens)
            {
                byte[] backing = new byte[n];
                for (int i = 0; i < n; i++) backing[i] = (byte)rng.NextInt();

                ByteBuffer bb = ByteBuffer.Wrap(backing);
                bb.Order = order;
                ShortBuffer sb = bb.AsShortBuffer();
                @out.Mix(sb.Remaining);
                short[] sDst = new short[sb.Remaining + 2];
                @out.Mix(@out.Catch(() => sb.Get(sDst, 1, sb.Remaining)));
                for (int i = 0; i < sDst.Length; i++) @out.Mix(sDst[i]);

                ByteBuffer bb2 = ByteBuffer.Wrap(new byte[n]);
                bb2.Order = order;
                ShortBuffer sb2 = bb2.AsShortBuffer();
                short[] sSrc = new short[sb2.Remaining];
                for (int i = 0; i < sSrc.Length; i++) sSrc[i] = (short)rng.NextInt();
                @out.Mix(@out.Catch(() => sb2.Put(sSrc)));
                @out.Mix(sb2.Remaining);
                MixBytes(@out, bb2.Array, 0, n);

                ByteBuffer ibb = ByteBuffer.Wrap(backing);
                ibb.Order = order;
                IntBuffer ib = ibb.AsIntBuffer();
                int[] iDst = new int[n / 4 + 2];
                int iCnt = n / 4;
                @out.Mix(@out.Catch(() => ib.Get(iDst, 1, iCnt)));
                for (int i = 0; i < iDst.Length; i++) @out.Mix(iDst[i]);

                ByteBuffer lbb0 = ByteBuffer.Wrap(backing);
                lbb0.Order = order;
                LongBuffer lb = lbb0.AsLongBuffer();
                @out.Mix(lb.Remaining);
                @out.Mix(lb.Position);
                long[] lDst = new long[lb.Remaining + 2];
                @out.Mix(@out.Catch(() => lb.Get(lDst, 1, lb.Remaining)));
                for (int i = 0; i < lDst.Length; i++) @out.Mix(lDst[i]);

                ByteBuffer lbb = ByteBuffer.Wrap(new byte[n]);
                lbb.Order = order;
                LongBuffer lb2 = lbb.AsLongBuffer();
                long[] lSrc = new long[lb2.Remaining];
                for (int i = 0; i < lSrc.Length; i++) lSrc[i] = rng.NextLong();
                @out.Mix(@out.Catch(() => lb2.Put(lSrc)));
                @out.Mix(lb2.Position);
                MixBytes(@out, lbb.Array, 0, n);

                ByteBuffer fbb0 = ByteBuffer.Wrap(backing);
                fbb0.Order = order;
                SingleBuffer fb = fbb0.AsFloatBuffer();
                @out.Mix(fb.Remaining);
                @out.Mix(fb.Position);
                float[] fDst = new float[fb.Remaining + 2];
                @out.Mix(@out.Catch(() => fb.Get(fDst, 1, fb.Remaining)));
                for (int i = 0; i < fDst.Length; i++) @out.MixFloat(fDst[i]);

                ByteBuffer fbb = ByteBuffer.Wrap(new byte[n]);
                fbb.Order = order;
                SingleBuffer fb2 = fbb.AsFloatBuffer();
                float[] fSrc = new float[fb2.Remaining];
                for (int i = 0; i < fSrc.Length; i++) fSrc[i] = BitConverter.Int32BitsToSingle(rng.NextInt());
                @out.Mix(@out.Catch(() => fb2.Put(fSrc)));
                @out.Mix(fb2.Position);
                MixBytes(@out, fbb.Array, 0, n);
            }
        }
        @out.DigestLine("views.bulk");

        ByteBuffer @base = ByteBuffer.Allocate(32);
        @base.Order = ByteOrder.LittleEndian;
        ShortBuffer sv = @base.AsShortBuffer();
        IntBuffer iv = @base.AsIntBuffer();
        LongBuffer lv = @base.AsLongBuffer();
        SingleBuffer fv = @base.AsFloatBuffer();
        short[] sa = new short[4];
        int[] ia = new int[4];
        long[] la = new long[4];
        float[] fa = new float[4];

        @out.Line("sv.get.negOff", @out.Catch(() => sv.Get(sa, -1, 1)));
        @out.Line("sv.get.negLen", @out.Catch(() => sv.Get(sa, 0, -1)));
        @out.Line("sv.get.oob", @out.Catch(() => sv.Get(sa, 3, 2)));
        @out.Line("sv.get.uf", @out.Catch(() => sv.Get(new short[20], 0, 20)));
        @out.Line("sv.put.of", @out.Catch(() => sv.Put(new short[20])));
        @out.Line("sv.put.ro", @out.Catch(() => @base.AsReadOnlyBuffer().AsShortBuffer().Put(new short[1])));

        @out.Line("iv.get.negOff", @out.Catch(() => iv.Get(ia, -1, 1)));
        @out.Line("iv.get.negLen", @out.Catch(() => iv.Get(ia, 0, -1)));
        @out.Line("iv.get.oob", @out.Catch(() => iv.Get(ia, 3, 2)));
        @out.Line("iv.get.uf", @out.Catch(() => iv.Get(new int[10], 0, 10)));

        @out.Line("lv.pos.neg", @out.Catch(() => lv.Position = -1));
        @out.Line("lv.pos.gtLim", @out.Catch(() => lv.Position = 5));
        @out.Line("lv.pos.overflow", @out.Catch(() => lv.Position = 0x2000_0001));
        @out.Line("lv.get.negOff", @out.Catch(() => lv.Get(la, -1, 1)));
        @out.Line("lv.get.oob", @out.Catch(() => lv.Get(la, 3, 2)));
        @out.Line("lv.get.uf", @out.Catch(() => lv.Get(new long[10], 0, 10)));
        @out.Line("lv.put.of", @out.Catch(() => lv.Put(new long[10])));
        @out.Line("lv.put.ro", @out.Catch(() => @base.AsReadOnlyBuffer().AsLongBuffer().Put(new long[1])));
        @out.Line("lv.putIdx.ro", @out.Catch(() => @base.AsReadOnlyBuffer().AsLongBuffer().Put(0, la, 0, 1)));
        @out.Line("lv.putIdx.zeroBadOff", @out.Catch(() => lv.Put(0, la, -1, 0)));
        @out.Line("lv.putIdx.zeroBadBOff", @out.Catch(() => lv.Put(-1, la, 0, 0)));
        @out.Line("lv.putIdx.oob", @out.Catch(() => lv.Put(3, la, 0, 2)));
        @out.Line("lv.putIdx.srcOob", @out.Catch(() => lv.Put(0, la, 3, 2)));

        @out.Line("fv.pos.neg", @out.Catch(() => fv.Position = -1));
        @out.Line("fv.pos.gtLim", @out.Catch(() => fv.Position = 9));
        @out.Line("fv.pos.overflow", @out.Catch(() => fv.Position = 0x4000_0001));
        @out.Line("fv.get.negOff", @out.Catch(() => fv.Get(fa, -1, 1)));
        @out.Line("fv.get.oob", @out.Catch(() => fv.Get(fa, 3, 2)));
        @out.Line("fv.get.uf", @out.Catch(() => fv.Get(new float[10], 0, 10)));
        @out.Line("fv.put.of", @out.Catch(() => fv.Put(new float[10])));
        @out.Line("fv.put.ro", @out.Catch(() => @base.AsReadOnlyBuffer().AsFloatBuffer().Put(new float[1])));

        long[] src4 = [11L, 22L, 33L, 44L];
        lv.Position = 1;
        lv.Put(1, src4, 1, 2);
        @out.Line("lv.putIdx.pos", lv.Position);
        long[] out4 = new long[4];
        lv.Position = 0;
        lv.Get(out4, 0, 4);
        @out.Line("lv.putIdx.vals", FmtArray(out4));
        @out.Count(3);

        long[] live = [1L, 2L, 3L];
        LongBuffer wrapped = LongBuffer.Wrap(live);
        live[1] = 99L;
        long[] readLive = new long[3];
        wrapped.Get(readLive, 0, 3);
        @out.Line("lv.wrap.liveRead", FmtArray(readLive));
        wrapped.Position = 0;
        wrapped.Put([7L, 8L, 9L]);
        @out.Line("lv.wrap.liveWrite", FmtArray(live));
        @out.Count(2);

        long[] eqData = [0x0102030405060708L, -1L, 0x123456789ABCDEF0L];
        ByteBuffer beBytes = ByteBuffer.Allocate(24);
        beBytes.Order = ByteOrder.BigEndian;
        beBytes.AsLongBuffer().Put(eqData);
        ByteBuffer leBytes = ByteBuffer.Allocate(24);
        leBytes.Order = ByteOrder.LittleEndian;
        leBytes.AsLongBuffer().Put(eqData);
        LongBuffer lbBe = beBytes.AsLongBuffer();
        LongBuffer lbLe = leBytes.AsLongBuffer();
        LongBuffer lbWrap = LongBuffer.Wrap(eqData);
        @out.Line("lv.eq.beLe", lbBe.Equals(lbLe));
        @out.Line("lv.eq.wrapBe", lbWrap.Equals(lbBe));
        @out.Line("lv.hash.be", lbBe.GetHashCode());
        @out.Line("lv.hash.le", lbLe.GetHashCode());
        @out.Line("lv.hash.wrap", lbWrap.GetHashCode());
        lbWrap.Position = 1;
        @out.Line("lv.eq.posDiff", lbWrap.Equals(lbBe));
        @out.Line("lv.hash.pos1", lbWrap.GetHashCode());
        @out.Count(7);

        ByteBuffer sliceHost = ByteBuffer.Allocate(24);
        sliceHost.Order = ByteOrder.LittleEndian;
        sliceHost.Position = 3;
        LongBuffer lSlice = sliceHost.AsLongBuffer();
        @out.Line("lv.sliceRem", lSlice.Remaining);
        lSlice.Put([unchecked((long)0xAAAABBBBCCCCDDDDUL), 0x1111222233334444L]);
        lSlice.Position = 0;
        long[] lOut = new long[2];
        lSlice.Get(lOut, 0, 2);
        @out.Line("lv.sliceVals", FmtArray(lOut));
        @out.Count(3);

        ByteBuffer sbEqBuf1 = ByteBuffer.Wrap(new byte[] { 0, 1, 0, 2 });
        sbEqBuf1.Order = ByteOrder.BigEndian;
        ShortBuffer sbEq1 = sbEqBuf1.AsShortBuffer();
        ByteBuffer sbEqBuf2 = ByteBuffer.Wrap(new byte[] { 1, 0, 2, 0 });
        sbEqBuf2.Order = ByteOrder.LittleEndian;
        ShortBuffer sbEq2 = sbEqBuf2.AsShortBuffer();
        @out.Line("sv.eq", sbEq1.Equals(sbEq2));
        @out.Line("sv.hash", sbEq1.GetHashCode());

        ByteBuffer ib1 = ByteBuffer.Wrap(new byte[] { 0, 0, 0, 1, 0, 0, 0, 2 });
        ib1.Order = ByteOrder.BigEndian;
        IntBuffer ibEq1 = ib1.AsIntBuffer();
        ByteBuffer ib2 = ByteBuffer.Wrap(new byte[] { 1, 0, 0, 0, 2, 0, 0, 0 });
        ib2.Order = ByteOrder.LittleEndian;
        IntBuffer ibEq2 = ib2.AsIntBuffer();
        @out.Line("iv.eq", ibEq1.Equals(ibEq2));
        @out.Line("iv.hash", ibEq1.GetHashCode());

        ByteBuffer fbb1 = ByteBuffer.Allocate(8);
        fbb1.Order = ByteOrder.BigEndian;
        fbb1.AsFloatBuffer().Put([-0.0f, BitConverter.Int32BitsToSingle(0x7fc01234)]);
        ByteBuffer fbb2 = ByteBuffer.Allocate(8);
        fbb2.Order = ByteOrder.LittleEndian;
        fbb2.AsFloatBuffer().Put([0.0f, BitConverter.Int32BitsToSingle(0x7fc05678)]);
        SingleBuffer fbEq1 = fbb1.AsFloatBuffer();
        SingleBuffer fbEq2 = fbb2.AsFloatBuffer();
        @out.Line("fv.eq.negZeroNan", fbEq1.Equals(fbEq2));
        @out.Line("fv.hash", fbEq1.GetHashCode());
        @out.Count(6);

        @out.EndSection("BufferViews");
    }

    private static void CheckCrc32(CheckOut @out)
    {
        @out.Section("CRC32");
        var rng = new Rng(0x3131_0003L);
        var crc = new CRC32();
        @out.Line("init", crc.GetValue());
        crc.Update(-1);
        @out.Line("upd.neg1", crc.GetValue());
        crc.Update(0x12345678);
        @out.Line("upd.bigInt", crc.GetValue());
        crc.Reset();
        @out.Line("afterReset", crc.GetValue());
        @out.Count(4);

        @out.Line("upd.null", @out.Catch(() => crc.Update(null!, 0, 0)));
        @out.Line("upd.negOff", @out.Catch(() => crc.Update(new byte[4], -1, 1)));
        @out.Line("upd.negLen", @out.Catch(() => crc.Update(new byte[4], 0, -1)));
        @out.Line("upd.oob", @out.Catch(() => crc.Update(new byte[4], 3, 2)));

        byte[] buf = new byte[1024];
        for (int i = 0; i < buf.Length; i++) buf[i] = (byte)rng.NextInt();
        ByteBuffer bb = ByteBuffer.Wrap(buf, 7, 123);
        crc.Reset();
        crc.Update(bb);
        @out.Line("updBB.val", crc.GetValue());
        @out.Line("updBB.pos", bb.Position);
        @out.Line("updBB.lim", bb.Limit);
        @out.Count(3);

        crc.Reset();
        for (int i = 0; i < 10000; i++)
        {
            int op = rng.NextInt(5);
            switch (op)
            {
                case 0: crc.Update(rng.NextInt()); break;
                case 1:
                    int len = rng.NextInt(64);
                    int off = rng.NextInt(buf.Length - len + 1);
                    crc.Update(buf, off, len);
                    break;
                case 2:
                    int pos = rng.NextInt(buf.Length);
                    int blen = rng.NextInt(Math.Min(64, buf.Length - pos) + 1);
                    ByteBuffer sub = ByteBuffer.Wrap(buf, pos, blen);
                    crc.Update(sub);
                    @out.Mix(sub.Position);
                    break;
                case 3: crc.Reset(); break;
                default: @out.Mix(crc.GetValue()); break;
            }
            @out.Count();
        }
        @out.Mix(crc.GetValue());
        @out.DigestLine("crc.rand");

        var cosCrc = new CRC32();
        var baos = new MemoryStream();
        using (var cos = new CheckedOutputStream(baos, cosCrc))
        {
            cos.Write(new byte[] { 10, 20, 30, 40 }, 1, 2);
            cos.Flush();
        }
        @out.Line("cos.val", cosCrc.GetValue());
        @out.Line("cos.len", baos.ToArray().Length);

        var errCrc = new CRC32();
        var failing = new FailingStream();
        var errCos = new CheckedOutputStream(failing, errCrc);
        @out.Line("cos.err", @out.Catch(() => errCos.Write(new byte[] { 1, 2, 3 }, 0, 3)));
        @out.Line("cos.errCrc", errCrc.GetValue());
        @out.Count(3);

        @out.EndSection("CRC32");
    }

    private sealed class FailingStream : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("boom");
    }

    private static byte[] DeflateAll(byte[] input, int level, bool noWrap, byte[]? dict)
    {
        var d = new Deflater(level, noWrap);
        try
        {
            if (dict != null) d.SetDictionary(dict);
            d.SetInput(input);
            d.Finish();
            var bos = new MemoryStream();
            byte[] buf = new byte[7];
            while (!d.Finished())
            {
                int n = d.Deflate(buf);
                if (n > 0) bos.Write(buf, 0, n);
                else if (d.NeedsInput()) break;
            }
            return bos.ToArray();
        }
        finally
        {
            d.End();
        }
    }

    private static byte[] InflateAll(byte[] compressed, bool noWrap, byte[]? dict, bool dummyByte, int chunkSize, CheckOut @out)
    {
        byte[] input = dummyByte ? Arrays.CopyOf(compressed, compressed.Length + 1) : compressed;
        var inf = new Inflater(noWrap);
        try
        {
            if (noWrap && dict != null) inf.SetDictionary(dict);
            inf.SetInput(input);
            var bos = new MemoryStream();
            byte[] buf = new byte[chunkSize];
            while (!inf.Finished())
            {
                int n = inf.Inflate(buf);
                if (n > 0) bos.Write(buf, 0, n);
                if (inf.NeedsDictionary())
                {
                    @out.Mix(1);
                    if (dict != null) inf.SetDictionary(dict);
                    else break;
                }
                else if (n == 0 && inf.NeedsInput())
                {
                    break;
                }
            }
            @out.Mix(inf.Finished());
            if (dict == null && noWrap == false && dummyByte == false && chunkSize == -1)
            {
                @out.Mix(inf.TotalIn);
            }
            @out.Mix(inf.TotalOut);
            return bos.ToArray();
        }
        finally
        {
            inf.End();
        }
    }

    private static void CheckDeflaterInflater(CheckOut @out)
    {
        @out.Section("DeflaterInflater");
        var rng = new Rng(0x3131_0004L);

        @out.Line("def.badLow", @out.Catch(() => _ = new Deflater(-2)));
        @out.Line("def.badHigh", @out.Catch(() => _ = new Deflater(10)));

        byte[] empty = [];
        byte[] one = [42];
        byte[] rep = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("the quick brown fox jumps over the lazy dog! ", 40)));
        byte[] rnd = new byte[1500];
        for (int i = 0; i < rnd.Length; i++) rnd[i] = (byte)rng.NextInt();
        byte[] dict = Encoding.UTF8.GetBytes("the quick brown fox jumps over the lazy dog! preset dictionary bytes ");

        byte[][] payloads = [empty, one, rep, rnd];
        int[] levels = [Deflater.NO_COMPRESSION, Deflater.BEST_SPEED, 6, Deflater.BEST_COMPRESSION, Deflater.DEFAULT_COMPRESSION];
        int[] chunks = [1, 7, 4096];

        foreach (bool noWrap in new[] { false, true })
        {
            foreach (int level in levels)
            {
                foreach (byte[] payload in payloads)
                {
                    byte[] comp = DeflateAll(payload, level, noWrap, null);
                    foreach (int chunk in chunks)
                    {
                        try
                        {
                            byte[] got = InflateAll(comp, noWrap, null, noWrap, chunk, @out);
                            @out.Mix(payload.AsSpan().SequenceEqual(got));
                        }
                        catch (Exception e)
                        {
                            @out.Mix(CheckOut.TagException(e));
                        }
                        @out.Count();
                    }
                }
            }
            byte[] compD = DeflateAll(rep, 6, noWrap, dict);
            try
            {
                byte[] gotD = InflateAll(compD, noWrap, dict, noWrap, 17, @out);
                @out.Mix(rep.AsSpan().SequenceEqual(gotD));
            }
            catch (Exception e)
            {
                @out.Mix(CheckOut.TagException(e));
            }
            @out.Count();
        }
        @out.DigestLine("zip.roundtrip");

        byte[] zlibDict = DeflateAll(rep, 6, false, dict);
        @out.Line("inf.zlibWrongDict", @out.Catch(() =>
        {
            var inf = new Inflater(false);
            try
            {
                inf.SetInput(zlibDict);
                byte[] tmp = new byte[64];
                inf.Inflate(tmp);
                inf.SetDictionary([1, 2, 3, 4]);
            }
            finally
            {
                inf.End();
            }
        }));
        @out.Line("inf.zlibUnneededDict", @out.Catch(() =>
        {
            var inf = new Inflater(false);
            try
            {
                inf.SetDictionary([1, 2, 3]);
            }
            finally
            {
                inf.End();
            }
        }));

        var rd = new Deflater(6, true);
        var ri = new Inflater(true);
        for (int iter = 0; iter < 5; iter++)
        {
            rd.Reset();
            rd.SetDictionary(dict);
            rd.SetInput(rep, iter * 10, 120);
            rd.Finish();
            byte[] cbuf = new byte[512];
            int clen = rd.Deflate(cbuf);
            cbuf[clen] = 0;
            ri.Reset();
            ri.SetDictionary(dict);
            ri.SetInput(cbuf, 0, clen + 1);
            byte[] obuf = new byte[256];
            try
            {
                int olen = ri.Inflate(obuf, 0, obuf.Length);
                @out.Mix(olen);
                @out.Mix(ri.Finished());
                @out.Mix(rep.AsSpan(iter * 10, 120).SequenceEqual(obuf.AsSpan(0, olen)));
            }
            catch (Exception e)
            {
                @out.Mix(CheckOut.TagException(e));
            }
            @out.Count();
        }
        rd.End();
        ri.End();
        @out.DigestLine("zip.resetDict");

        var dd = new Deflater();
        @out.Line("def.setDictNull", @out.Catch(() => dd.SetDictionary(null!, 0, 0)));
        @out.Line("def.setDictOob", @out.Catch(() => dd.SetDictionary(new byte[4], 3, 2)));
        dd.End();
        dd.End();
        @out.Line("def.doubleEnd", "OK");
        @out.Line("def.afterEnd", @out.Catch(() => dd.Deflate(new byte[8])));

        var ii = new Inflater();
        @out.Line("inf.setDictNull", @out.Catch(() => ii.SetDictionary(null!, 0, 0)));
        @out.Line("inf.setDictOob", @out.Catch(() => ii.SetDictionary(new byte[4], 3, 2)));
        ii.End();
        ii.End();
        @out.Line("inf.doubleEnd", "OK");
        @out.Line("inf.afterEnd", @out.Catch(() => ii.Inflate(new byte[8])));
        @out.Count(2);

        byte[][] badZlib =
        [
            [0x78, 0x01, 0x00, 0x00],
            [0x08, 0x00, 0x00, 0x00],
            [0x78, 0x9c, 0x03, 0x00, 0x00, 0x00, 0x00, 0x05],
        ];
        for (int i = 0; i < badZlib.Length; i++)
        {
            byte[] bad = badZlib[i];
            @out.Line("inf.badZlib" + i, @out.Catch(() =>
            {
                var inf = new Inflater(false);
                try
                {
                    inf.SetInput(bad);
                    inf.Inflate(new byte[64]);
                }
                finally
                {
                    inf.End();
                }
            }));
        }
        byte[][] badRaw =
        [
            [0x01, 0x02, 0x00, 0x00, 0x00, 0x00],
            [0x07, 0x00],
            [0x05, 0x00],
            [0x03, 0x00],
            [0x0b, 0x00, 0x00, 0x00],
        ];
        for (int i = 0; i < badRaw.Length; i++)
        {
            if (i == 3) continue;
            byte[] bad = badRaw[i];
            @out.Line("inf.badRaw" + i, @out.Catch(() =>
            {
                var inf = new Inflater(true);
                try
                {
                    inf.SetInput(bad);
                    inf.Inflate(new byte[64]);
                }
                finally
                {
                    inf.End();
                }
            }));
        }

        @out.Line("def.fdictBit", zlibDict.Length > 1 && (zlibDict[1] & 0x20) != 0);
        @out.Count();

        string[][] vecs =
        [
            ["zlib.empty", "false", "eJwDAAAAAAE=", "0"],
            ["raw.empty", "true", "AwA=", "0"],
            ["zlib.one", "false", "eJzTAgAAKwAr", "1"],
            ["raw.one", "true", "0wIA", "1"],
            ["zlib.rep", "false", "eJwryUhVKCzNTM5WSCrKL89TSMuvUMgqzS0oVsgvSy1SKAFK5yRWVSqk5KcrgnmjikcVjyoeVTyqeFTxMFIMAJKziS8=", "2"],
            ["raw.rep", "true", "K8lIVSgszUzOVkgqyi/PU0jLr1DIKs0tKFbIL0stUigBSuckVlUqpOSnK4J5o4pHFY8qHlU8qnhU8TBSDAA=", "2"],
            ["zlib.dict", "false", "eLt+kRmLKyHFkFHFo4pHFY8qHlU8qniYKQYAkrOJLw==", "3"],
            ["raw.dict", "true", "KyHFkFHFo4pHFY8qHlU8qniYKQYA", "3"],
        ];
        foreach (string[] v in vecs)
        {
            bool nw = bool.Parse(v[1]);
            byte[] comp = Convert.FromBase64String(v[2]);
            int kind = int.Parse(v[3], CultureInfo.InvariantCulture);
            byte[] expected = kind == 0 ? empty : kind == 1 ? one : rep;
            byte[]? d = kind == 3 ? dict : null;
            try
            {
                byte[] got = InflateAll(comp, nw, d, nw, 13, @out);
                @out.Line("vec." + v[0], expected.AsSpan().SequenceEqual(got));
            }
            catch (Exception e)
            {
                @out.Line("vec." + v[0], CheckOut.TagException(e));
            }
            @out.Count();
        }
        byte[] badDyn = [0x05, 0xFF, 0xFF, 0x00, 0x00];
        @out.Line("inf.badDyn", @out.Catch(() =>
        {
            var inf = new Inflater(true);
            try
            {
                inf.SetInput(badDyn);
                inf.Inflate(new byte[64]);
            }
            finally
            {
                inf.End();
            }
        }));

        @out.EndSection("DeflaterInflater");
    }

    private sealed class RecordingVisitor : FileVisitor<FileSystemInfo>
    {
        public readonly List<string> Log = [];
        public override FileVisitResult PreVisitDirectory(FileSystemInfo dir, BasicFileAttributes attrs)
        {
            Log.Add("pre:" + dir.GetFileName());
            return FileVisitResult.CONTINUE;
        }
        public override FileVisitResult VisitFile(FileSystemInfo file, BasicFileAttributes attrs)
        {
            Log.Add("file:" + file.GetFileName());
            return FileVisitResult.CONTINUE;
        }
        public override FileVisitResult VisitFileFailed(FileSystemInfo file, IOException exc)
        {
            Log.Add("fail:" + file.GetFileName());
            return FileVisitResult.CONTINUE;
        }
        public override FileVisitResult PostVisitDirectory(FileSystemInfo dir, IOException impossible)
        {
            Log.Add("post:" + dir.GetFileName());
            return FileVisitResult.CONTINUE;
        }
    }

    private static void DeleteTree(FileSystemInfo? root)
    {
        if (root == null || !Files.Exists(root)) return;
        try
        {
            Directory.Delete(root.FullName, true);
        }
        catch (IOException)
        {
        }
    }

    private static void CheckFilesFsUtils(CheckOut @out)
    {
        @out.Section("FilesFSUtils");
        FileSystemInfo? root = null;
        try
        {
            root = Files.CreateTempDirectory("sc-g3-files-").ToRealPath();
            FileSystemInfo fileA = root.Resolve("a.txt");
            FileSystemInfo dirSub = root.Resolve("sub");
            FileSystemInfo missing = root.Resolve("missing");

            FileSystemInfo fsRoot = new DirectoryInfo(Path.GetPathRoot(root.FullName)!);
            @out.Line("path.rootFileName", fsRoot.GetFileName()?.ToString() ?? "null");
            @out.Line("path.rootParent", fsRoot.GetParent()?.ToString() ?? "null");
            @out.Line("path.resolveEmpty", root.Resolve("").FullName == root.FullName);
            @out.Line("path.resolveAbs", root.Resolve(dirSub).FullName == dirSub.FullName);
            @out.Line("path.relSiblingStr", root.Relativize(fileA.ResolveSibling("b.txt")).ToString().Replace('\\', '/'));
            @out.Line("path.relSiblingPath", root.Relativize(fileA.ResolveSibling(new DirectoryInfo("c.txt"))).ToString().Replace('\\', '/'));
            @out.Line("path.relSiblingAbs", fileA.ResolveSibling(dirSub).FullName == dirSub.FullName);
            @out.Line("path.relSiblingRoot", fsRoot.ResolveSibling("x").ToString().Replace('\\', '/'));
            @out.Line("path.isAbsFull", root.IsAbsolute());
            @out.Line("path.isAbsRel", new DirectoryInfo("rel/x").IsAbsolute());
            @out.Line("path.norm", root.Relativize(root.Resolve("x").Resolve("..").Resolve("y").Normalize()).ToString().Replace('\\', '/'));
            @out.Line("path.normHash", root.Relativize(root.Resolve("a#b").Resolve("..").Resolve("c").Normalize()).ToString().Replace('\\', '/'));
            @out.Line("path.relChild", root.Relativize(root.Resolve("p").Resolve("q")).ToString().Replace('\\', '/'));
            @out.Line("path.relSibling", dirSub.Relativize(fileA).ToString().Replace('\\', '/'));
            // Documented in docs/java-to-csharp.md: Relativize(self) returns "." because DirectoryInfo forbids ""
            @out.Count(14);

            string[] names = ["plain", "with space", "hash#1", "pct%20x"];
            foreach (string nm in names)
            {
                FileSystemInfo p = root.Resolve(nm);
                Uri u = p.ToUri();
                FileSystemInfo rt = FileSystems.GetDefault().Provider().GetPath(u);
                @out.Line("uri." + nm, string.Equals(rt.FullName, p.FullName, StringComparison.Ordinal));
                @out.Count();
            }

            Files.CreateDirectory(dirSub);
            @out.Line("mkdir.exists", Files.IsDirectory(dirSub));
            @out.Line("mkdir.dupDir", @out.Catch(() => Files.CreateDirectory(dirSub)));
            @out.Line("mkdir.missingParent", @out.Catch(() => Files.CreateDirectory(missing.Resolve("child"))));
            Files.CreateFile(fileA);
            @out.Line("mkdir.dupFile", @out.Catch(() => Files.CreateDirectory(fileA)));
            @out.Line("mkdirs.onFile", @out.Catch(() => Files.CreateDirectories(fileA)));
            Files.CreateDirectories(dirSub);
            @out.Line("mkdirs.onDir", "OK");
            @out.Line("createTempDir.missing", @out.Catch(() => Files.CreateTempDirectory(new DirectoryInfo(missing.FullName), "p")));
            FileSystemInfo tf = Files.CreateTempFile(dirSub, null, null);
            @out.Line("createTempFile.nullAffix", tf.GetFileName().ToString().EndsWith(".tmp", StringComparison.Ordinal));
            Files.Delete(tf);
            @out.Count(3);

            byte[] utf8Sample = Encoding.UTF8.GetBytes("hello äöü\nline2\n");
            using (var w = Files.NewBufferedWriter(fileA, Encoding.UTF8))
            {
                w.Write("hello äöü\nline2\n");
            }
            byte[] diskBytes = Files.ReadAllBytes(fileA);
            @out.Line("writer.noBom", utf8Sample.AsSpan().SequenceEqual(diskBytes));
            @out.Line("readString", Files.ReadString(new DirectoryInfo(fileA.FullName)).Replace("\n", "|"));
            @out.Line("readAllLines", string.Join("|", Files.ReadAllLines(fileA)));
            @out.Line("size", Files.Size(fileA));
            @out.Line("isRegular", Files.IsRegularFile(fileA));
            @out.Line("isDirOnFile", Files.IsDirectory(fileA));
            @out.Line("isReadable", Files.IsReadable(fileA));
            @out.Line("isWritable", Files.IsWritable(fileA));
            @out.Count(8);

            // Documented in docs/java-to-csharp.md:49: NewBufferedReader throws DecoderFallbackException (caught by Term.cs:89)

            FileSystemInfo appMissing = root.Resolve("app-missing.txt");
            @out.Line("out.appendMissing", @out.Catch(() =>
            {
                using Stream os = Files.NewOutputStream(appMissing, OpenOption.APPEND);
                os.WriteByte(1);
            }));
            @out.Line("out.readRejected", @out.Catch(() => Files.NewOutputStream(fileA, OpenOption.READ)));
            @out.Line("in.writeRejected", @out.Catch(() => Files.NewInputStream(fileA, OpenOption.WRITE)));

            FileSystemInfo doc = root.Resolve("doc.txt");
            using (Stream os = Files.NewOutputStream(doc, OpenOption.CREATE_NEW, OpenOption.DELETE_ON_CLOSE))
            {
                os.WriteByte(42);
            }
            @out.Line("out.deleteOnClose", !Files.Exists(doc));
            @out.Count();

            FileSystemInfo copyDst = root.Resolve("a-copy.txt");
            Files.Copy(fileA, copyDst);
            @out.Line("copy.eq", Files.ReadAllBytes(fileA).AsSpan().SequenceEqual(Files.ReadAllBytes(copyDst)));
            @out.Line("copy.exists", @out.Catch(() => Files.Copy(fileA, copyDst)));
            FileSystemInfo dir2 = root.Resolve("sub2");
            Files.Copy(dirSub, dir2);
            @out.Line("copy.dir", Files.IsDirectory(dir2));
            FileSystemInfo dir3 = root.Resolve("sub3");
            Files.Move(dir2, dir3);
            @out.Line("move.dir", !Files.Exists(dir2) && Files.IsDirectory(dir3));
            FileSystemInfo moveDst = root.Resolve("a-moved.txt");
            Files.Move(copyDst, moveDst);
            @out.Line("move.exists", @out.Catch(() => Files.Move(fileA, moveDst)));
            Files.Move(moveDst, copyDst, StandardCopyOption.REPLACE_EXISTING);
            @out.Line("move.replace", Files.Exists(copyDst) && !Files.Exists(moveDst));
            @out.Count(4);

            using (DirectoryStream<FileSystemInfo> ds = Files.NewDirectoryStream(dir3))
            {
                ds.GetEnumerator();
                @out.Line("ds.secondIter", @out.Catch(() => ds.GetEnumerator()));
            }
            DirectoryStream<FileSystemInfo> dsClosed = Files.NewDirectoryStream(dir3);
            dsClosed.Dispose();
            @out.Line("ds.afterClose", @out.Catch(() => dsClosed.GetEnumerator()));

            FileSystemInfo link = root.Resolve("a-link.txt");
            Files.CreateLink(link, fileA);
            @out.Line("link.sameFile", FileSystems.GetDefault().Provider().IsSameFile(fileA, link));
            // Documented in docs/java-to-csharp.md: BasicFileAttributes.FileKey() uses GetFileInformationByHandle on Windows (JDK 21 returns null)
            Files.Delete(link);
            @out.Line("link.deleted", !Files.Exists(link));
            @out.Count(2);

            var v1 = new RecordingVisitor();
            Files.WalkFileTree(dir3, v1);
            @out.Line("walk.dir", string.Join(",", v1.Log));
            var v2 = new RecordingVisitor();
            Files.WalkFileTree(missing, v2);
            @out.Line("walk.missing", string.Join(",", v2.Log));
            @out.Count(2);

            using (var ls = Files.Lines(new DirectoryInfo(fileA.FullName), Encoding.UTF8))
            {
                @out.Line("lines", string.Join("|", ls.ToList()));
            }
            @out.Count();

            @out.Line("checkAccess.missing", @out.Catch(() => FileSystems.GetDefault().Provider().CheckAccess(missing, [])));
            @out.Line("readAttrs.missing", @out.Catch(() => Files.ReadAttributes(missing, typeof(BasicFileAttributes))));
            @out.Line("delete.missing", @out.Catch(() => Files.Delete(missing)));
            try
            {
                Files.DeleteIfExists(missing);
                @out.Line("deleteIfExists.missing", "false");
            }
            catch (Exception e)
            {
                @out.Line("deleteIfExists.missing", CheckOut.TagException(e));
            }
            @out.Count();
        }
        finally
        {
            DeleteTree(root);
        }
        @out.EndSection("FilesFSUtils");
    }

    private static void CheckChannelsStreams(CheckOut @out)
    {
        @out.Section("ChannelsStreams");
        FileSystemInfo? root = null;
        try
        {
            root = Files.CreateTempDirectory("sc-g3-ch-").ToRealPath();
            FileSystemInfo f = root.Resolve("data.bin");
            byte[] payload = Encoding.ASCII.GetBytes("0123456789ABCDEF");

            using (FileChannel fc = FileChannel.Open(f, OpenOption.CREATE_NEW, OpenOption.READ, OpenOption.WRITE))
            {
                @out.Line("fc.write", fc.Write(ByteBuffer.Wrap(payload)));
                @out.Line("fc.posAfterW", fc.Position());
                @out.Line("fc.size", fc.Count());
                ByteBuffer patch = ByteBuffer.Wrap([(byte)'x', (byte)'y']);
                @out.Line("fc.writePos", fc.Write(patch, 4));
                @out.Line("fc.posUnchangedW", fc.Position());
                @out.Line("fc.writePosNeg", @out.Catch(() => fc.Write(ByteBuffer.Wrap([1]), -1)));

                ByteBuffer dst = ByteBuffer.Allocate(4);
                @out.Line("fc.readPos", fc.Read(dst, 2));
                @out.Line("fc.posUnchangedR", fc.Position());
                @out.Line("fc.readPosBytes", Encoding.ASCII.GetString(dst.Array, 0, 4));
                ByteBuffer zero = ByteBuffer.Allocate(0);
                @out.Line("fc.readZeroAtEof", fc.Read(zero, 100));
                ByteBuffer eof = ByteBuffer.Allocate(4);
                @out.Line("fc.readEof", fc.Read(eof, 100));
                @out.Line("fc.readRo", @out.Catch(() => fc.Read(ByteBuffer.Allocate(4).AsReadOnlyBuffer(), 0)));
                @out.Line("fc.readRoSeq", @out.Catch(() => fc.Read(ByteBuffer.Allocate(4).AsReadOnlyBuffer())));

                @out.Line("fc.truncNeg", @out.Catch(() => fc.Truncate(-1)));
                fc.Truncate(8);
                @out.Line("fc.sizeAfterTrunc", fc.Count());
                @out.Line("fc.posAfterTrunc", fc.Position());
                fc.Force(true);
                FileLock fl = fc.TryLock();
                @out.Line("fl.validBefore", fl.IsValid());
                string flStr = fl.ToString();
                @out.Line("fl.strValid", flStr[flStr.IndexOf('[')..]);
                fl.Release();
                @out.Line("fl.validAfterRel", fl.IsValid());
                string flRelStr = fl.ToString();
                @out.Line("fl.strInvalid", flRelStr[flRelStr.IndexOf('[')..]);
                @out.Count(2);
                FileLock fl2 = fc.TryLock();
                @out.Line("fl2.validOpen", fl2.IsValid());
                fc.Dispose();
                @out.Line("fl2.validAfterClose", fl2.IsValid());
                @out.Count(16);
            }

            using (FileChannel rfc = FileChannel.Open(f, OpenOption.READ))
            {
                @out.Line("rfc.truncRO", @out.Catch(() => rfc.Truncate(2)));
                @out.Line("rfc.readRo", @out.Catch(() => rfc.Read(ByteBuffer.Allocate(2).AsReadOnlyBuffer())));
            }

            using (SeekableByteChannel sbc = Files.NewByteChannel(f, OpenOption.READ, OpenOption.WRITE))
            {
                @out.Line("sbc.isOpen", sbc.IsOpen());
                @out.Line("sbc.size", sbc.Size());
                sbc.Position(2);
                @out.Line("sbc.readRo", @out.Catch(() => sbc.Read(ByteBuffer.Allocate(2).AsReadOnlyBuffer())));
                @out.Line("sbc.truncNeg", @out.Catch(() => sbc.Truncate(-1)));
                try
                {
                    Stream? cis = Channels.NewInputStream(sbc);
                    byte[] got = new byte[4];
                    int n = cis!.Read(got, 0, got.Length);
                    @out.Line("cis.read", n + ":" + Encoding.ASCII.GetString(got, 0, n));
                    cis.Dispose();
                    @out.Line("sbc.closedByCis", !sbc.IsOpen());
                }
                catch (Exception e)
                {
                    @out.Line("cis.read", CheckOut.TagException(e));
                    @out.Line("sbc.closedByCis", CheckOut.TagException(e));
                }
                @out.Count(4);
            }

            var wos = new MemoryStream();
            WritableByteChannel wbc = Channels.NewChannel<WritableByteChannel>(wos);
            ByteBuffer wb = ByteBuffer.Wrap([1, 2, 3, 4]);
            wbc.Write(wb);
            @out.Line("wbc.rem", wb.Remaining);
            ReadableByteChannel rbc = Channels.NewChannel<ReadableByteChannel>(new MemoryStream(wos.ToArray()));
            @out.Line("rbc.readRo", @out.Catch(() => rbc.Read(ByteBuffer.Allocate(4).AsReadOnlyBuffer())));
            ByteBuffer rdst = ByteBuffer.Allocate(4);
            @out.Line("rbc.read", rbc.Read(rdst));
            @out.Line("rbc.readEof", rbc.Read(ByteBuffer.Allocate(4)));
            @out.Count(3);

            using (AsynchronousFileChannel afc = AsynchronousFileChannel.Open(f, new HashSet<OpenOption> { OpenOption.READ, OpenOption.WRITE }, null))
            {
                @out.Line("afc.isOpen", afc.IsOpen());
                @out.Line("afc.size", afc.Count());
                @out.Line("afc.truncNeg", @out.Catch(() => afc.Truncate(-1)));
                afc.Force(true);
                afc.Dispose();
                @out.Line("afc.afterClose", afc.IsOpen());
                @out.Count(3);
            }

            var jbosTarget = new MemoryStream();
            using (var jbos = new JavaBufferedStream(jbosTarget, 4))
            {
                jbos.Write('A');
                jbos.Write(new byte[] { (byte)'B', (byte)'C', (byte)'D' }, 0, 3);
                jbos.Write(new byte[] { (byte)'E', (byte)'F', (byte)'G', (byte)'H', (byte)'I' }, 0, 5);
                jbos.Write(new byte[] { (byte)'J' }, 0, 1);
            }
            @out.Line("jbs.out", Encoding.ASCII.GetString(jbosTarget.ToArray()));
            using (var msAvail = new MemoryStream(new byte[] { 1, 2, 3, 4, 5 }))
            {
                @out.Line("avail.full", msAvail.Available());
                msAvail.ReadByte();
                msAvail.ReadByte();
                @out.Line("avail.mid", msAvail.Available());
                msAvail.ReadExactly(new byte[3]);
                @out.Line("avail.eof", msAvail.Available());
            }
            @out.Count(4);
        }
        finally
        {
            DeleteTree(root);
        }
        @out.EndSection("ChannelsStreams");
    }
}
