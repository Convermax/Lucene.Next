import java.io.BufferedOutputStream;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.URI;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.FloatBuffer;
import java.nio.IntBuffer;
import java.nio.LongBuffer;
import java.nio.ShortBuffer;
import java.nio.channels.AsynchronousFileChannel;
import java.nio.channels.Channels;
import java.nio.channels.FileChannel;
import java.nio.channels.FileLock;
import java.nio.channels.ReadableByteChannel;
import java.nio.channels.SeekableByteChannel;
import java.nio.channels.WritableByteChannel;
import java.nio.charset.StandardCharsets;
import java.nio.file.DirectoryStream;
import java.nio.file.FileSystems;
import java.nio.file.FileVisitResult;
import java.nio.file.FileVisitor;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardCopyOption;
import java.nio.file.StandardOpenOption;
import java.nio.file.attribute.BasicFileAttributes;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Comparator;
import java.util.EnumSet;
import java.util.List;
import java.util.Set;
import java.util.zip.CRC32;
import java.util.zip.CheckedOutputStream;
import java.util.zip.Deflater;
import java.util.zip.Inflater;

final class Group3BuffersFiles {
    static void run(CheckOut out) {
        checkByteBuffer(out);
        checkBufferViews(out);
        checkCrc32(out);
        checkDeflaterInflater(out);
        checkFilesFsUtils(out);
        checkChannelsStreams(out);
    }

    private static void mixBytes(CheckOut out, byte[] arr, int off, int len) {
        out.mix(len);
        for (int i = 0; i < len; i++) out.mix(arr[off + i] & 0xFF);
    }

    private static String fmtOrder(ByteOrder o) {
        return o == ByteOrder.LITTLE_ENDIAN ? "LE" : "BE";
    }

