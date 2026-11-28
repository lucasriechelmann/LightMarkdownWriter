using LightMarkdownWriter.Services;
using Microsoft.Win32;

namespace LightMarkdownWriter.Tests;

/// <summary>Runs against a throwaway HKCU key (deleted afterwards), never the real file associations.</summary>
public sealed class FileAssociationServiceTests : IDisposable
{
    private const string TestParent = @"Software\LightMarkdownWriter.Tests";
    private readonly string _rootPath = $@"{TestParent}\{Guid.NewGuid():N}";
    private readonly RegistryKey _root;
    private const string ExePath = @"C:\Apps\LightMarkdownWriter\LightMarkdownWriter.exe";

    public FileAssociationServiceTests() => _root = Registry.CurrentUser.CreateSubKey(_rootPath);

    private FileAssociationService Service(string exePath = ExePath) => new(_root, exePath, notifyShell: false);

    [Fact]
    public void Register_writes_progid_open_with_and_capabilities()
    {
        Service().Register();

        Assert.Equal($"\"{ExePath}\" \"%1\"",
            _root.OpenSubKey(@"Classes\LightMarkdownWriter.md\shell\open\command")?.GetValue(""));
        Assert.Equal($"\"{ExePath}\",0", _root.OpenSubKey(@"Classes\LightMarkdownWriter.md\DefaultIcon")?.GetValue(""));
        foreach (var extension in new[] { ".md", ".markdown" })
        {
            Assert.Contains("LightMarkdownWriter.md", _root.OpenSubKey($@"Classes\{extension}\OpenWithProgids")!.GetValueNames());
            Assert.Equal("LightMarkdownWriter.md",
                _root.OpenSubKey(@"LightMarkdownWriter\Capabilities\FileAssociations")?.GetValue(extension));
        }
        Assert.Equal(@"Software\LightMarkdownWriter\Capabilities", _root.OpenSubKey("RegisteredApplications")?.GetValue("LightMarkdownWriter"));
        Assert.Equal(AssociationState.Registered, Service().GetState());
    }

    [Fact]
    public void Moved_exe_is_reported_and_unregister_removes_everything()
    {
        Service().Register();
        Assert.Equal(AssociationState.RegisteredElsewhere, Service(@"D:\Elsewhere\LightMarkdownWriter.exe").GetState());

        Service().Unregister();

        Assert.Equal(AssociationState.NotRegistered, Service().GetState());
        Assert.Null(_root.OpenSubKey(@"Classes\LightMarkdownWriter.md"));
        Assert.Null(_root.OpenSubKey(@"Classes\Applications\LightMarkdownWriter.exe"));
        Assert.DoesNotContain("LightMarkdownWriter.md", _root.OpenSubKey(@"Classes\.md\OpenWithProgids")!.GetValueNames());
        Assert.Null(_root.OpenSubKey(@"LightMarkdownWriter\Capabilities"));
        Assert.DoesNotContain("LightMarkdownWriter", _root.OpenSubKey("RegisteredApplications")!.GetValueNames());
    }

    [Fact]
    public void Register_makes_it_the_md_default_only_when_no_default_exists()
    {
        Service().Register();

        Assert.Equal("LightMarkdownWriter.md", _root.OpenSubKey(@"Classes\.md")?.GetValue(""));
        Assert.Equal("LightMarkdownWriter.md", _root.OpenSubKey(@"Classes\.markdown")?.GetValue(""));
        Assert.True(Service().IsDefaultForMarkdown());

        Service().Unregister();
        Assert.Null(_root.OpenSubKey(@"Classes\.md")?.GetValue("")); // our default is removed again
        Assert.False(Service().IsDefaultForMarkdown());
    }

    [Fact]
    public void Register_never_takes_over_another_apps_default_and_unregister_leaves_it()
    {
        using (var md = _root.CreateSubKey(@"Classes\.md"))
            md.SetValue("", "OtherEditor.md");

        Service().Register();
        Assert.Equal("OtherEditor.md", _root.OpenSubKey(@"Classes\.md")?.GetValue(""));
        Assert.False(Service().IsDefaultForMarkdown());

        Service().Unregister();
        Assert.Equal("OtherEditor.md", _root.OpenSubKey(@"Classes\.md")?.GetValue(""));
    }

    [Fact]
    public void Unregister_when_never_registered_is_harmless()
    {
        Service().Unregister();
        Assert.Equal(AssociationState.NotRegistered, Service().GetState());
    }

    private const string Aumid = "Publisher.LightMarkdownWriter_abc123xyz!App";
    private const string UserChoice = @"Microsoft\Windows\CurrentVersion\Explorer\FileExts\.md\UserChoice";

    private FileAssociationService StoreService() => new(_root, ExePath, notifyShell: false, packageAumid: Aumid);

    private void AddPackageProgId(string progId, string aumid)
    {
        using var app = _root.CreateSubKey($@"Classes\{progId}\Application");
        app.SetValue("AppUserModelID", aumid);
    }

    [Fact]
    public void Store_build_never_writes_associations()
    {
        var store = StoreService();
        Assert.True(store.IsPackaged);
        store.Register();
        Assert.Null(_root.OpenSubKey("Classes"));
        Assert.Null(_root.OpenSubKey("RegisteredApplications"));
        store.Unregister(); // harmless too
        Assert.False(Service().IsPackaged);
    }

    [Fact]
    public void Store_build_is_default_only_when_the_chosen_appx_progid_is_this_package()
    {
        AddPackageProgId("AppXours", Aumid);
        AddPackageProgId("AppXother", "Someone.OtherEditor_zzz!App");
        Assert.False(StoreService().IsDefaultForMarkdown()); // nothing chosen yet

        using (var choice = _root.CreateSubKey(UserChoice)) choice.SetValue("ProgId", "AppXother");
        Assert.False(StoreService().IsDefaultForMarkdown());

        using (var choice = _root.CreateSubKey(UserChoice)) choice.SetValue("ProgId", "AppXours");
        Assert.True(StoreService().IsDefaultForMarkdown());
        Assert.False(Service().IsDefaultForMarkdown()); // the unpackaged build doesn't claim the package's ProgId
    }

    [Fact]
    public void User_choice_decides_for_the_unpackaged_build()
    {
        Service().Register();
        using (var choice = _root.CreateSubKey(UserChoice)) choice.SetValue("ProgId", "OtherEditor.md");
        Assert.False(Service().IsDefaultForMarkdown()); // the user's pick wins over our per-user default

        using (var choice = _root.CreateSubKey(UserChoice)) choice.SetValue("ProgId", FileAssociationService.ProgId);
        Assert.True(Service().IsDefaultForMarkdown());
    }

    [Fact]
    public void Default_apps_link_uses_the_aumid_when_packaged()
    {
        Assert.Equal("ms-settings:defaultapps?registeredAppUser=LightMarkdownWriter", FileAssociationService.DefaultAppsUri(null));
        Assert.Equal("ms-settings:defaultapps?registeredAUMID=Publisher.LightMarkdownWriter_abc123xyz%21App",
                     FileAssociationService.DefaultAppsUri(Aumid));
    }

    public void Dispose()
    {
        _root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_rootPath, throwOnMissingSubKey: false);
        using var parent = Registry.CurrentUser.OpenSubKey(TestParent);
        if (parent is { SubKeyCount: 0, ValueCount: 0 })
            Registry.CurrentUser.DeleteSubKey(TestParent, throwOnMissingSubKey: false);
    }
}
