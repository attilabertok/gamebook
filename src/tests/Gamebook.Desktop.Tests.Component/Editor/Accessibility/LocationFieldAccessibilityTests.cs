using AutoFixture;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Entries;
using Gamebook.Editor.TargetSelection;

namespace Gamebook.Desktop.Tests.Component.Editor.Accessibility;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class LocationFieldAccessibilityTests
{
    [AvaloniaFact]
    public void Should_ExposeDistinctAccessibleNamesForTargetPickerFields()
    {
        var dialog = new TargetPickerDialog();
        var names = dialog.GetLogicalDescendants().OfType<TextBox>().Select(AutomationProperties.GetName).ToArray();

        names.Should().NotBeEmpty().And.OnlyContain(name => !string.IsNullOrWhiteSpace(name));
        names.Should().OnlyHaveUniqueItems();
        dialog.Close();
    }

    [AvaloniaFact]
    public void Should_ExposeDistinctAccessibleNamesForCharacterFields()
    {
        var view = new CharactersView();
        var names = view.GetLogicalDescendants().OfType<TextBox>().Select(AutomationProperties.GetName).ToArray();

        names.Should().NotBeEmpty().And.OnlyContain(name => !string.IsNullOrWhiteSpace(name));
        names.Should().OnlyHaveUniqueItems();
    }

    [AvaloniaTheory]
    [InlineData("ActBox", "Act")]
    [InlineData("ChapterBox", "Chapter")]
    [InlineData("SceneBox", "Scene")]
    public void Should_ExposeTheLocationFieldNameOnTheEditableInput(string controlName, string accessibleName)
    {
        var fixture = new EditorFixture();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = fixture.Create<EntryEditorViewModel>() };
        var window = new Window { Content = view };
        try
        {
            window.Show();
            window.UpdateLayout();
            var input = view.FindControl<AutoCompleteBox>(controlName)!.GetVisualDescendants().OfType<TextBox>().Single();

            AutomationProperties.GetName(input).Should().Be(accessibleName);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }
}
