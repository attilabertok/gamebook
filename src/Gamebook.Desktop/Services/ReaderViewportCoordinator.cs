using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Gamebook.Desktop.ViewModels;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.UI;

namespace Gamebook.Desktop.Services;

internal sealed class ReaderViewportCoordinator : IDisposable
{
    private readonly Window window;
    private readonly MainWindowViewModel model;
    private readonly ReaderActions actions;
    private readonly IWindowOperationLifetime lifetime;
    private readonly ScrollViewer scroll;
    private readonly ItemsControl story;
    private readonly ItemsControl choices;
    private readonly Control feedbackAnchor;
    private ReaderViewportHistory history = ReaderViewportHistory.Empty;
    private long requestRevision;
    private long interactionRevision;
    private bool disposed;

    public ReaderViewportCoordinator(Window window, MainWindowViewModel model, ReaderActions actions, IWindowOperationLifetime lifetime)
    {
        this.window = window;
        this.model = model;
        this.actions = actions;
        this.lifetime = lifetime;
        scroll = window.FindControl<ScrollViewer>("ReadingScrollViewer")!;
        story = window.FindControl<ItemsControl>("StoryItemsControl")!;
        choices = window.FindControl<ItemsControl>("CurrentChoicesControl")!;
        feedbackAnchor = window.FindControl<Control>("CurrentPassageFeedbackAnchor")!;
        actions.NavigationStarted += CaptureBeforeNavigation;
        actions.NavigationFinished += CompleteNavigation;
        window.Opened += AlignPreparedBook;
        window.AddHandler(InputElement.KeyDownEvent, OnManualReadingKey, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.PointerWheelChangedEvent, OnManualPointer, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.PointerPressedEvent, OnManualPointer, RoutingStrategies.Tunnel);
    }

    public void Dispose()
    {
        disposed = true;
        requestRevision++;
        actions.NavigationStarted -= CaptureBeforeNavigation;
        actions.NavigationFinished -= CompleteNavigation;
        window.Opened -= AlignPreparedBook;
        window.RemoveHandler(InputElement.KeyDownEvent, OnManualReadingKey);
        window.RemoveHandler(InputElement.PointerWheelChangedEvent, OnManualPointer);
        window.RemoveHandler(InputElement.PointerPressedEvent, OnManualPointer);
        history = ReaderViewportHistory.Empty;
    }

    private static bool IsManualReadingKey(Key key) =>
        key is Key.Home or Key.End or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Tab or Key.Space;

    private void CaptureBeforeNavigation(ReaderNavigationStarted navigation)
    {
        requestRevision++;
        history = history.Remember(navigation.Before, new ReaderViewportSnapshot(scroll.Offset, FocusedChoiceIndex()));
    }

    private void CompleteNavigation(ReaderNavigationFinished navigation)
    {
        var saved = history.Find(navigation.After);
        var decision = ReaderViewportPolicy.Decide(new ReaderViewportTransition(
            navigation.Kind, navigation.Outcome, navigation.Before, navigation.After, saved, model.StoryPresentation.CurrentPassageStartIndex));
        history = history.Prune(model.ReachableReadingFrames);
        QueueDecision(navigation.After, decision);
    }

    private void AlignPreparedBook(object? sender, EventArgs args)
    {
        window.Opened -= AlignPreparedBook;
        if (model.HasStarted)
        {
            QueueDecision(model.CurrentReadingFrame, new ReaderViewportDecision(
                ReaderViewportIntent.RevealCurrentPassage, Option<ReaderViewportSnapshot>.None(), model.StoryPresentation.CurrentPassageStartIndex));
        }
    }

    private void QueueDecision(ReadingFrame expectedFrame, ReaderViewportDecision decision)
    {
        var expectedRequest = ++requestRevision;
        var expectedInteraction = interactionRevision;
        Dispatcher.UIThread.Post(
            () =>
            {
                if (!CanApply(expectedFrame, expectedRequest, expectedInteraction))
                {
                    return;
                }

                window.UpdateLayout();
                ApplyDecision(decision);
            },
            DispatcherPriority.Loaded);
    }

    private bool CanApply(ReadingFrame expectedFrame, long expectedRequest, long expectedInteraction) =>
        !disposed && !lifetime.IsShutdownRequested && window.IsVisible
        && expectedRequest == requestRevision && expectedInteraction == interactionRevision
        && model.CurrentReadingFrame.Equals(expectedFrame);

    private void ApplyDecision(ReaderViewportDecision decision)
    {
        switch (decision.Intent)
        {
            case ReaderViewportIntent.Keep:
                _ = decision.Saved.Match(snapshot => scroll.Offset = snapshot.Offset, () => scroll.Offset);
                break;
            case ReaderViewportIntent.RestoreOffset:
                _ = decision.Saved.Match(RestorePosition, () => false);
                break;
            case ReaderViewportIntent.RevealCurrentPassage:
                RevealPassage(decision.CurrentPassageStartIndex);
                break;
        }
    }

    private void RevealPassage(Option<int> startIndex)
    {
        var target = startIndex.Match(index => story.ContainerFromIndex(index), () => feedbackAnchor);
        if (target is not null && scroll.Content is Visual content && target.TranslatePoint(default, content) is { } position)
        {
            scroll.Focus();
            scroll.Offset = new Vector(0, Math.Max(0, position.Y));
        }
    }

    private bool RestorePosition(ReaderViewportSnapshot snapshot)
    {
        scroll.Offset = snapshot.Offset;
        window.UpdateLayout();
        var focus = snapshot.FocusedChoiceIndex.Match(index => ChoiceButtons().ElementAtOrDefault(index), () => null);
        if (focus is not null && IsInsideReadingViewport(focus))
        {
            focus.Focus();
        }
        else
        {
            scroll.Focus();
        }

        scroll.Offset = snapshot.Offset;
        return true;
    }

    private bool IsInsideReadingViewport(Control control) =>
        control.TranslatePoint(default, scroll) is { } position
        && position.Y >= 0 && position.Y + control.Bounds.Height <= scroll.Viewport.Height;

    private Option<int> FocusedChoiceIndex()
    {
        var focused = window.FocusManager?.GetFocusedElement();
        var index = Array.FindIndex(ChoiceButtons(), button => ReferenceEquals(button, focused));
        return index < 0 ? Option<int>.None() : Option<int>.Some(index);
    }

    private Button[] ChoiceButtons() => choices.GetVisualDescendants().OfType<Button>().ToArray();

    private void OnManualPointer(object? sender, PointerEventArgs args) => interactionRevision++;

    private void OnManualReadingKey(object? sender, KeyEventArgs args)
    {
        if (IsManualReadingKey(args.Key))
        {
            interactionRevision++;
        }
    }
}
