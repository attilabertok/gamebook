using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Entries.Mentions;

namespace Gamebook.Editor.Entries;

public partial class EntryEditorView : UserControl
{
    private const int MaximumChoiceFocusRetries = 3;

    private Option<MentionCompletionSpan> mentionSpan;
    private TextPresenter? preeditPresenter;
    private bool choiceLayoutEnabled;
    private bool choiceLayoutInitialized = true;
    private long choiceAddRequestId;

    public EntryEditorView()
    {
        InitializeComponent();
        ProseBox.PropertyChanged += ProseBox_PropertyChanged;
        ProseBox.TemplateApplied += ProseBox_TemplateApplied;
        ProseBox.AddHandler(KeyDownEvent, ProseBox_KeyDown, RoutingStrategies.Tunnel);
        MentionList.AddHandler(KeyDownEvent, ProseBox_KeyDown, RoutingStrategies.Tunnel);
    }

    public event EventHandler<ChoiceDraftEventArgs>? TargetPickerRequested;

    public event EventHandler? ProseHelpRequested;

    public Func<IEnumerable<string>> CharacterNamesProvider { get; set; } = () => [];

    public void FocusEntryCode() => Dispatcher.UIThread.Post(() => CodeBox.Focus());

    public void FocusCreationField()
    {
        if (DataContext is not EntryEditorViewModel editor)
        {
            return;
        }

        var control = (Act: editor.Act, Chapter: editor.Chapter, Scene: editor.Scene) switch
        {
            var location when string.IsNullOrWhiteSpace(location.Act) => (Control)ActBox,
            var location when string.IsNullOrWhiteSpace(location.Chapter) => ChapterBox,
            var location when string.IsNullOrWhiteSpace(location.Scene) => SceneBox,
            _ => CodeBox,
        };
        Dispatcher.UIThread.Post(() => control.Focus());
    }

    public void FocusFirstError()
    {
        if (DataContext is not EntryEditorViewModel editor)
        {
            return;
        }

        var firstError = editor.FieldErrors.FirstOrDefault();
        var control = firstError?.FieldKey switch
        {
            "Act" => (Control)ActBox,
            "Chapter" => ChapterBox,
            "Scene" => SceneBox,
            "Code" => CodeBox,
            _ => ProseBox,
        };
        if (firstError is not null)
        {
            control = firstError.ChoiceIndex.Match(
                index => FindChoiceErrorControl(editor, index, firstError.FieldKey) ?? control,
                () => control);
        }

        Dispatcher.UIThread.Post(() =>
        {
            control.BringIntoView();
            control.Focus();
        });
    }

    internal bool IsChoiceLayoutEnabled() => choiceLayoutEnabled;

    internal void SetChoiceLayoutPending()
    {
        choiceLayoutInitialized = false;
        AddChoiceButton.IsEnabled = false;
    }

    internal void ConfigureChoiceLayout(bool enabled)
    {
        if (enabled && !choiceLayoutEnabled)
        {
            LegacyContent.Children.Remove(UpperContent);
            LegacyContent.Children.Remove(ChoicesHeading);
            LegacyContent.Children.Remove(ChoicesControl);
            LegacyContent.Children.Remove(AddChoiceButton);
            UpperContentPresenter.Content = UpperContent;
            ChoicesHeader.Children.Add(ChoicesHeading);
            ChoicesHeader.Children.Add(AddChoiceButton);
            ChoicesContentPresenter.Content = ChoicesControl;
        }

        choiceLayoutEnabled = enabled;
        choiceLayoutInitialized = true;
        AddChoiceButton.IsEnabled = true;
        LegacyLayoutHost.IsVisible = !enabled;
        ResponsiveLayoutHost.IsVisible = enabled;
    }

    private static bool IsChoiceControl(Control control, ChoiceDraftViewModel? choice, string name) =>
        ReferenceEquals(control.DataContext, choice) && control.Name == name;

    private static bool IsCaretOrSelectionChange(AvaloniaProperty property) =>
        property == TextBox.CaretIndexProperty || property == TextBox.SelectionStartProperty || property == TextBox.SelectionEndProperty;

    private void ResponsiveLayoutHost_SizeChanged(object? sender, SizeChangedEventArgs e) =>
        ChoiceListViewport.MaxHeight = Math.Max(0, (e.NewSize.Height / 2) - ChoicesHeader.Bounds.Height);

