using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.StartingEntry;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Entries;
using Gamebook.Testing.Common;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Component.Logging;

public sealed class EditorOperationLoggingTests
{
    [Fact]
    public async Task Saved_entries_emit_identifiers_and_counts_without_authored_content()
    {
        var fixture = CreateFixture();
        var logger = new RecordingLogger<LoggingEntryWriter>();
        fixture.Inject<ILogger<LoggingEntryWriter>>(logger);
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
        var logger = new RecordingLogger<LoggingEntryWriter>();
        fixture.Inject<ILogger<LoggingEntryWriter>>(logger);
        var model = fixture.Create<EntryEditorViewModel>();

        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        logger.Events.Should().ContainSingle(entry => entry.Level == LogLevel.Warning);
        logger.Events.Should().NotContain(entry => entry.Level >= LogLevel.Error);
        logger.Events.Single().Properties.Keys.Should().Contain("FailureKind");
    }

    [Fact]
    public async Task Only_a_successful_delete_records_the_fingerprinted_entry()
    {
        var fixture = CreateFixture();
        var entry = fixture.Create<Entry>();
        var store = new FakeGamebookStore();
        store.Replace(entry);
        fixture.Inject<IGamebookStore>(store);
        var logger = new RecordingLogger<LoggingEntryWriter>();
        fixture.Inject<ILogger<LoggingEntryWriter>>(logger);
        var writer = fixture.Create<IEntryWriter>();
        var token = TestContext.Current.CancellationToken;

        await writer.DeleteEntryAsync(entry.Id, token);
        await writer.DeleteEntryAsync(entry.Id, token);

        store.DeletedEntries.Should().Equal(entry.Id);
        var deletion = logger.Events.Should().ContainSingle().Which;
        deletion.EventId.Id.Should().Be(4003);
        deletion.Properties["EntryKey"].Should().Be(GameBook.Common.Logging.LogIdentifier.Fingerprint(entry.Id.Format()));
    }

    private static GamebookFixture CreateFixture()
    {
        var fixture = new GamebookFixture();
        fixture.Inject<IGamebookStore>(new FakeGamebookStore());
        fixture.Inject<IGamebookStartEntryStore>(new FakeStartEntryStore());
        fixture.Register<IEntryWriter>(() => fixture.Create<LoggingEntryWriter>());
        fixture.Customize<EntryEditorViewModel>(composer => composer.OmitAutoProperties());
        return fixture;
    }
}
