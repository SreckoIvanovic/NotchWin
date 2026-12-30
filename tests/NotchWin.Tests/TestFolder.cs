using System.IO;
using System.Runtime.CompilerServices;
using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>What the tests log stays out of the log of the person running them.</summary>
internal static class TestFolder
{
    [ModuleInitializer]
    internal static void Use() => Settings.Dir = Path.Combine(Path.GetTempPath(), "NotchWin.Tests", "app");
}
