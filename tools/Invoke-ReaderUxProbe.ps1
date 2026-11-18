#Requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$ManifestPath,
    [Parameter(Mandatory)][string]$ArtifactsPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
public static class GamebookUxNative {
    private const uint MouseLeftDown = 0x0002;
    private const uint MouseLeftUp = 0x0004;
    private delegate bool EnumWindowCallback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr window, int x, int y, int width, int height, bool repaint);
    public static void RevealOwnedApplicationWindow(uint process) {
        EnumWindows((window, parameter) => {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner == process) {
                var title = new StringBuilder(256);
                GetWindowText(window, title, title.Capacity);
                if (title.ToString().Contains("Gamebook")) ShowWindow(window, 9);
            }
            return true;
        }, IntPtr.Zero);
    }
    public static void ClickAt(int x, int y) {
        SetCursorPos(x, y);
        mouse_event(MouseLeftDown, 0, 0, 0, UIntPtr.Zero);
        mouse_event(MouseLeftUp, 0, 0, 0, UIntPtr.Zero);
    }
    public static int[] CountColors(Bitmap bitmap, int[] colors) {
        var counts = new int[colors.Length];
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++) {
                var rgb = bitmap.GetPixel(x, y).ToArgb() & 0xFFFFFF;
                for (var index = 0; index < colors.Length; index++)
                    if (rgb == colors[index]) counts[index]++;
            }
        return counts;
    }
}
'@

$repositoryPath = Split-Path $PSScriptRoot -Parent
$manifestFullPath = (Resolve-Path -LiteralPath $ManifestPath).Path
$fixtureRoot = Split-Path $manifestFullPath -Parent
$artifactRoot = [IO.Path]::GetFullPath($ArtifactsPath)
if (Test-Path -LiteralPath $artifactRoot) { throw 'Use a new artifact directory; existing evidence is never overwritten.' }
New-Item -ItemType Directory -Path $artifactRoot | Out-Null
$manifest = Get-Content -LiteralPath $manifestFullPath -Raw | ConvertFrom-Json
$owned = New-Object 'Collections.Generic.List[object]'
$steps = New-Object 'Collections.Generic.List[object]'
$clock = [Diagnostics.Stopwatch]::StartNew()
$failure = $null

function Assert-Probe([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Test-Budget {
    if ($clock.Elapsed.TotalSeconds -gt 170) { throw 'Native probe exceeded its internal time budget.' }
    foreach ($process in $owned) {
        $process.Refresh()
        if (-not $process.HasExited -and $process.PrivateMemorySize64 -gt 512MB) { throw "Native process $($process.Id) exceeded 512 MB." }
    }
}

function Record-Step([string]$Name, $Evidence) {
    Test-Budget
    $steps.Add([pscustomobject]@{ name = $Name; evidence = $Evidence; elapsedSeconds = [Math]::Round($clock.Elapsed.TotalSeconds, 2) })
    Write-Output $Name
}

function Wait-Probe([scriptblock]$Read, [string]$Description) {
    $wait = [Diagnostics.Stopwatch]::StartNew()
    do {
        Test-Budget
        try { $value = & $Read }
        catch [System.Windows.Automation.ElementNotAvailableException] { $value = $null }
        if ($null -ne $value -and $value -ne $false) { return $value }
        Start-Sleep -Milliseconds 100
    } while ($wait.Elapsed.TotalSeconds -lt 15)
    throw "Timed out: $Description"
}

function Get-Windows([int]$ProcessId) {
    $condition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $ProcessId)
    $windowType = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)
    $ownedWindow = New-Object System.Windows.Automation.AndCondition($condition, $windowType)
    foreach ($root in [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $condition)) {
        $root
        foreach ($child in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $ownedWindow)) { $child }
    }
}

function Find-Window([int]$ProcessId, [string]$NamePattern) {
    return @(Get-Windows $ProcessId | Where-Object { $_.Current.Name -like $NamePattern }) | Select-Object -First 1
}

function Find-Element($Root, [string]$Name, $ControlType) {
    $nameCondition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $Name)
    if ($null -eq $ControlType) { return $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $nameCondition) }
    $typeCondition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $ControlType)
    $condition = New-Object System.Windows.Automation.AndCondition($nameCondition, $typeCondition)
    return $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Find-Button($Root, [string]$Name) {
    return Find-Element $Root $Name ([System.Windows.Automation.ControlType]::Button)
}

