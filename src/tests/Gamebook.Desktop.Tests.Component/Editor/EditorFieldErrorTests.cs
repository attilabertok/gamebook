using AutoFixture;
using FluentAssertions;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.ValidationIssues;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Component.Editor;

public sealed class EditorFieldErrorTests
{
    [Fact]
    public void Validation_mapping_retains_field_and_choice_positions()
    {
        var fixture = new EditorFixture();
        var choiceIndex = fixture.Create<int>();
        var missingChapter = new BlankEntryMetadata(nameof(EntryDraftIdentity.Chapter));

        var errors = EditorFieldError.From(new InvalidEntryDraft([missingChapter, new MissingChoiceTarget(choiceIndex)]));

        errors.Select(error => error.FieldKey).Should().Equal(nameof(EntryDraftIdentity.Chapter), nameof(SaveChoiceCommand.Target));
        errors[1].ChoiceIndex.Match(index => index, () => throw new InvalidOperationException()).Should().Be(choiceIndex);
    }

    [Fact]
    public async Task Choice_errors_follow_the_choice_after_reordering()
    {
        var fixture = new EditorFixture();
        var entry = fixture.Create<Entry>();
        fixture.Store.Replace(entry);
        var editor = fixture.Create<EntryEditorViewModel>();
        await editor.LoadAsync(entry.Id, TestContext.Current.CancellationToken);
        var missing = editor.AddChoice();
        missing.Text = fixture.Create<Paragraph>().Text;
        var complete = editor.AddChoice();
        complete.Text = fixture.Create<Paragraph>().Text;
        complete.Target = entry.Id;
        (await editor.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        editor.MoveChoiceDown(missing);

        missing.TargetError.Should().NotBeEmpty();
        complete.TargetError.Should().BeEmpty();
    }

    [Fact]
    public async Task Failed_save_keeps_prose_and_exposes_the_relevant_field_errors()
    {
        var fixture = new EditorFixture();
        var editor = fixture.Create<EntryEditorViewModel>();
        var prose = fixture.Create<Paragraph>().Text;
        editor.Prose = prose;

        (await editor.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        editor.Prose.Should().Be(prose);
        editor.ChapterError.Should().Be(new BlankEntryMetadata(nameof(EntryDraftIdentity.Chapter)).Message);
        editor.Chapter = fixture.Create<ChapterId>().Value;
        editor.ChapterError.Should().BeEmpty();
    }
}