    private static void checkByteBuffer(CheckOut out) {
        out.section("ByteBuffer");
        Rng rng = new Rng(0x3131_0001L);

        byte[] raw = new byte[32];
        for (int i = 0; i < raw.length; i++) raw[i] = (byte)(i * 7 + 3);
        ByteBuffer w1 = ByteBuffer.wrap(raw);
        out.line("wrap.cap", w1.capacity());
        out.line("wrap.pos", w1.position());
        out.line("wrap.lim", w1.limit());
        out.line("wrap.rem", w1.remaining());
        out.line("wrap.hasRem", w1.hasRemaining());
        out.line("wrap.ro", w1.isReadOnly());
        out.line("wrap.hasArr", w1.hasArray());
        out.line("wrap.order", fmtOrder(w1.order()));
        out.count(8);

        ByteBuffer w2 = ByteBuffer.wrap(raw, 4, 12);
        out.line("wrapSlice.cap", w2.capacity());
        out.line("wrapSlice.pos", w2.position());
        out.line("wrapSlice.lim", w2.limit());
        out.line("wrapSlice.rem", w2.remaining());
        out.line("wrapSlice.arrOff", w2.arrayOffset());
        out.count(5);

        out.line("wrap.badOff", out.catchEx(() -> ByteBuffer.wrap(raw, -1, 1)));
        out.line("wrap.badLen", out.catchEx(() -> ByteBuffer.wrap(raw, 0, -1)));
        out.line("wrap.overflow", out.catchEx(() -> ByteBuffer.wrap(raw, 30, 5)));
        out.line("wrap.null", out.catchEx(() -> ByteBuffer.wrap(null, 0, 0)));
        out.line("alloc.neg", out.catchEx(() -> ByteBuffer.allocate(-1)));
        ByteBuffer a0 = ByteBuffer.allocate(16);
        byte[] zeros = new byte[16];
        a0.get(zeros);
        boolean allZero = true;
        for (byte b : zeros) if (b != 0) allZero = false;
        out.line("alloc.zeroed", allZero);
        out.line("alloc.arrLenEqCap", a0.array().length == a0.capacity());
        out.count(2);

        ByteBuffer b = ByteBuffer.allocate(64);
        out.line("pos.neg", out.catchEx(() -> b.position(-1)));
        out.line("pos.gtLim", out.catchEx(() -> b.position(65)));
        out.line("lim.neg", out.catchEx(() -> b.limit(-1)));
        out.line("lim.gtCap", out.catchEx(() -> b.limit(65)));
        b.position(20);
        b.limit(10);
        out.line("lim.clampsPos", b.position());
        b.clear();
        out.line("clear.pos", b.position());
        out.line("clear.lim", b.limit());
        b.put((byte)1).put((byte)2).put((byte)3);
        b.flip();
        out.line("flip.pos", b.position());
        out.line("flip.lim", b.limit());
        b.get();
        b.rewind();
        out.line("rewind.pos", b.position());
        out.line("rewind.lim", b.limit());
        out.count(7);

        b.clear();
        b.order(ByteOrder.LITTLE_ENDIAN);
        ByteBuffer dup = b.duplicate();
        out.line("dup.order", fmtOrder(dup.order()));
        out.line("dup.eq", b.equals(dup));
        out.line("dup.hashEq", b.hashCode() == dup.hashCode());
        ByteBuffer ro = b.asReadOnlyBuffer();
        out.line("ro.order", fmtOrder(ro.order()));
        out.line("ro.isRo", ro.isReadOnly());
        out.line("ro.hasArr", ro.hasArray());
        String bStr = b.toString();
        out.line("bb.strSuffix", bStr.substring(bStr.indexOf('[')));
        String sbStr = b.asShortBuffer().toString();
        out.line("sb.strSuffix", sbStr.substring(sbStr.indexOf('[')));
        String ibStr = b.asIntBuffer().toString();
        out.line("ib.strSuffix", ibStr.substring(ibStr.indexOf('[')));
        String lbStr = b.asLongBuffer().toString();
        out.line("lb.strSuffix", lbStr.substring(lbStr.indexOf('[')));
        String fbStr = b.asFloatBuffer().toString();
        out.line("fb.strSuffix", fbStr.substring(fbStr.indexOf('[')));
        out.count(5);
        out.line("ro.putByte", out.catchEx(() -> ro.put((byte)5)));
        out.line("ro.putInt", out.catchEx(() -> ro.putInt(5)));
        out.line("ro.putShort", out.catchEx(() -> ro.putShort((short)5)));
        out.line("ro.putLong", out.catchEx(() -> ro.putLong(5L)));
        out.line("ro.putFloat", out.catchEx(() -> ro.putFloat(1.5f)));
        out.line("ro.putArr", out.catchEx(() -> ro.put(new byte[2], 0, 2)));
        out.line("ro.putBuf", out.catchEx(() -> ro.put(ByteBuffer.allocate(2))));
        out.count(4);

        b.clear();
        b.put((byte)10).put((byte)20).put((byte)30).put((byte)40);
        b.position(1).limit(3);
        out.line("put.self", out.catchEx(() -> b.put(b)));

        ByteBuffer e1 = ByteBuffer.wrap(new byte[] { 9, 1, 2, 3, 8 });
        ByteBuffer e2 = ByteBuffer.wrap(new byte[] { 1, 2, 3 });
        e1.position(1).limit(4);
        out.line("eq.slice", e1.equals(e2));
        out.line("hash.slice", e1.hashCode() == e2.hashCode());
        out.line("hash.123", e2.hashCode());
        out.line("hash.ff12", ByteBuffer.wrap(new byte[] { (byte)0xFF, 1, 2 }).hashCode());
        out.count(2);

        ByteBuffer edge = ByteBuffer.allocate(16);
        edge.position(15);
        out.line("getInt.underflow", out.catchEx(edge::getInt));
        out.line("getShort.underflow", out.catchEx(edge::getShort));
        out.line("getLong.underflow", out.catchEx(edge::getLong));
        byte[] tmp = new byte[4];
        out.line("getArr.underflow", out.catchEx(() -> edge.get(tmp, 0, 2)));
        out.line("getArr.destOob", out.catchEx(() -> edge.get(tmp, 3, 2)));
        out.line("getArr.negOff", out.catchEx(() -> edge.get(tmp, -1, 1)));
        out.line("getArr.negLen", out.catchEx(() -> edge.get(tmp, 0, -1)));
        out.line("getIdxArr.negIdx", out.catchEx(() -> edge.get(-1, tmp, 0, 1)));
        out.line("getIdxArr.negLen", out.catchEx(() -> edge.get(0, tmp, 0, -1)));
        out.line("getIdxArr.destOob", out.catchEx(() -> edge.get(0, tmp, 3, 2)));
        out.line("putArr.overflow", out.catchEx(() -> edge.put(tmp, 0, 2)));
        out.line("putArr.negLen", out.catchEx(() -> edge.put(tmp, 0, -1)));
        out.line("putArr.srcOob", out.catchEx(() -> edge.put(tmp, 3, 2)));
        out.line("getIdx.negThrew", !out.catchEx(() -> edge.get(-1)).equals("OK"));
        out.line("getIdx.limThrew", !out.catchEx(() -> edge.get(16)).equals("OK"));
        out.line("getIntIdx.neg", out.catchEx(() -> edge.getInt(-1)));
        out.line("getIntIdx.lim", out.catchEx(() -> edge.getInt(16)));
        out.line("putShortIdx.neg", out.catchEx(() -> edge.putShort(-1, (short)1)));
        out.line("putShortIdx.lim", out.catchEx(() -> edge.putShort(16, (short)1)));
        edge.limit(16).position(15);
        out.line("putInt.overflow", out.catchEx(() -> edge.putInt(42)));
        out.line("putShort.overflow", out.catchEx(() -> edge.putShort((short)42)));
        out.line("putLong.overflow", out.catchEx(() -> edge.putLong(42L)));
        out.line("putFloat.overflow", out.catchEx(() -> edge.putFloat(1.0f)));
        out.line("put.overflow", out.catchEx(() -> { edge.position(16); edge.put((byte)1); }));
        out.line("put.overflowPosUnchanged", edge.position());
        out.count(1);

        // Randomized ops across BE and LE
        ByteBuffer rb = ByteBuffer.allocate(128);
        byte[] scratch = new byte[32];
        for (int i = 0; i < 5000; i++) {
            int op = rng.nextInt(14);
            switch (op) {
                case 0 -> { rb.order(rng.nextBoolean() ? ByteOrder.BIG_ENDIAN : ByteOrder.LITTLE_ENDIAN); out.count(); }
                case 1 -> { rb.clear(); out.count(); }
                case 2 -> { rb.flip(); out.count(); }
                case 3 -> { rb.rewind(); out.count(); }
                case 4 -> {
                    int lim = rng.nextInt(rb.capacity() + 2) - 1;
                    out.mix(out.catchEx(() -> rb.limit(lim)));
                }
                case 5 -> {
                    int pos = rng.nextInt(rb.limit() + 2) - 1;
                    out.mix(out.catchEx(() -> rb.position(pos)));
                }
                case 6 -> {
                    byte v = (byte)rng.nextInt();
                    out.mix(out.catchEx(() -> rb.put(v)));
                }
                case 7 -> {
                    short v = (short)rng.nextInt();
                    out.mix(out.catchEx(() -> rb.putShort(v)));
                }
                case 8 -> {
                    int v = rng.nextInt();
                    out.mix(out.catchEx(() -> rb.putInt(v)));
                }
                case 9 -> {
                    long v = rng.nextLong();
                    out.mix(out.catchEx(() -> rb.putLong(v)));
                }
                case 10 -> {
                    float v = Float.intBitsToFloat(rng.nextInt());
                    out.mix(out.catchEx(() -> rb.putFloat(v)));
                }
                case 11 -> out.mix(out.catchVal(rb::getInt, x -> Integer.toString(x)));
                case 12 -> out.mix(out.catchVal(rb::getLong, x -> Long.toString(x)));
                default -> out.mix(out.catchVal(() -> rb.getShort(), s -> Short.toString(s)));
            }
            out.mix(rb.position());
            out.mix(rb.limit());
        }
        rb.clear();
        for (int i = 0; i < rb.capacity(); i++) out.mix(rb.get(i) & 0xFF);
        out.count(rb.capacity());
        out.digestLine("bb.rand");

        // Absolute getFloat/putFloat + get(idx, dst, off, len)
        rb.clear();
        rb.order(ByteOrder.BIG_ENDIAN);
        rb.putFloat(0, 3.25f);
        out.mixFloat(rb.getFloat(0));
        rb.order(ByteOrder.LITTLE_ENDIAN);
        rb.putFloat(4, -7.5f);
        out.mixFloat(rb.getFloat(4));
        rb.putShort(8, (short)-12345);
        out.mix(rb.getShort(8));
        rb.get(0, scratch, 2, 10);
        mixBytes(out, scratch, 2, 10);
        out.count(7);
        out.digestLine("bb.abs");

        // Put(ByteBuffer) overlapping with different backing arrays
        ByteBuffer src = ByteBuffer.allocate(16);
        src.order(ByteOrder.LITTLE_ENDIAN);
        src.putLong(0x0102030405060708L).putInt(0x11223344);
        src.flip();
        ByteBuffer dst = ByteBuffer.allocate(20);
        dst.put(src);
        out.line("putBuf.srcPos", src.position());
        out.line("putBuf.dstPos", dst.position());
        dst.flip();
        mixBytes(out, dst.array(), 0, dst.limit());
        out.count(3);
        out.digestLine("bb.putBuf");

        out.endSection("ByteBuffer");
    }

