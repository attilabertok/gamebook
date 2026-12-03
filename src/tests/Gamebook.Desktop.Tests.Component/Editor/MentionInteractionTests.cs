using AutoFixture;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;

namespace Gamebook.Desktop.Tests.Component.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class MentionInteractionTests
{
    [AvaloniaTheory]
    [InlineData(Key.Enter, 0, RawInputModifiers.None)]
    [InlineData(Key.Tab, 0, RawInputModifiers.None)]
    [InlineData(Key.Enter, 1, RawInputModifiers.None)]
    [InlineData(Key.Enter, 0, RawInputModifiers.Shift)]
    public async Task Mention_keys_complete_plain_input_without_overriding_modified_text_editing(Key completionKey, int downPresses, RawInputModifiers modifiers)
    {
        var fixture = new EditorFixture();
        var query = fixture.Data.Name.FirstName() + " Ω";
        var names = fixture.CreateMany<CharacterName>().Select(name => query + " " + name.Value).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView
        {
            DataContext = fixture.Create<EntryEditorViewModel>(),
            CharacterNamesProvider = () => names,
        };
        var window = new Window { Content = view };
        try
        {
            window.Show();
            window.UpdateLayout();
            var prose = view.FindControl<TextBox>("ProseBox")!;
            prose.Focus();
            window.KeyTextInput("@" + query);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            view.FindControl<ListBox>("MentionList")!.ItemCount.Should().Be(names.Length);

            for (var press = 0; press < downPresses; press++)
            {
                window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
                window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            }

            var physicalKey = completionKey == Key.Enter ? PhysicalKey.Enter : PhysicalKey.Tab;
            window.KeyPress(completionKey, modifiers, physicalKey, null);
            window.KeyRelease(completionKey, modifiers, physicalKey, null);

            var expected = modifiers == RawInputModifiers.None ? $"@[{names[downPresses]}]" : "@" + query + Environment.NewLine;
            prose.Text.Should().Be(expected);
            prose.IsFocused.Should().BeTrue();
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }
}
