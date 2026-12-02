using System.Collections.Immutable;
using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.ViewModels;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using GameBook.Testing.Common;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests;

public sealed class ReaderStartPickerTests
{
    [Fact]
    public void Should_FilterEntriesIgnoringCaseAndClearASelectionHiddenBySearch()
    {
        var fixture = new GamebookFixture();
        var identities = fixture.CreateMany<EntryId>().ToImmutableArray();
        var picker = EntryPickerViewModel.Create(identities, Option<EntryId>.Some(identities.Last()), NullLogger<EntryPickerViewModel>.Instance);
        picker.SelectedEntryId.Should().Be(identities.Last());
        picker.SearchText = identities.First().Code.Value.ToUpperInvariant();
        picker.FilteredOptions.Should().ContainSingle().Which.EntryId.Should().Be(identities.First());
        picker.SelectedOption.Should().BeNull();
        picker.CanConfirm.Should().BeFalse();
        picker.SearchText = string.Empty;
        picker.FilteredOptions.Should().HaveCount(identities.Length);
        picker.SelectedOption.Should().BeNull();
        picker.CanConfirm.Should().BeFalse();
    }

    [Fact]
    public void Should_ExplainWhyReadingCannotStart_When_TheBookIsEmptyOrSearchFindsNoEntries()
    {
        var fixture = new GamebookFixture();
        var empty = EntryPickerViewModel.Create([], Option<EntryId>.None(), NullLogger<EntryPickerViewModel>.Instance);
        empty.HasNoMatches.Should().BeTrue();
        empty.CanConfirm.Should().BeFalse();
        empty.EmptyMessage.Should().Be("This book has no entries.");
        var picker = EntryPickerViewModel.Create([fixture.Create<EntryId>()], Option<EntryId>.None(), NullLogger<EntryPickerViewModel>.Instance);
        picker.SearchText = fixture.Create<Guid>().ToString();
        picker.HasNoMatches.Should().BeTrue();
        picker.EmptyMessage.Should().Be("No entries match your search.");
        picker.CanConfirm.Should().BeFalse();
    }

    [Fact]
    public void Should_SelectTheFirstEntry_When_TheConfiguredStartIsMissing()
    {
        var fixture = new GamebookFixture();
        var identities = fixture.CreateMany<EntryId>().ToImmutableArray();
        var picker = EntryPickerViewModel.Create(identities, Option<EntryId>.Some(fixture.Create<EntryId>()), NullLogger<EntryPickerViewModel>.Instance);
        picker.SelectedEntryId.Should().Be(identities.First());
        picker.CanConfirm.Should().BeTrue();
    }
}
