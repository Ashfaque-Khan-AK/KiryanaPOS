namespace KiryanaPOS.IntegrationTests;

public sealed class DesktopTemplateTests
{
    [Fact]
    public void Users_permissions_page_is_registered_and_handles_owner_only_state()
    {
        var root = FindRepositoryRoot();
        var app = File.ReadAllText(Path.Combine(root, "src", "KiryanaPOS.Desktop", "App.axaml"));
        Assert.Contains("<DataTemplate DataType=\"vm:UsersViewModel\">", app);
        Assert.Contains("<views:UsersView />", app);

        var view = File.ReadAllText(Path.Combine(root, "src", "KiryanaPOS.Desktop", "Views", "UsersView.axaml"));
        Assert.Contains("IsSelectedUserActiveCashier", view);
        Assert.Contains("IsSelectedUserInactiveCashier", view);
        Assert.Contains("IsSelectedUserOwner", view);
        Assert.Contains("Users.OwnerProtected", view);

        foreach (var language in new[] { "en", "ur", "sd" })
        {
            var localization = File.ReadAllText(Path.Combine(
                root, "src", "KiryanaPOS.Desktop", "Localization", $"{language}.json"));
            Assert.Contains("\"Users.OwnerProtected\"", localization);
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "KiryanaPOS.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root containing KiryanaPOS.sln.");
    }
}