function Invoke-Button($Root, [string]$Name) {
    $button = Wait-Probe {
        $candidate = Find-Button $Root $Name
        if ($null -ne $candidate -and $candidate.Current.IsEnabled) { $candidate }
    } "enabled button $Name"
    $pattern = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
}

function Focus-OwnedWindow($Window) {
    $windowHandle = [IntPtr]$Window.Current.NativeWindowHandle
    [void][GamebookUxNative]::SetForegroundWindow($windowHandle)
    Start-Sleep -Milliseconds 100
    [uint32]$foregroundProcess = 0
    [void][GamebookUxNative]::GetWindowThreadProcessId([GamebookUxNative]::GetForegroundWindow(), [ref]$foregroundProcess)
    Assert-Probe ($foregroundProcess -eq $Window.Current.ProcessId) 'Refusing keyboard input: foreground window is not owned by this probe.'
}

function Set-Value($Root, [string]$Name, [string]$Value) {
    $element = Wait-Probe { Find-Element $Root $Name ([System.Windows.Automation.ControlType]::Edit) } "input $Name"
    $pattern = $element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $pattern.SetValue($Value)
}

function Click-OwnedElement($Root, $Element) {
    Focus-OwnedWindow $Root
    Assert-Probe ($Element.Current.ProcessId -eq $Root.Current.ProcessId) 'Click target does not belong to the probe app.'
    $point = $Element.GetClickablePoint()
    Assert-Probe ($Root.Current.BoundingRectangle.Contains($point)) 'Click target is outside the owned window.'
    [GamebookUxNative]::ClickAt([int]$point.X, [int]$point.Y)
    Start-Sleep -Milliseconds 200
}

function Resize-Window($Window, [int]$Width, [int]$Height) {
    $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    [void][GamebookUxNative]::MoveWindow([IntPtr]$Window.Current.NativeWindowHandle, $area.X + 16, $area.Y + 16, $Width, $Height, $true)
    Start-Sleep -Milliseconds 200
}

function Save-Screenshot($Window, [string]$Name, $Characters) {
    Focus-OwnedWindow $Window
    $bounds = $Window.Current.BoundingRectangle
    $bitmap = New-Object System.Drawing.Bitmap([int]$bounds.Width, [int]$bounds.Height)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen([int]$bounds.X, [int]$bounds.Y, 0, 0, $bitmap.Size)
        $path = Join-Path $artifactRoot ($Name + '.png')
        $bitmap.Save($path, [Drawing.Imaging.ImageFormat]::Png)
        $evidence = [ordered]@{ screenshot = $path; width = $bounds.Width; height = $bounds.Height; dpi = [GamebookUxNative]::GetDpiForWindow([IntPtr]$Window.Current.NativeWindowHandle) }
        if ($null -ne $Characters) {
            $colors = @($Characters | ForEach-Object { [Convert]::ToInt32($_.color.TrimStart('#'), 16) })
            $counts = [GamebookUxNative]::CountColors($bitmap, $colors)
            $evidence.colorPixels = @($counts)
            Assert-Probe (@($counts | Where-Object { $_ -eq 0 }).Count -eq 0) "Saved character colours were not visible in $Name. Counts: $counts"
        }
        Record-Step $Name $evidence
    }
    finally { $graphics.Dispose(); $bitmap.Dispose() }
}

function Start-ProbeApp([string]$Project, [string]$Book, [string]$Role) {
    $bookPath = [IO.Path]::GetFullPath($Book)
    Assert-Probe ($bookPath.StartsWith($fixtureRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) 'Input book must belong to the generated fixture directory.'
    $source = Join-Path $repositoryPath ("bin/$Project/Debug/net10.0")
    $destination = Join-Path $artifactRoot $Role
    Assert-Probe (-not (Test-Path -LiteralPath $destination)) 'Each application role must use its own new output directory.'
    New-Item -ItemType Directory -Path $destination | Out-Null
    Get-ChildItem -LiteralPath $source | Where-Object Name -ne 'data' | Copy-Item -Destination $destination -Recurse
    $data = Join-Path $destination 'data'
    New-Item -ItemType Directory -Path $data | Out-Null
    $copyBook = Join-Path $data 'gamebook.db'
    Copy-Item -LiteralPath $bookPath -Destination $copyBook
    $process = Start-Process -FilePath (Join-Path $destination ($Project + '.exe')) -WorkingDirectory $destination -WindowStyle Hidden -PassThru
    $owned.Add($process)
    return [pscustomobject]@{ process = $process; book = $copyBook }
}

function Get-ReaderRoot($App) {
    return Wait-Probe { Find-Window $App.process.Id '*Gamebook Reader*' } 'reader window'
}

function Start-Reading($App) {
    $picker = Wait-Probe {
        [GamebookUxNative]::RevealOwnedApplicationWindow($App.process.Id)
        Find-Window $App.process.Id 'Choose starting entry'
    } 'starting-entry picker'
    Set-Value $picker 'Search starting entries' $manifest.opening.code
    $startingEntry = Wait-Probe {
        $itemType = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
        $results = $picker.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemType)
        if ($results.Count -eq 1) { $results[0] }
    } 'unique starting-entry search result'
    Click-OwnedElement $picker $startingEntry
    Invoke-Button $picker 'Start reading'
    return Get-ReaderRoot $App
}

