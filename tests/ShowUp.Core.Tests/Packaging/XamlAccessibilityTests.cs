using System.Xml.Linq;
using AwesomeAssertions;

namespace ShowUp.Core.Tests.Packaging;

[TestClass]
public sealed class XamlAccessibilityTests
{
    private static readonly string[] _buttons = ["Button", "HyperlinkButton", "ToggleButton", "DropDownButton", "SplitButton", "RepeatButton"];

    // A button reads its text by itself only when the content is a plain string.
    [TestMethod]
    public void Buttons_WithElementsAsContent_HaveASpokenName()
    {
        var root = Path.Combine(FindRepoRoot(), "src", "ShowUp");
        var unnamed =
            from folder in new[] { "Controls", "Views" }
            from file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.xaml", SearchOption.AllDirectories)
            from button in XDocument.Load(file).Descendants().Where(e => _buttons.Contains(e.Name.LocalName))
            where button.Elements().Any(e => !e.Name.LocalName.Contains('.')) && button.Attribute("AutomationProperties.Name") is null
            select $"{Path.GetFileName(file)}: {button.Attribute("AutomationProperties.AutomationId")?.Value}";

        unnamed.Should().BeEmpty();
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "version.json")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