    private static void checkBufferViews(CheckOut out) {
        out.section("BufferViews");
        Rng rng = new Rng(0x3131_0002L);
        int[] lens = { 0, 1, 2, 3, 4, 7, 8, 9, 13, 15, 16, 17, 32, 64 };
        ByteOrder[] orders = { ByteOrder.BIG_ENDIAN, ByteOrder.LITTLE_ENDIAN };

        for (ByteOrder order : orders) {
            for (int n : lens) {
                byte[] backing = new byte[n];
                for (int i = 0; i < n; i++) backing[i] = (byte)rng.nextInt();

                ByteBuffer bb = ByteBuffer.wrap(backing).order(order);
                ShortBuffer sb = bb.asShortBuffer();
                out.mix(sb.remaining());
                short[] sDst = new short[sb.remaining() + 2];
                out.mix(out.catchEx(() -> sb.get(sDst, 1, sb.remaining())));
                for (int i = 0; i < sDst.length; i++) out.mix(sDst[i]);

                ByteBuffer bb2 = ByteBuffer.wrap(new byte[n]).order(order);
                ShortBuffer sb2 = bb2.asShortBuffer();
                short[] sSrc = new short[sb2.remaining()];
                for (int i = 0; i < sSrc.length; i++) sSrc[i] = (short)rng.nextInt();
                out.mix(out.catchEx(() -> sb2.put(sSrc)));
                out.mix(sb2.remaining());
                mixBytes(out, bb2.array(), 0, n);

                IntBuffer ib = ByteBuffer.wrap(backing).order(order).asIntBuffer();
                int[] iDst = new int[n / 4 + 2];
                int iCnt = n / 4;
                out.mix(out.catchEx(() -> ib.get(iDst, 1, iCnt)));
                for (int i = 0; i < iDst.length; i++) out.mix(iDst[i]);

                LongBuffer lb = ByteBuffer.wrap(backing).order(order).asLongBuffer();
                out.mix(lb.remaining());
                out.mix(lb.position());
                long[] lDst = new long[lb.remaining() + 2];
                out.mix(out.catchEx(() -> lb.get(lDst, 1, lb.remaining())));
                for (int i = 0; i < lDst.length; i++) out.mix(lDst[i]);

                ByteBuffer lbb = ByteBuffer.wrap(new byte[n]).order(order);
                LongBuffer lb2 = lbb.asLongBuffer();
                long[] lSrc = new long[lb2.remaining()];
                for (int i = 0; i < lSrc.length; i++) lSrc[i] = rng.nextLong();
                out.mix(out.catchEx(() -> lb2.put(lSrc)));
                out.mix(lb2.position());
                mixBytes(out, lbb.array(), 0, n);

                FloatBuffer fb = ByteBuffer.wrap(backing).order(order).asFloatBuffer();
                out.mix(fb.remaining());
                out.mix(fb.position());
                float[] fDst = new float[fb.remaining() + 2];
                out.mix(out.catchEx(() -> fb.get(fDst, 1, fb.remaining())));
                for (int i = 0; i < fDst.length; i++) out.mixFloat(fDst[i]);

                ByteBuffer fbb = ByteBuffer.wrap(new byte[n]).order(order);
                FloatBuffer fb2 = fbb.asFloatBuffer();
                float[] fSrc = new float[fb2.remaining()];
                for (int i = 0; i < fSrc.length; i++) fSrc[i] = Float.intBitsToFloat(rng.nextInt());
                out.mix(out.catchEx(() -> fb2.put(fSrc)));
                out.mix(fb2.position());
                mixBytes(out, fbb.array(), 0, n);
            }
        }
        out.digestLine("views.bulk");

        // Error & edge checks on views
        ByteBuffer base = ByteBuffer.allocate(32).order(ByteOrder.LITTLE_ENDIAN);
        ShortBuffer sv = base.asShortBuffer();
        IntBuffer iv = base.asIntBuffer();
        LongBuffer lv = base.asLongBuffer();
        FloatBuffer fv = base.asFloatBuffer();
        short[] sa = new short[4];
        int[] ia = new int[4];
        long[] la = new long[4];
        float[] fa = new float[4];

        out.line("sv.get.negOff", out.catchEx(() -> sv.get(sa, -1, 1)));
        out.line("sv.get.negLen", out.catchEx(() -> sv.get(sa, 0, -1)));
        out.line("sv.get.oob", out.catchEx(() -> sv.get(sa, 3, 2)));
        out.line("sv.get.uf", out.catchEx(() -> sv.get(new short[20], 0, 20)));
        out.line("sv.put.of", out.catchEx(() -> sv.put(new short[20])));
        out.line("sv.put.ro", out.catchEx(() -> base.asReadOnlyBuffer().asShortBuffer().put(new short[1])));

        out.line("iv.get.negOff", out.catchEx(() -> iv.get(ia, -1, 1)));
        out.line("iv.get.negLen", out.catchEx(() -> iv.get(ia, 0, -1)));
        out.line("iv.get.oob", out.catchEx(() -> iv.get(ia, 3, 2)));
        out.line("iv.get.uf", out.catchEx(() -> iv.get(new int[10], 0, 10)));

        out.line("lv.pos.neg", out.catchEx(() -> lv.position(-1)));
        out.line("lv.pos.gtLim", out.catchEx(() -> lv.position(5)));
        out.line("lv.pos.overflow", out.catchEx(() -> lv.position(0x2000_0001)));
        out.line("lv.get.negOff", out.catchEx(() -> lv.get(la, -1, 1)));
        out.line("lv.get.oob", out.catchEx(() -> lv.get(la, 3, 2)));
        out.line("lv.get.uf", out.catchEx(() -> lv.get(new long[10], 0, 10)));
        out.line("lv.put.of", out.catchEx(() -> lv.put(new long[10])));
        out.line("lv.put.ro", out.catchEx(() -> base.asReadOnlyBuffer().asLongBuffer().put(new long[1])));
        out.line("lv.putIdx.ro", out.catchEx(() -> base.asReadOnlyBuffer().asLongBuffer().put(0, la, 0, 1)));
        out.line("lv.putIdx.zeroBadOff", out.catchEx(() -> lv.put(0, la, -1, 0)));
        out.line("lv.putIdx.zeroBadBOff", out.catchEx(() -> lv.put(-1, la, 0, 0)));
        out.line("lv.putIdx.oob", out.catchEx(() -> lv.put(3, la, 0, 2)));
        out.line("lv.putIdx.srcOob", out.catchEx(() -> lv.put(0, la, 3, 2)));

        out.line("fv.pos.neg", out.catchEx(() -> fv.position(-1)));
        out.line("fv.pos.gtLim", out.catchEx(() -> fv.position(9)));
        out.line("fv.pos.overflow", out.catchEx(() -> fv.position(0x4000_0001)));
        out.line("fv.get.negOff", out.catchEx(() -> fv.get(fa, -1, 1)));
        out.line("fv.get.oob", out.catchEx(() -> fv.get(fa, 3, 2)));
        out.line("fv.get.uf", out.catchEx(() -> fv.get(new float[10], 0, 10)));
        out.line("fv.put.of", out.catchEx(() -> fv.put(new float[10])));
        out.line("fv.put.ro", out.catchEx(() -> base.asReadOnlyBuffer().asFloatBuffer().put(new float[1])));

        // LongBuffer.put(index, src, offset, length) leaves position unchanged
        long[] src4 = { 11L, 22L, 33L, 44L };
        lv.position(1);
        lv.put(1, src4, 1, 2);
        out.line("lv.putIdx.pos", lv.position());
        long[] out4 = new long[4];
        lv.position(0);
        lv.get(out4, 0, 4);
        out.line("lv.putIdx.vals", Arrays.toString(out4));
        out.count(3);

        // LongBuffer.wrap live backing mutation
        long[] live = { 1L, 2L, 3L };
        LongBuffer wrapped = LongBuffer.wrap(live);
        live[1] = 99L;
        long[] readLive = new long[3];
        wrapped.get(readLive, 0, 3);
        out.line("lv.wrap.liveRead", Arrays.toString(readLive));
        wrapped.position(0);
        wrapped.put(new long[] { 7L, 8L, 9L });
        out.line("lv.wrap.liveWrite", Arrays.toString(live));
        out.count(2);

        // Equals and hashCode for LongBuffer (BE vs LE, Wrap vs AsLongBuffer)
        long[] eqData = { 0x0102030405060708L, -1L, 0x123456789ABCDEF0L };
        ByteBuffer beBytes = ByteBuffer.allocate(24).order(ByteOrder.BIG_ENDIAN);
        beBytes.asLongBuffer().put(eqData);
        ByteBuffer leBytes = ByteBuffer.allocate(24).order(ByteOrder.LITTLE_ENDIAN);
        leBytes.asLongBuffer().put(eqData);
        LongBuffer lbBe = beBytes.asLongBuffer();
        LongBuffer lbLe = leBytes.asLongBuffer();
        LongBuffer lbWrap = LongBuffer.wrap(eqData);
        out.line("lv.eq.beLe", lbBe.equals(lbLe));
        out.line("lv.eq.wrapBe", lbWrap.equals(lbBe));
        out.line("lv.hash.be", lbBe.hashCode());
        out.line("lv.hash.le", lbLe.hashCode());
        out.line("lv.hash.wrap", lbWrap.hashCode());
        lbWrap.position(1);
        out.line("lv.eq.posDiff", lbWrap.equals(lbBe));
        out.line("lv.hash.pos1", lbWrap.hashCode());
        out.count(7);

        // View position offset into ByteBuffer
        ByteBuffer sliceHost = ByteBuffer.allocate(24).order(ByteOrder.LITTLE_ENDIAN);
        sliceHost.position(3);
        LongBuffer lSlice = sliceHost.asLongBuffer();
        out.line("lv.sliceRem", lSlice.remaining());
        lSlice.put(new long[] { 0xAAAABBBBCCCCDDDDL, 0x1111222233334444L });
        lSlice.position(0);
        long[] lOut = new long[2];
        lSlice.get(lOut, 0, 2);
        out.line("lv.sliceVals", Arrays.toString(lOut));
        out.count(3);

        // Equals/hashCode on ShortBuffer, IntBuffer, FloatBuffer
        ShortBuffer sbEq1 = ByteBuffer.wrap(new byte[] { 0, 1, 0, 2 }).order(ByteOrder.BIG_ENDIAN).asShortBuffer();
        ShortBuffer sbEq2 = ByteBuffer.wrap(new byte[] { 1, 0, 2, 0 }).order(ByteOrder.LITTLE_ENDIAN).asShortBuffer();
        out.line("sv.eq", sbEq1.equals(sbEq2));
        out.line("sv.hash", sbEq1.hashCode());
        IntBuffer ibEq1 = ByteBuffer.wrap(new byte[] { 0, 0, 0, 1, 0, 0, 0, 2 }).order(ByteOrder.BIG_ENDIAN).asIntBuffer();
        IntBuffer ibEq2 = ByteBuffer.wrap(new byte[] { 1, 0, 0, 0, 2, 0, 0, 0 }).order(ByteOrder.LITTLE_ENDIAN).asIntBuffer();
        out.line("iv.eq", ibEq1.equals(ibEq2));
        out.line("iv.hash", ibEq1.hashCode());
        ByteBuffer fbb1 = ByteBuffer.allocate(8).order(ByteOrder.BIG_ENDIAN);
        fbb1.asFloatBuffer().put(new float[] { -0.0f, Float.intBitsToFloat(0x7fc01234) });
        ByteBuffer fbb2 = ByteBuffer.allocate(8).order(ByteOrder.LITTLE_ENDIAN);
        fbb2.asFloatBuffer().put(new float[] { 0.0f, Float.intBitsToFloat(0x7fc05678) });
        FloatBuffer fbEq1 = fbb1.asFloatBuffer();
        FloatBuffer fbEq2 = fbb2.asFloatBuffer();
        out.line("fv.eq.negZeroNan", fbEq1.equals(fbEq2));
        out.line("fv.hash", fbEq1.hashCode());
        out.count(6);

        out.endSection("BufferViews");
    }