function Reader-Scroll($Root, [double]$Percent) {
    $reading = Find-Element $Root 'Story reading area' $null
    $pattern = $reading.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
    if ($pattern.Current.VerticallyScrollable) { $pattern.SetScrollPercent(-1, $Percent) }
    Start-Sleep -Milliseconds 150
}

function Invoke-Choice($Root, [string]$Text) {
    $button = Wait-Probe { Find-Button $Root $Text } 'story choice'
    $scrollItem = $null
    if ($button.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern, [ref]$scrollItem)) { $scrollItem.ScrollIntoView() }
    $button.SetFocus()
    Start-Sleep -Milliseconds 100
    Invoke-Button $Root $Text
    Start-Sleep -Milliseconds 200
}

function Open-FilePicker($Root, [int]$ProcessId) {
    Focus-OwnedWindow $Root
    [System.Windows.Forms.SendKeys]::SendWait('^o')
    return Wait-Probe { @(Get-Windows $ProcessId | Where-Object { $_.Current.ClassName -eq '#32770' }) | Select-Object -First 1 } 'native book picker'
}

function Select-Book($Root, [int]$ProcessId, [string]$Path) {
    $selectedPath = [IO.Path]::GetFullPath($Path)
    $isFixture = $selectedPath.StartsWith($fixtureRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)
    $isCopy = $selectedPath.StartsWith($artifactRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)
    Assert-Probe ($isFixture -or $isCopy) 'Only isolated probe books may be selected.'
    $picker = Open-FilePicker $Root $ProcessId
    Focus-OwnedWindow $picker
    [System.Windows.Forms.SendKeys]::SendWait('%n')
    Start-Sleep -Milliseconds 100
    $focused = [System.Windows.Automation.AutomationElement]::FocusedElement
    Assert-Probe ($focused.Current.ProcessId -eq $ProcessId -and $focused.Current.AutomationId -eq '1148') 'Filename field focus was not verified; no path was typed.'
    Assert-Probe ($selectedPath -notmatch '[+^%~(){}]') 'Fixture path contains SendKeys metacharacters.'
    [System.Windows.Forms.SendKeys]::SendWait('^a')
    [System.Windows.Forms.SendKeys]::SendWait($selectedPath)
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    Start-Sleep -Milliseconds 300
}

