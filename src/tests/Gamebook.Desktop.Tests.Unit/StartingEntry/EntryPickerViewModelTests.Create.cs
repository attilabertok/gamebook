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
    public sealed class Create : EntryPickerViewModelTests
    {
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
}
