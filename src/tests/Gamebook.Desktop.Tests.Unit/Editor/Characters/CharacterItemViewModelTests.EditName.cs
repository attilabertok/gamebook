using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using AutoFixture;
using FluentAssertions;
using Gamebook.Editor.Characters;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters;

public partial class CharacterItemViewModelTests
{
    public sealed class EditName(ITestOutputHelper output) : CharacterItemViewModelTests(output)
    {
        [Fact]
        public void Should_NormalizeANullEditNameAndNotifyOnlyOnChange()
        {
            var fixture = CreateFixture();
            var item = fixture.Create<CharacterItemViewModel>();
            var changes = ObserveChanges(item);
            var changing = new List<string?>();
            var namesBeforeChange = new List<string>();

            // Compile the same probe before and after this sealed type gains the optional interface.
            if ((object)item is INotifyPropertyChanging observable)
            {
                observable.PropertyChanging += (_, args) =>
                {
                    changing.Add(args.PropertyName);
                    namesBeforeChange.Add(item.EditName);
                };
            }

            item.EditName = null!;
            item.EditName.Should().BeEmpty();
            item.EditName = string.Empty;
            changes.Should().Equal(nameof(CharacterItemViewModel.EditName));
            Report("normalized-name", item, changes);
            Output.WriteLine("MVVM-PILOT-API:" + JsonSerializer.Serialize(new
            {
                BaseType = item.GetType().BaseType!.FullName,
                OriginalName = item.Name.Value,
                Interfaces = item.GetType().GetInterfaces().Select(type => type.FullName).Order().ToArray(),
                PublicMembers = item.GetType().GetMembers(BindingFlags.Public | BindingFlags.Instance).Select(member => member.ToString()).Order().ToArray(),
                PropertyChanging = changing,
                NamesBeforeChange = namesBeforeChange,
            }));
        }
    }
}
