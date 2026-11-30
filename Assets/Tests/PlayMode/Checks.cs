using System;
using System.Collections.Generic;
using NUnit.Framework;

// Runs several assertions and reports every failure together (Unity's NUnit has no Assert.Multiple).
public static class Checks
{
    public static void All(params Action[] checks)
    {
        var failures = new List<string>();
        foreach (var check in checks)
        {
            try { check(); }
            catch (AssertionException e) { failures.Add(e.Message.Trim()); }
        }
        if (failures.Count > 0) Assert.Fail($"{failures.Count} check(s) failed:\n" + string.Join("\n", failures));
    }
}
