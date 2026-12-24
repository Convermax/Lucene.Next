using J2N;

namespace Lucene.Tests.Util;

public sealed class CustomMethodOrderer : MethodOrderer
{
    public void OrderMethods(MethodOrdererContext context)
    {
        var seed = SeedChain.Parse(context.GetConfigurationParameter(SysProps.TESTS_SEED.propertyKey).OrElse(new Seed(Hashing.Hash(context.GetTestClass().GetName())).ToString())).Seeds()[0].Value();
        Collections.Shuffle(context.GetMethodDescriptors(), new Xoroshiro128PlusRandom(seed));
    }

    public Optional<ExecutionMode> GetDefaultExecutionMode()
    {
        return Optional<ExecutionMode>.Of(ExecutionMode.SAME_THREAD);
    }
}
