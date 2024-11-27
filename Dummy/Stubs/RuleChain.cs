
namespace System;
public class RuleChain:TestRule
{
    public static RuleChain OuterRule(TestRule testRuleIgnoreTestSuites)
    {
        throw new NotImplementedException();
    }
    public static RuleChain OuterRule(TestRuleAdapter testRuleIgnoreTestSuites)
    {
        throw new NotImplementedException();
    }


    public RuleChain Around(TestRule ignoreAfterMaxFailures)
    {
        throw new NotImplementedException();
    }
    public RuleChain Around(TestRuleAdapter ignoreAfterMaxFailures)
    {
        throw new NotImplementedException();
    }
}