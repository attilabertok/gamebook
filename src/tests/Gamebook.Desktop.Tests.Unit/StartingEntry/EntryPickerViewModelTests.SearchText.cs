using System.Collections.Immutable;
using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Testing.Common;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests.Unit.StartingEntry;

public partial class EntryPickerViewModelTests
{
    public sealed class SearchText : EntryPickerViewModelTests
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
    }
}
