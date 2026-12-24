import java.io.FileNotFoundException;
import java.io.IOException;
import java.nio.BufferOverflowException;
import java.nio.BufferUnderflowException;
import java.nio.ReadOnlyBufferException;
import java.nio.channels.ClosedChannelException;
import java.nio.channels.NonReadableChannelException;
import java.nio.channels.NonWritableChannelException;
import java.nio.file.AccessDeniedException;
import java.nio.file.DirectoryNotEmptyException;
import java.nio.file.FileAlreadyExistsException;
import java.nio.file.NoSuchFileException;
import java.text.ParseException;
import java.util.ConcurrentModificationException;
import java.util.NoSuchElementException;
import java.util.concurrent.CancellationException;
import java.util.concurrent.CompletionException;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.TimeoutException;
import java.util.zip.DataFormatException;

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
        if (ex instanceof CancellationException) return "CANC";
        if (ex instanceof IllegalStateException) return "ISE";
        if (ex instanceof ArithmeticException) return "OVF";
        if (ex instanceof ConcurrentModificationException) return "CME";
        if (ex instanceof ClassCastException) return "CCE";
        if (ex instanceof BufferUnderflowException) return "BUE";
        if (ex instanceof BufferOverflowException) return "BOE";
        if (ex instanceof ReadOnlyBufferException) return "ROBE";
        if (ex instanceof FileAlreadyExistsException) return "FAEE";
        if (ex instanceof NoSuchFileException || ex instanceof FileNotFoundException) return "FNFE";
        if (ex instanceof AccessDeniedException) return "ADE";
        if (ex instanceof DirectoryNotEmptyException) return "DNEE";
        if (ex instanceof DataFormatException) return "DFE";
        if (ex instanceof ParseException) return "PE";
        if (ex instanceof ExecutionException) return "EE";
        if (ex instanceof CompletionException) return "CE";
        if (ex instanceof TimeoutException) return "TE";
        if (ex instanceof RejectedExecutionException) return "REE";
        if (ex instanceof IllegalMonitorStateException) return "IMSE";
        if (ex instanceof InterruptedException) return "IE";
        if (ex instanceof ClosedChannelException) return "CCE_CH";
        if (ex instanceof NonReadableChannelException) return "NRCE";
        if (ex instanceof NonWritableChannelException) return "NWCE";
        if (ex instanceof IOException) return "IOE";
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
