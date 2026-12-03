using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Versioning;

namespace Sc2GameSummary.Tests;

/// <summary>Verifies the test runner can load the referenced library.</summary>
[TestClass]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "MSTest discovers public test classes by default.")]
public sealed class FoundationTests
{
    /// <summary>Verifies the shared framework setting reaches the library assembly.</summary>
    [TestMethod]
    public void LibraryAssemblyTargetsNet10()
    {
        Assembly library = Assembly.Load("Sc2GameSummary");
        TargetFrameworkAttribute? target = library.GetCustomAttribute<TargetFrameworkAttribute>();

        Assert.IsNotNull(target);
        Assert.AreEqual(".NETCoreApp,Version=v10.0", target.FrameworkName);
    }
}
