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
    public void PendingInstall_IsDropped_WhenTheTargetChanged()
    {
        var (dir, output, game, target) = Pending();
        File.WriteAllText(target, "update");

        Assert.Single(PendingWork.RunDue(dir, _ => false));
        Assert.Equal("update", File.ReadAllText(target));
        Assert.Empty(PendingWork.Load(dir));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void PendingInstall_StaysQueued_WhileTheFileIsLocked()
    {
        var (dir, _, _, target) = Pending();
        using (new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            PendingWork.RunDue(dir, _ => false);
            Assert.Single(PendingWork.Load(dir));
        }
        Directory.Delete(dir, true);
    }

    [Fact]
    public void ExistingManagerCopy_IsUpdated_AndMetaIniKept()
    {
        string dir = Temp(), source = Path.Combine(dir, "src"), dest = Path.Combine(dir, "mo2mod");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(dest);
        File.WriteAllText(Path.Combine(source, "a.esp"), "yeni");
        File.WriteAllText(Path.Combine(source, "meta.ini"), "bizim");
        File.WriteAllText(Path.Combine(dest, "a.esp"), "eski");
        File.WriteAllText(Path.Combine(dest, "meta.ini"), "mo2");

        ModManagerLocator.UpdateCopy(source, dest, dir);

        Assert.Equal("yeni", File.ReadAllText(Path.Combine(dest, "a.esp")));
        Assert.Equal("mo2", File.ReadAllText(Path.Combine(dest, "meta.ini")));
        Assert.Single(Directory.GetFiles(Path.Combine(dir, "ModBackups"), "a.esp", SearchOption.AllDirectories));
        Directory.Delete(dir, true);
    }

    private static (string Dir, string Output, string Game, string Target) Pending()
    {
        string dir = Temp(), output = Path.Combine(dir, "out"), game = Path.Combine(dir, "game");
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(Path.Combine(game, "Data"));
        File.WriteAllText(Path.Combine(output, "Mod.esp"), "turkce");
        string target = Path.Combine(game, "Data", "Mod.esp");
        File.WriteAllText(target, "english");
        PendingWork.AddPlugins(dir, output, game, GameType.FalloutNV);
        return (dir, output, game, target);
    }

    [Fact]
    public void PluginInstall_RunsWhenTheGameCloses()
    {
        var (dir, _, _, target) = Pending();

        Assert.Empty(PendingWork.RunDue(dir, p => p == "FalloutNV"));
        Assert.Equal("english", File.ReadAllText(target));

        Assert.NotEmpty(PendingWork.RunDue(dir, _ => false));
        Assert.Equal("turkce", File.ReadAllText(target));
        Assert.Empty(PendingWork.Load(dir));
        Directory.Delete(dir, true);
    }
}