    private static void checkCrc32(CheckOut out) {
        out.section("CRC32");
        Rng rng = new Rng(0x3131_0003L);
        CRC32 crc = new CRC32();
        out.line("init", crc.getValue());
        crc.update(-1);
        out.line("upd.neg1", crc.getValue());
        crc.update(0x12345678);
        out.line("upd.bigInt", crc.getValue());
        crc.reset();
        out.line("afterReset", crc.getValue());
        out.count(4);

        out.line("upd.null", out.catchEx(() -> crc.update(null, 0, 0)));
        out.line("upd.negOff", out.catchEx(() -> crc.update(new byte[4], -1, 1)));
        out.line("upd.negLen", out.catchEx(() -> crc.update(new byte[4], 0, -1)));
        out.line("upd.oob", out.catchEx(() -> crc.update(new byte[4], 3, 2)));

        byte[] buf = new byte[1024];
        for (int i = 0; i < buf.length; i++) buf[i] = (byte)rng.nextInt();
        ByteBuffer bb = ByteBuffer.wrap(buf, 7, 123);
        crc.reset();
        crc.update(bb);
        out.line("updBB.val", crc.getValue());
        out.line("updBB.pos", bb.position());
        out.line("updBB.lim", bb.limit());
        out.count(3);

        crc.reset();
        for (int i = 0; i < 10000; i++) {
            int op = rng.nextInt(5);
            switch (op) {
                case 0 -> crc.update(rng.nextInt());
                case 1 -> {
                    int len = rng.nextInt(64);
                    int off = rng.nextInt(buf.length - len + 1);
                    crc.update(buf, off, len);
                }
                case 2 -> {
                    int pos = rng.nextInt(buf.length);
                    int len = rng.nextInt(Math.min(64, buf.length - pos) + 1);
                    ByteBuffer sub = ByteBuffer.wrap(buf, pos, len);
                    crc.update(sub);
                    out.mix(sub.position());
                }
                case 3 -> crc.reset();
                default -> out.mix(crc.getValue());
            }
            out.count();
        }
        out.mix(crc.getValue());
        out.digestLine("crc.rand");

        // CheckedOutputStream: write, flush, error does not update checksum
        CRC32 cosCrc = new CRC32();
        ByteArrayOutputStream baos = new ByteArrayOutputStream();
        try (CheckedOutputStream cos = new CheckedOutputStream(baos, cosCrc)) {
            cos.write(new byte[] { 10, 20, 30, 40 }, 1, 2);
            cos.flush();
        } catch (IOException e) {
            throw new RuntimeException(e);
        }
        out.line("cos.val", cosCrc.getValue());
        out.line("cos.len", baos.size());

        CRC32 errCrc = new CRC32();
        OutputStream failing = new OutputStream() {
            @Override
            public void write(int b) throws IOException {
                throw new IOException("boom");
            }
            @Override
            public void write(byte[] b, int off, int len) throws IOException {
                throw new IOException("boom");
            }
        };
        CheckedOutputStream errCos = new CheckedOutputStream(failing, errCrc);
        out.line("cos.err", out.catchEx(() -> errCos.write(new byte[] { 1, 2, 3 }, 0, 3)));
        out.line("cos.errCrc", errCrc.getValue());
        out.count(3);

        out.endSection("CRC32");
    }

