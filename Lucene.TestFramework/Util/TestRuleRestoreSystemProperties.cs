using J2N;

namespace Lucene.Tests.Util;

public class TestRuleRestoreSystemProperties : TestRuleAdapter
{
    private readonly string[] propertyNames;
    private readonly Dictionary<string, string> restore = new Dictionary<string, string>();
    public TestRuleRestoreSystemProperties(params string[] propertyNames)
    {
        this.propertyNames = propertyNames;
        if (propertyNames.Length == 0)
        {
            throw new ArgumentException("No properties to restore? Odd.");
        }
    }

    protected override void Before()
    {
        base.Before();
        if (Asserts.Enabled && !(restore.IsEmpty()))
            throw new InvalidOperationException("restore.IsEmpty()");
        foreach (string key in propertyNames)
        {
            restore.Put(key, DummySystem.GetProperty(key));
        }
    }

    protected override void AfterAlways(IList<Exception> errors)
    {
        foreach (string key in propertyNames)
        {
            try
            {
                restore.TryGetValue(key, out string? value);
                if (value == null)
                {
                    DummySystem.ClearProperty(key);
                }
                else
                {
                    DummySystem.SetProperty(key, value);
                }
            }
            catch (SecurityException e)
            {
                // We should have permission to write but if we don't, record the error
                errors.Add(e);
            }
        }

        restore.Clear();
        base.AfterAlways(errors);
    }
}