try {
    $reader = Start-ProbeApp 'Gamebook.Desktop' $manifest.firstBook 'reader'
    $root = Start-Reading $reader
    Resize-Window $root 960 640
    Reader-Scroll $root 0
    Save-Screenshot $root 'reader-opening-colours' $manifest.firstCharacters
    Reader-Scroll $root 100
    $lastChoice = Find-Button $root $manifest.opening.choices[-1].text
    Assert-Probe (-not $lastChoice.Current.IsOffscreen) 'The twentieth choice is not reachable by scrolling.'
    Save-Screenshot $root 'reader-twenty-choices' $null
    Invoke-Choice $root $manifest.opening.choices[0].text
    $branchParagraph = Find-Element $root $manifest.branch.paragraph $null
    Assert-Probe ($null -ne $branchParagraph -and -not $branchParagraph.Current.IsOffscreen) 'Navigation skipped the beginning of the new passage.'
    Invoke-Button $root 'Back'
    Invoke-Button $root 'Forward'
    Invoke-Choice $root $manifest.branch.choices[0].text
    Record-Step 'reader-history-and-cycle' 'Back, Forward and a repeated opening occurrence remained navigable.'
    Invoke-Button $root 'Restart story'
    $confirmation = Wait-Probe { Find-Window $reader.process.Id 'Restart reader' } 'restart confirmation'
    Invoke-Button $confirmation 'Cancel'
    Assert-Probe (Find-Button $root 'Back').Current.IsEnabled 'Cancelling restart lost reading history.'
    Invoke-Button $root 'Restart story'
    $confirmation = Wait-Probe { Find-Window $reader.process.Id 'Restart reader' } 'restart confirmation'
    Invoke-Button $confirmation 'Restart'
    [void](Wait-Probe { -not (Find-Button $root 'Back').Current.IsEnabled } 'restart reset')
    Invoke-Choice $root $manifest.opening.choices[1].text
    $ending = Find-Element $root 'The story ends here.' $null
    Assert-Probe ($null -ne $ending -and -not $ending.Current.IsOffscreen) 'Ending feedback is not visible.'
    Record-Step 'reader-ending-and-restart' 'Restart confirmed/cancelled correctly; ending feedback was visible.'
    $picker = Open-FilePicker $root $reader.process.Id
    Focus-OwnedWindow $picker
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    [void](Wait-Probe { (Find-Button $root 'Back').Current.IsEnabled } 'existing history after Open cancellation')
    Select-Book $root $reader.process.Id $manifest.invalidBook
    $readerErrorWindow = Wait-Probe { Find-Window $reader.process.Id 'Reader error' } 'invalid-book message'
    Invoke-Button $readerErrorWindow 'OK'
    [void](Wait-Probe { (Find-Button $root 'Back').Current.IsEnabled } 'existing history after invalid-book rejection')
    Record-Step 'reader-open-cancel-and-rejection' 'Cancel and invalid SQLite retained the existing history.'
    Select-Book $root $reader.process.Id $manifest.secondBook
    $root = Wait-Probe { Find-Window $reader.process.Id 'second-book.db*' } 'replacement book identity'
    Resize-Window $root 960 640
    Reader-Scroll $root 0
    Save-Screenshot $root 'reader-second-book-colours' $manifest.secondCharacters
    Resize-Window $root 640 480
    Reader-Scroll $root 100
    Save-Screenshot $root 'reader-small-window' $null

    $editor = Start-ProbeApp 'Gamebook.Editor' $manifest.firstBook 'editor'
    $editorRoot = Wait-Probe { Find-Window $editor.process.Id '*Gamebook Editor*' } 'editor window'
    Resize-Window $editorRoot 960 640
    Set-Value $editorRoot 'Search entries or prose' $manifest.opening.code
    $match = Wait-Probe {
        $results = Find-Element $editorRoot 'Matching entries' $null
        if ($null -ne $results) {
            $items = $results.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
            if ($items.Count -eq 1) { $items[0] }
        }
    } 'unique editor search result'
    Click-OwnedElement $editorRoot $match
    Save-Screenshot $editorRoot 'editor-selected-entry' $null
    [void](Wait-Probe {
        $storyInput = Find-Element $editorRoot 'Story text' ([System.Windows.Automation.ControlType]::Edit)
        $null -ne $storyInput -and $storyInput.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value.StartsWith($manifest.opening.paragraph, [StringComparison]::Ordinal)
    } 'loaded editor entry')
    $prose = Find-Element $editorRoot 'Story text' ([System.Windows.Automation.ControlType]::Edit)
    $originalProse = $prose.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
    $draftProse = $originalProse + "`r`n`r`n" + $manifest.ending.paragraph
    Set-Value $editorRoot 'Story text' $draftProse
    Invoke-Button $editorRoot 'New entry'
    $draftDecision = Wait-Probe { Find-Window $editor.process.Id '*Unsaved*' } 'unsaved draft protection'
    Invoke-Button $draftDecision 'Cancel'
    $retainedProse = $prose.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
    Assert-Probe ($retainedProse.Replace("`r`n", "`n") -eq $draftProse.Replace("`r`n", "`n")) 'Cancelling navigation lost the editor draft.'
    Invoke-Button $editorRoot 'Save entry'
    [void](Wait-Probe {
        -not (Find-Button $editorRoot 'Save entry').Current.IsEnabled -and (Find-Button $editorRoot 'Preview entry').Current.IsEnabled
    } 'saved editor draft')
    Record-Step 'editor-draft-protection-and-save' 'Cancel retained unsaved prose and the isolated draft then saved successfully.'
    Invoke-Button $editorRoot 'Playtest from here'
    $playtest = Wait-Probe { Find-Window $editor.process.Id '*Playtest*' } 'saved editor playtest'
    Save-Screenshot $playtest 'editor-playtest-colours' $manifest.firstCharacters
    Invoke-Button $playtest 'Close'
    Invoke-Button $editorRoot 'Preview entry'
    $preview = Wait-Probe { Find-Window $editor.process.Id 'Draft preview*' } 'editor preview'
    Save-Screenshot $preview 'editor-preview-colours' $manifest.firstCharacters
    Invoke-Button $preview $manifest.firstCharacters[1].name
    [void](Wait-Probe { Find-Element $editorRoot 'Character colour hex' $null } 'character detail navigation')
    Invoke-Button $editorRoot 'Delete character'
    $delete = Wait-Probe { Find-Window $editor.process.Id 'Delete character' } 'shared editor confirmation'
    Invoke-Button $delete 'Cancel'
    Select-Book $root $reader.process.Id $editor.book
    $root = Wait-Probe { Find-Window $reader.process.Id 'gamebook.db*' } 'reader opened editor book'
    Resize-Window $root 960 640
    Reader-Scroll $root 0
    Save-Screenshot $root 'reader-editor-book-before-colour-save' $manifest.firstCharacters
    Set-Value $editorRoot 'Character colour hex' $manifest.secondCharacters[1].color
    Invoke-Button $editorRoot 'Apply colour'
    [void](Wait-Probe {
        $name = Find-Element $editorRoot 'Character name' $null
        $revert = Find-Button $editorRoot 'Revert colour'
        $name.Current.IsEnabled -and -not $revert.Current.IsEnabled
    } 'saved editor colour')
    Record-Step 'editor-shared-dialog-and-character-navigation' 'Preview mention opened character detail; delete cancellation retained it; saved a new colour in the isolated book.'
    $savedCharacters = @($manifest.firstCharacters)
    $savedCharacters[1] = $manifest.secondCharacters[1]
    Invoke-Button $root 'Restart story'
    $confirmation = Wait-Probe { Find-Window $reader.process.Id 'Restart reader' } 'restart with saved palette'
    Invoke-Button $confirmation 'Restart'
    [void](Wait-Probe { (Find-Button $root 'Restart story').Current.IsEnabled } 'reader restart and palette refresh')
    Reader-Scroll $root 0
    Save-Screenshot $root 'reader-restarted-saved-colour' $savedCharacters

    $broken = Start-ProbeApp 'Gamebook.Desktop' $manifest.brokenBook 'missing-target-reader'
    $brokenRoot = Start-Reading $broken
    Resize-Window $brokenRoot 960 640
    Invoke-Choice $brokenRoot $manifest.opening.choices[0].text
    $readerErrorWindow = Wait-Probe { Find-Window $broken.process.Id 'Reader error' } 'missing-target error'
    Invoke-Button $readerErrorWindow 'OK'
    [void](Wait-Probe {
        $retained = Find-Element $brokenRoot 'This choice could not be opened. Your reading path is unchanged. You can try another action or open another book.' $null
        $null -ne $retained -and -not $retained.Current.IsOffscreen
    } 'visible missing-target recovery feedback')
    Save-Screenshot $brokenRoot 'reader-missing-target-recovery' $null
    Record-Step 'native-journeys-complete' 'Isolated reader/editor journeys completed without changing OS theme, DPI or clipboard.'
}
catch {
    $failure = $_.ToString()
    foreach ($process in $owned) {
        if (-not $process.HasExited) {
            $windows = @(Get-Windows $process.Id | ForEach-Object { $_.Current.Name })
            $steps.Add([pscustomobject]@{ name = 'failure-window-diagnostic'; evidence = $windows })
        }
    }
    Write-Error $failure -ErrorAction Continue
}
finally {
    foreach ($process in $owned) {
        $process.Refresh()
        if (-not $process.HasExited) {
            [void]$process.CloseMainWindow()
            if (-not $process.WaitForExit(5000)) { $process.Kill(); $process.WaitForExit() }
        }
    }
    [pscustomobject]@{ failure = $failure; steps = @($steps.ToArray()); workingArea = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea.ToString() } |
        ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $artifactRoot 'evidence.json') -Encoding UTF8
    Write-Output "Evidence: $artifactRoot"
}
if ($null -ne $failure) { exit 1 }