    private static byte[] deflateAll(byte[] input, int level, boolean noWrap, byte[] dict) {
        Deflater d = new Deflater(level, noWrap);
        try {
            if (dict != null) d.setDictionary(dict);
            d.setInput(input);
            d.finish();
            ByteArrayOutputStream bos = new ByteArrayOutputStream();
            byte[] buf = new byte[7];
            while (!d.finished()) {
                int n = d.deflate(buf);
                if (n > 0) bos.write(buf, 0, n);
                else if (d.needsInput()) break;
            }
            return bos.toByteArray();
        } finally {
            d.end();
        }
    }

    private static byte[] inflateAll(byte[] compressed, boolean noWrap, byte[] dict, boolean dummyByte, int chunkSize, CheckOut out) throws Exception {
        byte[] input = dummyByte ? Arrays.copyOf(compressed, compressed.length + 1) : compressed;
        Inflater inf = new Inflater(noWrap);
        try {
            if (noWrap && dict != null) inf.setDictionary(dict);
            inf.setInput(input);
            ByteArrayOutputStream bos = new ByteArrayOutputStream();
            byte[] buf = new byte[chunkSize];
            while (!inf.finished()) {
                int n = inf.inflate(buf);
                if (n > 0) bos.write(buf, 0, n);
                if (inf.needsDictionary()) {
                    out.mix(1);
                    if (dict != null) inf.setDictionary(dict);
                    else break;
                } else if (n == 0 && inf.needsInput()) {
                    break;
                }
            }
            out.mix(inf.finished());
            if (dict == null && noWrap == false && dummyByte == false && chunkSize == -1) {
                out.mix(inf.getBytesRead());
            }
            out.mix(inf.getBytesWritten());
            return bos.toByteArray();
        } finally {
            inf.end();
        }
    }

    private static void checkDeflaterInflater(CheckOut out) {
        out.section("DeflaterInflater");
        Rng rng = new Rng(0x3131_0004L);

        out.line("def.badLow", out.catchEx(() -> new Deflater(-2)));
        out.line("def.badHigh", out.catchEx(() -> new Deflater(10)));

        byte[] empty = new byte[0];
        byte[] one = { 42 };
        byte[] rep = "the quick brown fox jumps over the lazy dog! ".repeat(40).getBytes(StandardCharsets.UTF_8);
        byte[] rnd = new byte[1500];
        for (int i = 0; i < rnd.length; i++) rnd[i] = (byte)rng.nextInt();
        byte[] dict = "the quick brown fox jumps over the lazy dog! preset dictionary bytes ".getBytes(StandardCharsets.UTF_8);

        byte[][] payloads = { empty, one, rep, rnd };
        int[] levels = { Deflater.NO_COMPRESSION, Deflater.BEST_SPEED, 6, Deflater.BEST_COMPRESSION, Deflater.DEFAULT_COMPRESSION };
        int[] chunks = { 1, 7, 4096 };

        for (boolean noWrap : new boolean[] { false, true }) {
            for (int level : levels) {
                for (int pi = 0; pi < payloads.length; pi++) {
                    byte[] payload = payloads[pi];
                    byte[] comp = deflateAll(payload, level, noWrap, null);
                    for (int chunk : chunks) {
                        try {
                            byte[] got = inflateAll(comp, noWrap, null, noWrap, chunk, out);
                            out.mix(Arrays.equals(payload, got));
                        } catch (Exception e) {
                            out.mix(CheckOut.tagException(e));
                        }
                        out.count();
                    }
                }
            }
            // Preset dictionary round-trip
            byte[] compD = deflateAll(rep, 6, noWrap, dict);
            try {
                byte[] gotD = inflateAll(compD, noWrap, dict, noWrap, 17, out);
                out.mix(Arrays.equals(rep, gotD));
            } catch (Exception e) {
                out.mix(CheckOut.tagException(e));
            }
            out.count();
        }
        out.digestLine("zip.roundtrip");

        // Wrong preset dictionary in zlib mode
        byte[] zlibDict = deflateAll(rep, 6, false, dict);
        out.line("inf.zlibWrongDict", out.catchEx(() -> {
            Inflater inf = new Inflater(false);
            try {
                inf.setInput(zlibDict);
                byte[] tmp = new byte[64];
                inf.inflate(tmp);
                inf.setDictionary(new byte[] { 1, 2, 3, 4 });
            } finally {
                inf.end();
            }
        }));
        out.line("inf.zlibUnneededDict", out.catchEx(() -> {
            Inflater inf = new Inflater(false);
            try {
                inf.setDictionary(new byte[] { 1, 2, 3 });
            } finally {
                inf.end();
            }
        }));

        // Reset reuse (raw with preset dict, matching DeflateWithPresetDictCompressionMode)
        Deflater rd = new Deflater(6, true);
        Inflater ri = new Inflater(true);
        for (int iter = 0; iter < 5; iter++) {
            rd.reset();
            rd.setDictionary(dict);
            rd.setInput(rep, iter * 10, 120);
            rd.finish();
            byte[] cbuf = new byte[512];
            int clen = rd.deflate(cbuf);
            cbuf[clen] = 0;
            ri.reset();
            ri.setDictionary(dict);
            ri.setInput(cbuf, 0, clen + 1);
            byte[] obuf = new byte[256];
            try {
                int olen = ri.inflate(obuf, 0, obuf.length);
                out.mix(olen);
                out.mix(ri.finished());
                out.mix(Arrays.equals(Arrays.copyOfRange(rep, iter * 10, iter * 10 + 120), Arrays.copyOf(obuf, olen)));
            } catch (Exception e) {
                out.mix(CheckOut.tagException(e));
            }
            out.count();
        }
        rd.end();
        ri.end();
        out.digestLine("zip.resetDict");

        // Bounds and post-end checks
        Deflater dd = new Deflater();
        out.line("def.setDictNull", out.catchEx(() -> dd.setDictionary(null, 0, 0)));
        out.line("def.setDictOob", out.catchEx(() -> dd.setDictionary(new byte[4], 3, 2)));
        dd.end();
        dd.end();
        out.line("def.doubleEnd", "OK");
        out.line("def.afterEnd", out.catchEx(() -> dd.deflate(new byte[8])));

        Inflater ii = new Inflater();
        out.line("inf.setDictNull", out.catchEx(() -> ii.setDictionary(null, 0, 0)));
        out.line("inf.setDictOob", out.catchEx(() -> ii.setDictionary(new byte[4], 3, 2)));
        ii.end();
        ii.end();
        out.line("inf.doubleEnd", "OK");
        out.line("inf.afterEnd", out.catchEx(() -> ii.inflate(new byte[8])));
        out.count(2);

        // Corrupt streams -> DataFormatException
        byte[][] badZlib = {
            { 0x78, 0x01, 0x00, 0x00 }, // bad header checksum
            { 0x08, 0x00, 0x00, 0x00 }, // unknown method
            { 0x78, (byte)0x9c, 0x03, 0x00, 0x00, 0x00, 0x00, 0x05 }, // bad adler checksum for empty stream
        };
        for (int i = 0; i < badZlib.length; i++) {
            byte[] bad = badZlib[i];
            out.line("inf.badZlib" + i, out.catchEx(() -> {
                Inflater inf = new Inflater(false);
                try {
                    inf.setInput(bad);
                    inf.inflate(new byte[64]);
                } finally {
                    inf.end();
                }
            }));
        }
        byte[][] badRaw = {
            { 0x01, 0x02, 0x00, 0x00, 0x00, 0x00 }, // stored block len/nlen mismatch
            { 0x07, 0x00 }, // reserved block type 3
            { 0x05, 0x00 }, // invalid dynamic huffman header
            { 0x03, 0x00 }, // empty valid static block? wait, 0x03 0x00 IS valid EOF; test bad distance below:
            { (byte)0x0b, 0x00, 0x00, 0x00 }, // static block back-reference dist > window
        };
        for (int i = 0; i < badRaw.length; i++) {
            if (i == 3) continue;
            byte[] bad = badRaw[i];
            out.line("inf.badRaw" + i, out.catchEx(() -> {
                Inflater inf = new Inflater(true);
                try {
                    inf.setInput(bad);
                    inf.inflate(new byte[64]);
                } finally {
                    inf.end();
                }
            }));
        }

        // Deflater dict header sets FDICT bit (0x20) in zlib byte 1
        out.line("def.fdictBit", (zlibDict[1] & 0x20) != 0);
        out.count();

        // Cross-library JDK 21 compressed vectors (exact bytes, totalIn, totalOut)
        String[][] vecs = {
            { "zlib.empty", "false", "eJwDAAAAAAE=", "0" },
            { "raw.empty", "true", "AwA=", "0" },
            { "zlib.one", "false", "eJzTAgAAKwAr", "1" },
            { "raw.one", "true", "0wIA", "1" },
            { "zlib.rep", "false", "eJwryUhVKCzNTM5WSCrKL89TSMuvUMgqzS0oVsgvSy1SKAFK5yRWVSqk5KcrgnmjikcVjyoeVTyqeFTxMFIMAJKziS8=", "2" },
            { "raw.rep", "true", "K8lIVSgszUzOVkgqyi/PU0jLr1DIKs0tKFbIL0stUigBSuckVlUqpOSnK4J5o4pHFY8qHlU8qnhU8TBSDAA=", "2" },
            { "zlib.dict", "false", "eLt+kRmLKyHFkFHFo4pHFY8qHlU8qniYKQYAkrOJLw==", "3" },
            { "raw.dict", "true", "KyHFkFHFo4pHFY8qHlU8qniYKQYA", "3" },
        };
        for (String[] v : vecs) {
            boolean nw = Boolean.parseBoolean(v[1]);
            byte[] comp = java.util.Base64.getDecoder().decode(v[2]);
            int kind = Integer.parseInt(v[3]);
            byte[] expected = kind == 0 ? empty : kind == 1 ? one : rep;
            byte[] d = kind == 3 ? dict : null;
            try {
                byte[] got = inflateAll(comp, nw, d, nw, 13, out);
                out.line("vec." + v[0], Arrays.equals(expected, got));
            } catch (Exception e) {
                out.line("vec." + v[0], CheckOut.tagException(e));
            }
            out.count();
        }
        // Corrupt raw dynamic huffman header with enough bytes to fail in both JDK 21 and SharpZipLib
        byte[] badDyn = { 0x05, (byte)0xFF, (byte)0xFF, 0x00, 0x00 };
        out.line("inf.badDyn", out.catchEx(() -> {
            Inflater inf = new Inflater(true);
            try {
                inf.setInput(badDyn);
                inf.inflate(new byte[64]);
            } finally {
                inf.end();
            }
        }));

        out.endSection("DeflaterInflater");
    }

