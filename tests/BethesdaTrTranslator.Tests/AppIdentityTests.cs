using System;
using System.IO;
using BethesdaTrTranslator.Core;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public class AppIdentityTests
{
    [Fact]
    public void OldDataMovesToTheNewNameAndTheOldPathStillReadsIt()
    {
        string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "arv_" + Guid.NewGuid().ToString("N"))).FullName;
        string old = Path.Combine(root, AppIdentity.OldFolder), now = Path.Combine(root, AppIdentity.NewFolder);
        Directory.CreateDirectory(Path.Combine(old, "ModLedger"));
        File.WriteAllText(Path.Combine(old, "user_settings.json"), "ayar");
        Assert.Equal(AppIdentity.OldFolder, AppIdentity.Pick(root));

        AppIdentity.MigrateData(root);
        AppIdentity.MigrateData(root); // ikinci açılış bir şey değiştirmez

        Assert.Equal(AppIdentity.NewFolder, AppIdentity.Pick(root));
        Assert.Equal("ayar", File.ReadAllText(Path.Combine(now, "user_settings.json")));
        Assert.True(Directory.Exists(Path.Combine(now, "ModLedger")));
        Assert.Equal("ayar", File.ReadAllText(Path.Combine(old, "user_settings.json")));
        Directory.Delete(old); // yalnız bağlantı kalkar
        Assert.True(File.Exists(Path.Combine(now, "user_settings.json")));
        Directory.Delete(root, true);
    }

    [Fact]
    public void ExistingNewDataIsNeverOverwritten()
    {
        string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "arv_" + Guid.NewGuid().ToString("N"))).FullName;
        foreach (var n in new[] { AppIdentity.OldFolder, AppIdentity.NewFolder })
        {
            Directory.CreateDirectory(Path.Combine(root, n));
            File.WriteAllText(Path.Combine(root, n, "a.txt"), n);
        }
        AppIdentity.MigrateData(root);
        Assert.Equal(AppIdentity.NewFolder, File.ReadAllText(Path.Combine(root, AppIdentity.NewFolder, "a.txt")));
        Assert.Equal(AppIdentity.OldFolder, File.ReadAllText(Path.Combine(root, AppIdentity.OldFolder, "a.txt")));
        Directory.Delete(root, true);
    }
}
