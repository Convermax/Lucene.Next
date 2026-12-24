namespace J2N;

public class Xoroshiro128PlusRandom : Random
{
    public Xoroshiro128PlusRandom(long seed) : base(unchecked((int)seed))
    {
    }
}