    private void LocationField_TemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (sender is AutoCompleteBox field)
        {
            var input = e.NameScope.Find<TextBox>("PART_TextBox");
            if (input is not null)
            {
                AutomationProperties.SetName(input, AutomationProperties.GetName(field));
            }
        }
    }

    private Control? FindChoiceErrorControl(EntryEditorViewModel editor, int index, string fieldKey)
    {
        var choice = editor.Choices.ElementAtOrDefault(index);
        var controlName = fieldKey == "Target" ? "ChoiceTargetButton" : "ChoiceTextBox";
        return this.GetVisualDescendants().OfType<Control>().FirstOrDefault(control => IsChoiceControl(control, choice, controlName));
    }

    private void ProseBox_TextChanged(object? sender, TextChangedEventArgs e) => Dispatcher.UIThread.Post(UpdateMentionSuggestions);

    private void ProseBox_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (IsCaretOrSelectionChange(e.Property))
        {
            UpdateMentionSuggestions();
        }
    }

    private void ProseBox_TemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (preeditPresenter is not null)
        {
            preeditPresenter.PropertyChanged -= PreeditPresenter_PropertyChanged;
        }

        preeditPresenter = e.NameScope.Find<TextPresenter>("PART_TextPresenter");
        if (preeditPresenter is not null)
        {
            preeditPresenter.PropertyChanged += PreeditPresenter_PropertyChanged;
        }
    }

    private void PreeditPresenter_PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextPresenter.PreeditTextProperty)
        {
            UpdateMentionSuggestions();
        }
    }

    private void UpdateMentionSuggestions()
    {
        if (TopLevel.GetTopLevel(this) is null)
        {
            return;
        }

        mentionSpan = MentionCompletion.Find(CaptureMentionSnapshot());
        var candidates = mentionSpan.Match(
            span => CharacterNamesProvider().Where(name => name.Contains(span.Query, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase).ToArray(),
            () => Array.Empty<string>());
        MentionList.ItemsSource = candidates;
        MentionList.SelectedIndex = candidates.Length > 0 ? 0 : -1;
        MentionSuggestions.IsVisible = candidates.Length > 0;
    }

    private void InsertMentionButton_Click(object? sender, RoutedEventArgs e)
    {
        ProseBox.Focus();
        ProseBox.SelectedText = "@";
        UpdateMentionSuggestions();
    }

    private void ProseHelpButton_Click(object? sender, RoutedEventArgs e) => ProseHelpRequested?.Invoke(this, EventArgs.Empty);

    private void ProseBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (!CanHandleMentionKey(e))
        {
            return;
        }

        if (!HasCurrentMentionContext())
        {
            MentionSuggestions.IsVisible = false;
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                MentionSuggestions.IsVisible = false;
                e.Handled = true;
                break;
            case Key.Down:
                MentionList.SelectedIndex = Math.Min(MentionList.SelectedIndex + 1, MentionList.ItemCount - 1);
                e.Handled = true;
                break;
            case Key.Up:
                MentionList.SelectedIndex = Math.Max(MentionList.SelectedIndex - 1, 0);
                e.Handled = true;
                break;
            case Key.Enter:
            case Key.Tab:
                e.Handled = InsertSelectedMention();
                break;
        }
    }

    private void MentionList_DoubleTapped(object? sender, RoutedEventArgs e) => _ = InsertSelectedMention();

    private bool InsertSelectedMention()
    {
        if (MentionList.SelectedItem is not string name)
        {
            return false;
        }

        var snapshot = CaptureMentionSnapshot();
        var insertion = mentionSpan.Bind(span => MentionCompletion.TryInsert(snapshot, span, name));
        return insertion.Match(
            changed =>
            {
                ProseBox.Text = changed.Text;
                ProseBox.CaretIndex = changed.CaretIndex;
                ProseBox.SelectionStart = changed.CaretIndex;
                ProseBox.SelectionEnd = changed.CaretIndex;
                ProseBox.Focus();
                MentionSuggestions.IsVisible = false;
                return true;
            },
            () => false);
    }

    private MentionEditorSnapshot CaptureMentionSnapshot() => new(
        ProseBox.Text ?? string.Empty,
        ProseBox.CaretIndex,
        ProseBox.SelectionStart,
        ProseBox.SelectionEnd,
        string.IsNullOrEmpty(preeditPresenter?.GetValue(TextPresenter.PreeditTextProperty)) ? TextCompositionState.Committed : TextCompositionState.Preedit);

    private bool CanHandleMentionKey(KeyEventArgs e) =>
        !e.Handled && e.KeyModifiers == KeyModifiers.None && MentionSuggestions.IsVisible;

    private bool HasCurrentMentionContext() => mentionSpan.Match(span => MentionCompletion.IsCurrent(CaptureMentionSnapshot(), span), () => false);

    private void AddChoiceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (choiceLayoutInitialized && DataContext is EntryEditorViewModel editor)
        {
            var choice = editor.AddChoice();
            var requestId = ++choiceAddRequestId;
            QueueChoiceFocus(editor, choice, requestId, choiceLayoutEnabled, 0);
        }
    }

    private void QueueChoiceFocus(
        EntryEditorViewModel editor,
        ChoiceDraftViewModel choice,
        long requestId,
        bool reveal,
        int retry)
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (requestId != choiceAddRequestId
                    || TopLevel.GetTopLevel(this) is null
                    || !ReferenceEquals(DataContext, editor)
                    || !editor.Choices.Contains(choice))
                {
                    return;
                }

                UpdateLayout();
                var textBox = this.GetVisualDescendants().OfType<TextBox>()
                    .FirstOrDefault(control => IsChoiceControl(control, choice, "ChoiceTextBox"));
                if (textBox is null)
                {
                    if (retry < MaximumChoiceFocusRetries)
                    {
                        QueueChoiceFocus(editor, choice, requestId, reveal, retry + 1);
                    }

                    return;
                }

                if (reveal)
                {
                    textBox.BringIntoView();
                }

                textBox.Focus();
            },
            DispatcherPriority.Background);
    }

    private void RemoveChoiceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor
            && (sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            editor.RemoveChoice(choice);
        }
    }

    private void MoveChoiceUpButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor
            && (sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            editor.MoveChoiceUp(choice);
        }
    }

    private void MoveChoiceDownButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor
            && (sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            editor.MoveChoiceDown(choice);
        }
    }

    private void ChooseTargetButton_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            TargetPickerRequested?.Invoke(this, new ChoiceDraftEventArgs(choice));
        }
    }

    private void OpenTargetButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor
            && (sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            editor.RequestTargetOpen(choice);
        }
    }
}
