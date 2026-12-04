using FluentAssertions;
using Gamebook.Editor.Entries.Mentions;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Entries.Mentions;

public partial class MentionCompletionTests
{
    public sealed class Insert : MentionCompletionTests
    {
        [Fact]
        public void Should_ReplaceOnlyTheMentionQuery_When_InsertingAMultiwordName()
        {
            var fixture = new GamebookFixture();
            var query = fixture.Data.Name.FirstName();
            var name = query + " " + fixture.Data.Name.LastName();
            var prefix = fixture.Data.Lorem.Word() + " ";
            var suffix = " " + fixture.Data.Lorem.Sentence();
            var text = prefix + "@" + query + suffix;
            var caret = prefix.Length + "@".Length + query.Length;
            var span = MentionCompletion.Find(text, caret).Match(value => value, () => throw new InvalidOperationException());

            var inserted = MentionCompletion.Insert(text, span, name);

            span.Query.Should().Be(query);
            inserted.Text.Should().Be(prefix + $"@[{name}]" + suffix);
            inserted.CaretIndex.Should().Be(prefix.Length + $"@[{name}]".Length);
        }
    }
}
