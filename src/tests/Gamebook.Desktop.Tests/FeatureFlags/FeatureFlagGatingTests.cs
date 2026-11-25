using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI;
using Gamebook.UI.FeatureFlags;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagGatingTests
{
    [AvaloniaTheory]
    [InlineData(null, false, 0)]
    [InlineData("true", true, 1)]
    public void Button_shortcut_and_programmatic_command_respect_the_flag(
        string? setting,
        bool visible,
        int callsPerRoute)
    {
        var calls = 0;
        var feature = new ExampleFeature(setting, _ =>
        {
            calls++;
            return Task.CompletedTask;
        });
        var button = new Button
        {
            Background = Brushes.Transparent,
            Content = "Open example",
            IsVisible = feature.IsVisible,
            Command = feature.OpenCommand,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        var panel = new Grid { Focusable = true, Children = { button } };
        var window = new Window { Content = panel, Width = 160, Height = 100 };
        window.Styles.Add(new FluentTheme());
        window.KeyBindings.Add(new KeyBinding { Gesture = new KeyGesture(Key.F8), Command = feature.OpenCommand });
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            using var frame = window.CaptureRenderedFrame();
            button.IsEffectivelyVisible.Should().Be(visible);
            feature.OpenCommand.CanExecute(null).Should().Be(visible);

            var centre = panel.TranslatePoint(new Point(panel.Bounds.Width / 2, panel.Bounds.Height / 2), window)!.Value;
            window.MouseMove(centre);
            window.MouseDown(centre, MouseButton.Left);
            window.MouseUp(centre, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            calls.Should().Be(callsPerRoute);

            panel.Focus().Should().BeTrue();
            window.KeyPress(Key.F8, RawInputModifiers.None, PhysicalKey.F8, null);
            window.KeyRelease(Key.F8, RawInputModifiers.None, PhysicalKey.F8, null);
            calls.Should().Be(2 * callsPerRoute);

            feature.OpenCommand.Execute(null);
            calls.Should().Be(3 * callsPerRoute);
        }
        finally
        {
            window.Close();
        }
    }

    [Theory]
    [InlineData(null, UiOperationOutcome.Cancelled, 0)]
    [InlineData("true", UiOperationOutcome.Completed, 1)]
    public async Task Direct_navigation_checks_the_flag_before_running_the_operation(
        string? setting,
        UiOperationOutcome expectedOutcome,
        int expectedCalls)
    {
        var calls = 0;
        var feature = new ExampleFeature(setting, _ =>
        {
            calls++;
            return Task.CompletedTask;
        });

        var outcome = await feature.OpenAsync(TestContext.Current.CancellationToken);

        outcome.Should().Be(expectedOutcome);
        calls.Should().Be(expectedCalls);
    }

    [Fact]
    public async Task Enabled_navigation_preserves_cancellation_without_presenting_an_error()
    {
        using var source = new CancellationTokenSource();
        var feature = new ExampleFeature("true", token =>
        {
            source.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });

        var outcome = await feature.OpenAsync(source.Token);

        outcome.Should().Be(UiOperationOutcome.Cancelled);
        feature.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Enabled_navigation_reports_an_operation_failure()
    {
        var message = new GamebookFixture().Data.Lorem.Sentence();
        var feature = new ExampleFeature("true", _ => throw new InvalidOperationException(message));

        var outcome = await feature.OpenAsync(TestContext.Current.CancellationToken);

        outcome.Should().Be(UiOperationOutcome.Failed);
        feature.Errors.Should().Equal(message);
    }

    private sealed class ExampleFeature
    {
        private const string Name = "EXAMPLE";

        private readonly UiOperationGuard guard;
        private readonly Func<CancellationToken, Task> navigate;

        public ExampleFeature(string? setting, Func<CancellationToken, Task> navigate)
        {
            var flags = FeatureFlagSnapshot.Create(
                [new FeatureFlagDefinition(Name)],
                key => key == $"GAMEBOOK_FEATURE_{Name}" ? setting : null);
            IsVisible = flags.IsEnabled(Name);
            this.navigate = navigate;
            guard = new UiOperationGuard(new FakeErrorDialogService(Errors));
            OpenCommand = new DelegateCommand(() => OpenAsync(TestContext.Current.CancellationToken), () => IsVisible);
        }

        public bool IsVisible { get; }

        public DelegateCommand OpenCommand { get; }

        public List<string> Errors { get; } = [];

        public Task<UiOperationOutcome> OpenAsync(CancellationToken ct) =>
            IsVisible
                ? guard.RunWithOutcomeAsync(navigate, cancellationToken: ct)
                : Task.FromResult(UiOperationOutcome.Cancelled);
    }
}
