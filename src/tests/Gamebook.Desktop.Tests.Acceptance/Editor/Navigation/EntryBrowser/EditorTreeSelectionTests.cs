using AutoFixture;
using AutoFixture.Kernel;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Workspace;
using Gamebook.UI.Windowing;
using EditorWindow = Gamebook.Editor.Workspace.MainWindow;

namespace Gamebook.Desktop.Tests.Acceptance.Editor.Navigation.EntryBrowser;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EditorTreeSelectionTests
{
    [AvaloniaFact]
    public async Task Cancelled_leaf_navigation_restores_the_selected_branch_and_creation_destination()
    {
        var fixture = new EditorFixture();
        var entries = fixture.CreateMany<Entry>().ToArray();
        fixture.Store.Replace(entries);
        var model = fixture.Create<MainWindowViewModel>();
        fixture.Inject(model);
        using var lifetime = new WindowOperationLifetime();
        fixture.Inject<IWindowOperationLifetime>(lifetime);
        fixture.Inject<IEditorDraftConfirmationService>(fixture.Create<EditorDraftConfirmationService>());
        fixture.Customize<EditorWindow>(composer => composer.FromFactory(new MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());
        var window = fixture.Create<EditorWindow>();
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
            await model.SelectEntryAsync(entries[0].Id, TestContext.Current.CancellationToken);
            var tree = window.FindControl<TreeView>("EntryTree")!;
            var branch = model.Acts.First(node => node.CreationContext.Act.Match(act => act == entries[0].Id.Act, () => false));
            tree.SelectedItem = branch;
            var destination = model.SelectedCreationContext;
            model.EntryEditor.Prose = fixture.Create<Paragraph>().Text;
            var draft = model.EntryEditor.Prose;
            var target = model.Acts.SelectMany(act => act.Children).SelectMany(chapter => chapter.Children)
                .SelectMany(scene => scene.Children).First(node => node.EntryId == entries[1].Id);

            tree.SelectedItem = target;

            tree.SelectedItem.Should().BeSameAs(branch);
            model.SelectedCreationContext.Should().Be(destination);
            model.EntryEditor.Prose.Should().Be(draft);
            model.SelectedEntryId.Should().Be(entries[0].Id);
        }
        finally
        {
            model.EntryEditor.NewEntry();
            await lifetime.ShutdownAsync();
            window.Close();
        }
    }
}
