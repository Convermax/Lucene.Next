import java.util.ConcurrentModificationException;
import java.util.NoSuchElementException;

final class CheckOut {
    private long digest = 0xCBF29CE484222325L;
    private long calls;
    private final StringBuilder buf = new StringBuilder(4096);

    void section(String name) {
        calls = 0;
        resetDigest();
        buf.setLength(0);
        buf.append("SECTION ").append(name).append('\n');
        System.out.print(buf);
        buf.setLength(0);
    }

    void endSection(String name) {
        System.out.print("DONE " + name + " calls=" + calls + "\n");
    }

    void count() {
        calls++;
    }

    void count(long n) {
        calls += n;
    }

    void line(String tag, String value) {
        System.out.print(tag + "=" + value + "\n");
    }

    void line(String tag, boolean value) {
        line(tag, value ? "true" : "false");
    }

    void line(String tag, int value) {
        line(tag, Integer.toString(value));
    }

    void line(String tag, long value) {
        line(tag, Long.toString(value));
    }

    void resetDigest() {
        digest = 0xCBF29CE484222325L;
    }

    void mix(long value) {
        digest = (digest ^ value) * 0x9E3779B97F4A7C15L;
        digest ^= digest >>> 32;
    }

    void mix(int value) {
        mix((long)value);
    }

    void mix(boolean value) {
        mix(value ? 1L : 0L);
    }

    void mix(String value) {
        if (value == null) {
            mix(0x5555AAAA5555AAAAL);
            return;
        }
        mix(value.length());
        for (int i = 0; i < value.length(); i++) {
            mix((long)value.charAt(i));
        }
    }

    void mixDouble(double value) {
        mix(Double.doubleToRawLongBits(value));
    }

    void mixFloat(float value) {
        mix(Float.floatToRawIntBits(value));
    }

    void digestLine(String tag) {
        line(tag, String.format("%016x", digest));
        resetDigest();
    }

    @FunctionalInterface
    interface ThrowingRunnable {
        void run() throws Exception;
    }

    @FunctionalInterface
    interface ThrowingSupplier<T> {
        T get() throws Exception;
    }

    @FunctionalInterface
    interface Formatter<T> {
        String format(T value);
    }

    String catchEx(ThrowingRunnable action) {
        calls++;
        try {
            action.run();
            return "OK";
        } catch (Throwable ex) {
            return tagException(ex);
        }
    }

    <T> String catchVal(ThrowingSupplier<T> supplier, Formatter<T> formatter) {
        calls++;
        try {
            return "OK:" + formatter.format(supplier.get());
        } catch (Throwable ex) {
            return tagException(ex);
        }
    }

    static String tagException(Throwable ex) {
        if (ex instanceof NullPointerException) return "NPE";
        if (ex instanceof NegativeArraySizeException) return "NASE";
        if (ex instanceof IndexOutOfBoundsException) return "IOOBE";
        if (ex instanceof IllegalArgumentException) return "IAE";
        if (ex instanceof NoSuchElementException) return "NSEE";
        if (ex instanceof UnsupportedOperationException) return "UOE";
        if (ex instanceof IllegalStateException) return "ISE";
        if (ex instanceof ConcurrentModificationException) return "CME";
        if (ex instanceof ClassCastException) return "CCE";
        return "EX:" + ex.getClass().getSimpleName();
    }

    static String fmtNullable(Object o) {
        if (o == null) return "null";
        if (o instanceof Boolean b) return b ? "true" : "false";
        if (o instanceof Double d) return String.format("%016x", Double.doubleToRawLongBits(d));
        if (o instanceof Float f) return String.format("%08x", Float.floatToRawIntBits(f));
        return o.toString();
    }
}
