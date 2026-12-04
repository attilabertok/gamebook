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
    public sealed class EmptyMessage : EntryPickerViewModelTests
    {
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
    }
}
