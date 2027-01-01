using System.Runtime.InteropServices;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Tests;

public class ManagerSafeTests
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool CreateHardLink(string link, string existing, IntPtr security);

    private static string Temp() => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "aether_ms_" + Guid.NewGuid().ToString("N"))).FullName;

    [Fact]
    public void Write_UpdatesTheStagingCopy_ThroughTheHardLink()
    {
        string dir = Temp(), staging = Path.Combine(dir, "staging.esp"), data = Path.Combine(dir, "data.esp");
        File.WriteAllText(staging, "english");
        Assert.True(CreateHardLink(data, staging, IntPtr.Zero));
        Assert.True(LinkSafe.IsHardLinked(data));

        LinkSafe.Write(data, System.Text.Encoding.UTF8.GetBytes("turkce"));

        Assert.Equal("turkce", File.ReadAllText(staging));
        Assert.True(LinkSafe.IsHardLinked(data));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void Write_ReplacesAnUnlinkedFile()
    {
        string dir = Temp(), file = Path.Combine(dir, "a.esp");
        File.WriteAllText(file, "english");
        Assert.False(LinkSafe.IsHardLinked(file));
        LinkSafe.Write(file, System.Text.Encoding.UTF8.GetBytes("turkce"));
        Assert.Equal("turkce", File.ReadAllText(file));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void Mo2Line_WaitsWhileMo2IsOpen_AndIsAddedOnce()
    {
        string dir = Temp(), list = Path.Combine(dir, "modlist.txt");
        File.WriteAllLines(list, new[] { "# MO2", "+Other" });
        PendingWork.Add(dir, new PendingWork.Item("mo2", "Yama", list, GameType.OblivionClassic));
        PendingWork.Add(dir, new PendingWork.Item("mo2", "Yama", list, GameType.OblivionClassic));

        Assert.Empty(PendingWork.RunDue(dir, p => p == "ModOrganizer"));
        Assert.Equal(new[] { "# MO2", "+Other" }, File.ReadAllLines(list));

        Assert.Single(PendingWork.RunDue(dir, _ => false));
        Assert.Empty(PendingWork.RunDue(dir, _ => false));
        Assert.Equal(new[] { "# MO2", "+Yama", "+Other" }, File.ReadAllLines(list));
        Assert.False(File.Exists(Path.Combine(dir, PendingWork.FileName)));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void PluginInstall_RunsWhenTheGameCloses()
    {
        string dir = Temp(), output = Path.Combine(dir, "out"), game = Path.Combine(dir, "game");
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(Path.Combine(game, "Data"));
        File.WriteAllText(Path.Combine(output, "Mod.esp"), "turkce");
        string target = Path.Combine(game, "Data", "Mod.esp");
        File.WriteAllText(target, "english");
        PendingWork.Add(dir, new PendingWork.Item("plugins", output, game, GameType.FalloutNV));

        Assert.Empty(PendingWork.RunDue(dir, p => p == "FalloutNV"));
        Assert.Equal("english", File.ReadAllText(target));

        Assert.NotEmpty(PendingWork.RunDue(dir, _ => false));
        Assert.Equal("turkce", File.ReadAllText(target));
        Assert.Empty(PendingWork.Load(dir));
        Directory.Delete(dir, true);
    }
}
