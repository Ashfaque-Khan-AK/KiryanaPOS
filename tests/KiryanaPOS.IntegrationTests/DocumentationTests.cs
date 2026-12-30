using System.Text.RegularExpressions;

namespace KiryanaPOS.IntegrationTests;

public sealed class DocumentationTests
{
    [Fact]
    public void Database_and_ERD_docs_cover_every_migrated_table_exactly_once()
    {
        var root = FindRepositoryRoot();
        var databaseDoc = File.ReadAllText(Path.Combine(root, "docs", "DATABASE.md"));
        var erdDoc = File.ReadAllText(Path.Combine(root, "docs", "ERD.md"));

        var documentedTables = Regex
            .Matches(databaseDoc, @"^### `([^`]+)`\s*$", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        var expectedTables = SchemaTests.ExpectedTables
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(66, documentedTables.Length);
        Assert.Equal(66, documentedTables.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(expectedTables, documentedTables);

        foreach (var table in expectedTables)
        {
            var entityDefinition = new Regex(
                $@"(?m)^\s*{Regex.Escape(table)}\s*\{{",
                RegexOptions.CultureInvariant);
            Assert.True(
                entityDefinition.IsMatch(erdDoc),
                $"ERD.md does not define an entity block for table '{table}'.");
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "KiryanaPOS.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root containing KiryanaPOS.sln.");
    }
}