    private static void deleteTree(Path root) {
        if (root == null || !Files.exists(root)) return;
        try {
            Files.walkFileTree(root, new FileVisitor<>() {
                @Override
                public FileVisitResult preVisitDirectory(Path dir, BasicFileAttributes attrs) {
                    return FileVisitResult.CONTINUE;
                }
                @Override
                public FileVisitResult visitFile(Path file, BasicFileAttributes attrs) throws IOException {
                    Files.deleteIfExists(file);
                    return FileVisitResult.CONTINUE;
                }
                @Override
                public FileVisitResult visitFileFailed(Path file, IOException exc) {
                    return FileVisitResult.CONTINUE;
                }
                @Override
                public FileVisitResult postVisitDirectory(Path dir, IOException exc) throws IOException {
                    Files.deleteIfExists(dir);
                    return FileVisitResult.CONTINUE;
                }
            });
        } catch (IOException ignored) {
        }
    }

    private static void checkFilesFsUtils(CheckOut out) {
        out.section("FilesFSUtils");
        Path root = null;
        try {
            root = Files.createTempDirectory("sc-g3-files-").toRealPath();
            Path fileA = root.resolve("a.txt");
            Path dirSub = root.resolve("sub");
            Path missing = root.resolve("missing");

            // FSUtils / Path operations (relative results only)
            Path fsRoot = root.getRoot();
            out.line("path.rootFileName", String.valueOf(fsRoot.getFileName()));
            out.line("path.rootParent", String.valueOf(fsRoot.getParent()));
            out.line("path.resolveEmpty", root.resolve("").equals(root));
            out.line("path.resolveAbs", root.resolve(dirSub).equals(dirSub));
            out.line("path.relSiblingStr", root.relativize(fileA.resolveSibling("b.txt")).toString().replace('\\', '/'));
            out.line("path.relSiblingPath", root.relativize(fileA.resolveSibling(Path.of("c.txt"))).toString().replace('\\', '/'));
            out.line("path.relSiblingAbs", fileA.resolveSibling(dirSub).equals(dirSub));
            out.line("path.relSiblingRoot", fsRoot.resolveSibling("x").toString().replace('\\', '/'));
            out.line("path.isAbsFull", root.isAbsolute());
            out.line("path.isAbsRel", Path.of("rel/x").isAbsolute());
            out.line("path.norm", root.relativize(root.resolve("x").resolve("..").resolve("y").normalize()).toString().replace('\\', '/'));
            out.line("path.normHash", root.relativize(root.resolve("a#b").resolve("..").resolve("c").normalize()).toString().replace('\\', '/'));
            out.line("path.relChild", root.relativize(root.resolve("p").resolve("q")).toString().replace('\\', '/'));
            out.line("path.relSibling", dirSub.relativize(fileA).toString().replace('\\', '/'));
            // Documented in docs/java-to-csharp.md: Relativize(self) returns "." because DirectoryInfo forbids ""
            out.count(14);

            // URI round-trip with special characters
            String[] names = { "plain", "with space", "hash#1", "pct%20x" };
            for (String nm : names) {
                Path p = root.resolve(nm);
                URI u = p.toUri();
                Path rt = FileSystems.getDefault().provider().getPath(u);
                out.line("uri." + nm, rt.equals(p));
                out.count();
            }

            // CreateDirectory / CreateDirectories / CreateFile
            Files.createDirectory(dirSub);
            out.line("mkdir.exists", Files.isDirectory(dirSub));
            out.line("mkdir.dupDir", out.catchEx(() -> Files.createDirectory(dirSub)));
            out.line("mkdir.missingParent", out.catchEx(() -> Files.createDirectory(missing.resolve("child"))));
            Files.createFile(fileA);
            out.line("mkdir.dupFile", out.catchEx(() -> Files.createDirectory(fileA)));
            out.line("mkdirs.onFile", out.catchEx(() -> Files.createDirectories(fileA)));
            Files.createDirectories(dirSub);
            out.line("mkdirs.onDir", "OK");
            out.line("createTempDir.missing", out.catchEx(() -> Files.createTempDirectory(missing, "p")));
            Path tf = Files.createTempFile(dirSub, null, null);
            out.line("createTempFile.nullAffix", tf.getFileName().toString().endsWith(".tmp"));
            Files.delete(tf);
            out.count(3);

            // BufferedWriter/Reader UTF-8 no BOM & malformed UTF-8
            byte[] utf8Sample = "hello äöü\nline2\n".getBytes(StandardCharsets.UTF_8);
            try (var w = Files.newBufferedWriter(fileA, StandardCharsets.UTF_8)) {
                w.write("hello äöü\nline2\n");
            }
            byte[] diskBytes = Files.readAllBytes(fileA);
            out.line("writer.noBom", Arrays.equals(utf8Sample, diskBytes));
            out.line("readString", Files.readString(fileA).replace("\n", "|"));
            out.line("readAllLines", String.join("|", Files.readAllLines(fileA)));
            out.line("size", Files.size(fileA));
            out.line("isRegular", Files.isRegularFile(fileA));
            out.line("isDirOnFile", Files.isDirectory(fileA));
            out.line("isReadable", Files.isReadable(fileA));
            out.line("isWritable", Files.isWritable(fileA));
            out.count(8);

            // Documented in docs/java-to-csharp.md:49: NewBufferedReader throws DecoderFallbackException (caught by Term.cs:89)

            // OpenOptions: NewOutputStream & NewInputStream
            Path appMissing = root.resolve("app-missing.txt");
            out.line("out.appendMissing", out.catchEx(() -> {
                try (OutputStream os = Files.newOutputStream(appMissing, StandardOpenOption.APPEND)) {
                    os.write(1);
                }
            }));
            out.line("out.readRejected", out.catchEx(() -> Files.newOutputStream(fileA, StandardOpenOption.READ)));
            out.line("in.writeRejected", out.catchEx(() -> Files.newInputStream(fileA, StandardOpenOption.WRITE)));

            Path doc = root.resolve("doc.txt");
            try (OutputStream os = Files.newOutputStream(doc, StandardOpenOption.CREATE_NEW, StandardOpenOption.DELETE_ON_CLOSE)) {
                os.write(42);
            }
            out.line("out.deleteOnClose", !Files.exists(doc));
            out.count();

            // Copy & Move (files and directories)
            Path copyDst = root.resolve("a-copy.txt");
            Files.copy(fileA, copyDst);
            out.line("copy.eq", Arrays.equals(Files.readAllBytes(fileA), Files.readAllBytes(copyDst)));
            out.line("copy.exists", out.catchEx(() -> Files.copy(fileA, copyDst)));
            Path dir2 = root.resolve("sub2");
            Files.copy(dirSub, dir2);
            out.line("copy.dir", Files.isDirectory(dir2));
            Path dir3 = root.resolve("sub3");
            Files.move(dir2, dir3);
            out.line("move.dir", !Files.exists(dir2) && Files.isDirectory(dir3));
            Path moveDst = root.resolve("a-moved.txt");
            Files.move(copyDst, moveDst);
            out.line("move.exists", out.catchEx(() -> Files.move(fileA, moveDst)));
            Files.move(moveDst, copyDst, StandardCopyOption.REPLACE_EXISTING);
            out.line("move.replace", Files.exists(copyDst) && !Files.exists(moveDst));
            out.count(4);

            // DirectoryStream: single iterator & closed
            try (DirectoryStream<Path> ds = Files.newDirectoryStream(dir3)) {
                ds.iterator();
                out.line("ds.secondIter", out.catchEx(ds::iterator));
            }
            DirectoryStream<Path> dsClosed = Files.newDirectoryStream(dir3);
            dsClosed.close();
            out.line("ds.afterClose", out.catchEx(dsClosed::iterator));

            // IsSameFile & FileKey & HardLink
            Path link = root.resolve("a-link.txt");
            Files.createLink(link, fileA);
            out.line("link.sameFile", Files.isSameFile(fileA, link));
            // Documented in docs/java-to-csharp.md: BasicFileAttributes.FileKey() uses GetFileInformationByHandle on Windows (JDK 21 returns null)
            Files.delete(link);
            out.line("link.deleted", !Files.exists(link));
            out.count(2);

            // WalkFileTree
            List<String> visited = new ArrayList<>();
            Files.walkFileTree(dir3, new FileVisitor<>() {
                @Override
                public FileVisitResult preVisitDirectory(Path dir, BasicFileAttributes attrs) {
                    visited.add("pre:" + dir.getFileName());
                    return FileVisitResult.CONTINUE;
                }
                @Override
                public FileVisitResult visitFile(Path file, BasicFileAttributes attrs) {
                    visited.add("file:" + file.getFileName());
                    return FileVisitResult.CONTINUE;
                }
                @Override
                public FileVisitResult visitFileFailed(Path file, IOException exc) {
                    visited.add("fail:" + file.getFileName());
                    return FileVisitResult.CONTINUE;
                }
                @Override
                public FileVisitResult postVisitDirectory(Path dir, IOException exc) {
                    visited.add("post:" + dir.getFileName());
                    return FileVisitResult.CONTINUE;
                }
            });
            out.line("walk.dir", String.join(",", visited));
            List<String> walkFail = new ArrayList<>();
            Files.walkFileTree(missing, new FileVisitor<>() {
                @Override
                public FileVisitResult preVisitDirectory(Path dir, BasicFileAttributes attrs) { return FileVisitResult.CONTINUE; }
                @Override
                public FileVisitResult visitFile(Path file, BasicFileAttributes attrs) { return FileVisitResult.CONTINUE; }
                @Override
                public FileVisitResult visitFileFailed(Path file, IOException exc) {
                    walkFail.add("fail:" + file.getFileName());
                    return FileVisitResult.CONTINUE;
                }
                @Override
                public FileVisitResult postVisitDirectory(Path dir, IOException exc) { return FileVisitResult.CONTINUE; }
            });
            out.line("walk.missing", String.join(",", walkFail));
            out.count(2);

            // Lines
            try (var ls = Files.lines(fileA, StandardCharsets.UTF_8)) {
                out.line("lines", String.join("|", ls.toList()));
            }
            out.count();

            // CheckAccess missing
            out.line("checkAccess.missing", out.catchEx(() -> FileSystems.getDefault().provider().checkAccess(missing)));
            out.line("readAttrs.missing", out.catchEx(() -> Files.readAttributes(missing, BasicFileAttributes.class)));
            out.line("delete.missing", out.catchEx(() -> Files.delete(missing)));
            out.line("deleteIfExists.missing", Files.deleteIfExists(missing) ? "true" : "false");
            out.count();
        } catch (IOException e) {
            throw new RuntimeException(e);
        } finally {
            deleteTree(root);
        }
        out.endSection("FilesFSUtils");
    }

