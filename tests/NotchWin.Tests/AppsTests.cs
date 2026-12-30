using System.Diagnostics;
using System.IO;
using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>Nothing is ever opened here: that would come up on the screen of the person running the tests.</summary>
public class AppsTests
{
    [Fact]
    public async Task A_Store_app_is_found_by_its_name() => Assert.Equal("Player_abc!App", await Apps.FindAsync("Player_abc!App"));

    [Fact]
    public async Task A_program_that_is_not_in_the_Start_menu_is_found_while_it_runs()
    {
        using var me = Process.GetCurrentProcess();

        string? found = await Apps.FindAsync(me.ProcessName + ".exe");

        Assert.True(File.Exists(found)); // another copy of these tests can be running, so it doesn't have to be this one
        Assert.Equal(Path.GetFileName(me.MainModule!.FileName), Path.GetFileName(found), ignoreCase: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("No.Such.Program")]
    [InlineData("no such program.exe")]
    public async Task What_nobody_knows_is_not_found(string id) => Assert.Null(await Apps.FindAsync(id));

    [Theory]
    [InlineData("")]
    [InlineData("No.Such.Program")]
    [InlineData("No.Such.App_abc!App")]
    [InlineData(@"C:\No such folder\player.exe")]
    public async Task What_is_gone_is_not_opened(string app) => Assert.False(await Apps.OpenAsync(app));
}
