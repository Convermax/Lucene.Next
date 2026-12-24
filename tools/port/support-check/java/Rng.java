final class Rng {
    private long state;

    Rng(long seed) {
        this.state = seed;
    }

    long nextLong() {
        long z = (state += 0x9E3779B97F4A7C15L);
        z = (z ^ (z >>> 30)) * 0xBF58476D1CE4E5B9L;
        z = (z ^ (z >>> 27)) * 0x94D049BB133111EBL;
        return z ^ (z >>> 31);
    }

    int nextInt() {
        return (int)nextLong();
    }

    int nextInt(int bound) {
        if (bound <= 0)
            throw new IllegalArgumentException("bound must be positive");
        int bits, val;
        do {
            bits = nextInt() >>> 1;
            val = bits % bound;
        } while (bits - val + (bound - 1) < 0);
        return val;
    }

    boolean nextBoolean() {
        return (nextLong() & 1L) != 0;
    }

    double nextDouble() {
        return (nextLong() >>> 11) * (1.0 / (1L << 53));
    }

    float nextFloat() {
        return (nextInt() >>> 8) * (1.0f / (1 << 24));
    }
}
