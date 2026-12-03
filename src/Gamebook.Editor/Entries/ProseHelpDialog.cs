using Gamebook.UI.Dialogs;

namespace Gamebook.Editor.Entries;

public sealed class ProseHelpDialog : MessageDialog
{
    public ProseHelpDialog()
    {
        Configure(new MessageRequest(
            "Story text help",
            "Use [Name]: dialogue for a speaker, or type @ to mention a character. Manage names and colours in Characters. Separate paragraphs with a blank line.",
            "Close"));
    }
}