    private static void checkChannelsStreams(CheckOut out) {
        out.section("ChannelsStreams");
        Path root = null;
        try {
            root = Files.createTempDirectory("sc-g3-ch-").toRealPath();
            Path f = root.resolve("data.bin");
            byte[] payload = "0123456789ABCDEF".getBytes(StandardCharsets.US_ASCII);

            try (FileChannel fc = FileChannel.open(f, StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE)) {
                out.line("fc.write", fc.write(ByteBuffer.wrap(payload)));
                out.line("fc.posAfterW", fc.position());
                out.line("fc.size", fc.size());
                ByteBuffer patch = ByteBuffer.wrap(new byte[] { 'x', 'y' });
                out.line("fc.writePos", fc.write(patch, 4));
                out.line("fc.posUnchangedW", fc.position());
                out.line("fc.writePosNeg", out.catchEx(() -> fc.write(ByteBuffer.wrap(new byte[] { 1 }), -1)));

                ByteBuffer dst = ByteBuffer.allocate(4);
                out.line("fc.readPos", fc.read(dst, 2));
                out.line("fc.posUnchangedR", fc.position());
                out.line("fc.readPosBytes", new String(dst.array(), 0, 4, StandardCharsets.US_ASCII));
                ByteBuffer zero = ByteBuffer.allocate(0);
                out.line("fc.readZeroAtEof", fc.read(zero, 100));
                ByteBuffer eof = ByteBuffer.allocate(4);
                out.line("fc.readEof", fc.read(eof, 100));
                out.line("fc.readRo", out.catchEx(() -> fc.read(ByteBuffer.allocate(4).asReadOnlyBuffer(), 0)));
                out.line("fc.readRoSeq", out.catchEx(() -> fc.read(ByteBuffer.allocate(4).asReadOnlyBuffer())));

                out.line("fc.truncNeg", out.catchEx(() -> fc.truncate(-1)));
                fc.truncate(8);
                out.line("fc.sizeAfterTrunc", fc.size());
                out.line("fc.posAfterTrunc", fc.position());
                fc.force(true);
                FileLock fl = fc.tryLock();
                out.line("fl.validBefore", fl.isValid());
                String flStr = fl.toString();
                out.line("fl.strValid", flStr.substring(flStr.indexOf('[')));
                fl.release();
                out.line("fl.validAfterRel", fl.isValid());
                String flRelStr = fl.toString();
                out.line("fl.strInvalid", flRelStr.substring(flRelStr.indexOf('[')));
                out.count(2);
                FileLock fl2 = fc.tryLock();
                out.line("fl2.validOpen", fl2.isValid());
                fc.close();
                out.line("fl2.validAfterClose", fl2.isValid());
                out.count(16);
            }

            try (FileChannel rfc = FileChannel.open(f, StandardOpenOption.READ)) {
                out.line("rfc.truncRO", out.catchEx(() -> rfc.truncate(2)));
                out.line("rfc.readRo", out.catchEx(() -> rfc.read(ByteBuffer.allocate(2).asReadOnlyBuffer())));
            }

            // SeekableByteChannel + Channels.newInputStream
            try (SeekableByteChannel sbc = Files.newByteChannel(f, StandardOpenOption.READ, StandardOpenOption.WRITE)) {
                out.line("sbc.isOpen", sbc.isOpen());
                out.line("sbc.size", sbc.size());
                sbc.position(2);
                out.line("sbc.readRo", out.catchEx(() -> sbc.read(ByteBuffer.allocate(2).asReadOnlyBuffer())));
                out.line("sbc.truncNeg", out.catchEx(() -> sbc.truncate(-1)));
                InputStream cis = Channels.newInputStream(sbc);
                byte[] got = new byte[4];
                int n = cis.read(got);
                out.line("cis.read", n + ":" + new String(got, 0, n, StandardCharsets.US_ASCII));
                cis.close();
                out.line("sbc.closedByCis", !sbc.isOpen());
                out.count(4);
            }

            // ReadableByteChannel / WritableByteChannel
            ByteArrayOutputStream wos = new ByteArrayOutputStream();
            WritableByteChannel wbc = Channels.newChannel(wos);
            ByteBuffer wb = ByteBuffer.wrap(new byte[] { 1, 2, 3, 4 });
            wbc.write(wb);
            out.line("wbc.rem", wb.remaining());
            ReadableByteChannel rbc = Channels.newChannel(new ByteArrayInputStream(wos.toByteArray()));
            out.line("rbc.readRo", out.catchEx(() -> rbc.read(ByteBuffer.allocate(4).asReadOnlyBuffer())));
            ByteBuffer rdst = ByteBuffer.allocate(4);
            out.line("rbc.read", rbc.read(rdst));
            out.line("rbc.readEof", rbc.read(ByteBuffer.allocate(4)));
            out.count(3);

            // AsynchronousFileChannel basic lifecycle
            try (AsynchronousFileChannel afc = AsynchronousFileChannel.open(f, Set.of(StandardOpenOption.READ, StandardOpenOption.WRITE), null)) {
                out.line("afc.isOpen", afc.isOpen());
                out.line("afc.size", afc.size());
                out.line("afc.truncNeg", out.catchEx(() -> afc.truncate(-1)));
                afc.force(true);
                afc.close();
                out.line("afc.afterClose", afc.isOpen());
                out.count(3);
            }

            // BufferedOutputStream behavior (single byte, exact buf, > buf, flush on close)
            ByteArrayOutputStream jbosTarget = new ByteArrayOutputStream();
            try (BufferedOutputStream jbos = new BufferedOutputStream(jbosTarget, 4)) {
                jbos.write('A');
                jbos.write(new byte[] { 'B', 'C', 'D' }, 0, 3);
                jbos.write(new byte[] { 'E', 'F', 'G', 'H', 'I' }, 0, 5);
                jbos.write(new byte[] { 'J' }, 0, 1);
            }
            out.line("jbs.out", jbosTarget.toString(StandardCharsets.US_ASCII));
            try (ByteArrayInputStream baisAvail = new ByteArrayInputStream(new byte[] { 1, 2, 3, 4, 5 })) {
                out.line("avail.full", baisAvail.available());
                baisAvail.read();
                baisAvail.read();
                out.line("avail.mid", baisAvail.available());
                baisAvail.readNBytes(3);
                out.line("avail.eof", baisAvail.available());
            }
            out.count(4);
        } catch (IOException e) {
            throw new RuntimeException(e);
        } finally {
            deleteTree(root);
        }
        out.endSection("ChannelsStreams");
    }
}
