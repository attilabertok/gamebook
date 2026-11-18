using AutoFixture;
using FluentAssertions;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Desktop.Tests.Editor;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;
using GameBook.Testing.Common;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Logging;

public sealed class EditorOperationLoggingTests
{
    [Fact]
    public async Task Saved_entries_emit_identifiers_and_counts_without_authored_content()
    {
        var fixture = CreateFixture();
        var logger = new RecordingLogger<EntryEditorViewModel>();
        fixture.Inject<ILogger<EntryEditorViewModel>>(logger);
        var model = fixture.Create<EntryEditorViewModel>();
        var id = fixture.Create<EntryId>();
        model.Act = id.Act.Value;
        model.Chapter = id.Chapter.Value;
        model.Scene = id.Scene.Value;
        model.Code = id.Code.Value;
        model.Prose = fixture.Data.Lorem.Paragraph();

        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();

        var saved = logger.Events.Should().ContainSingle(entry => entry.Level == LogLevel.Information).Which;
        saved.Properties.Keys.Should().Contain("EntryKey").And.Contain("ParagraphCount").And.Contain("ChoiceCount");
        saved.Message.Should().NotContain(model.Prose).And.NotContain(id.Act.Value).And.NotContain(id.Code.Value);
    }

    [Fact]
    public async Task Expected_draft_validation_is_a_warning_without_an_error_or_payload()
    {
        var fixture = CreateFixture();
        var logger = new RecordingLogger<EntryEditorViewModel>();
        fixture.Inject<ILogger<EntryEditorViewModel>>(logger);
        var model = fixture.Create<EntryEditorViewModel>();

        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        logger.Events.Should().ContainSingle(entry => entry.Level == LogLevel.Warning);
        logger.Events.Should().NotContain(entry => entry.Level >= LogLevel.Error);
        logger.Events.Single().Properties.Keys.Should().Contain("FailureKind");
    }

    private static GamebookFixture CreateFixture()
    {
        var fixture = new GamebookFixture();
        fixture.Inject<IGamebookStore>(new FakeGamebookStore());
        fixture.Inject<IGamebookStartEntryStore>(new Gamebook.Desktop.Tests.Editor.FakeStartEntryStore());
        fixture.Customize<EntryEditorViewModel>(composer => composer.OmitAutoProperties());
        return fixture;
    }
}
