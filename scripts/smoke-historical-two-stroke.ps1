param([string]$Application = 'artifacts/stage15b-final-extracted/Dino2.Desktop.exe',
    [string]$Fixture = 'tests/Dino2.TwoStroke.Tests/Fixtures/ports-v4-transfer-historical-project.json',
    [string]$EvidenceDirectory)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. (Join-Path $PSScriptRoot 'native-file-dialog.ps1')
$repo = Split-Path -Parent $PSScriptRoot
$exe = if ([IO.Path]::IsPathRooted($Application)) { $Application } else { Join-Path $repo $Application }
$fixturePath = if ([IO.Path]::IsPathRooted($Fixture)) { $Fixture } else { Join-Path $repo $Fixture }
$output = if ($EvidenceDirectory) { [IO.Path]::GetFullPath($EvidenceDirectory) } else { Join-Path $repo ('artifacts/stage15b-final-smoke/' + [Guid]::NewGuid().ToString('N')) }
New-Item -ItemType Directory -Path $output -Force | Out-Null
$process = Start-Process -FilePath $exe -PassThru -WindowStyle Hidden
$descendants = [System.Windows.Automation.TreeScope]::Descendants
$elementType = [System.Windows.Automation.AutomationElement]

function Wait-For([scriptblock]$action, [string]$context, [int]$seconds = 22) {
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    do {
        $value = & $action
        if ($value) { return $value }
        Start-Sleep -Milliseconds 120
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out: $context"
}

function Find-Control($parent, [string]$id, [switch]$Label, $scope = $descendants) {
    $property = if ($Label) { $elementType::NameProperty } else { $elementType::AutomationIdProperty }
    $condition = [System.Windows.Automation.PropertyCondition]::new($property, $id)
    $parent.FindFirst($scope, $condition)
}

function Control([string]$id, [switch]$Label) {
    $control = Find-Control $root $id -Label:$Label
    if ($null -eq $control) { throw "Missing control $id" }
    return $control
}

function Click([string]$id, [switch]$Label) {
    $control = Wait-For {
        $candidate = Find-Control $root $id -Label:$Label
        if ($null -ne $candidate -and $candidate.Current.IsEnabled) { $candidate }
    } "enabled control $id"
    $control.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Select-Tab([string]$id) {
    (Control $id).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

function Edit([string]$label, [string]$value) {
    $nameMatch = [System.Windows.Automation.PropertyCondition]::new($elementType::NameProperty, $label)
    $editMatch = [System.Windows.Automation.PropertyCondition]::new(
        $elementType::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
    $filter = [System.Windows.Automation.AndCondition]::new($nameMatch, $editMatch)
    $edit = $root.FindFirst($descendants, $filter)
    if ($null -eq $edit) { throw "Missing editor $label" }
    $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
}

function Status([string]$prefix, [int]$seconds = 22) {
    try {
        Wait-For {
            $message = (Control 'Status').Current.Name
            if ($message.StartsWith($prefix)) { return $message }
        } $prefix $seconds
    } catch {
        throw "$($_.Exception.Message) · final status: $((Control 'Status').Current.Name)"
    }
}

function File-Dialog([string]$control, [string]$path, [switch]$Label) {
    Click $control -Label:$Label
    $dialog = Wait-For {
        $process.Refresh()
        foreach ($thread in $process.Threads) {
            foreach ($candidate in [DialogWindows]::Find([uint32]$thread.Id)) {
                $edit = [DialogWindows]::Child($candidate, 'Edit', 1001)
                if ($edit -ne [IntPtr]::Zero) { return $candidate }
            }
        }
    } "file picker $control"
    $edit = [DialogWindows]::Child($dialog, 'Edit', 1001)
    $null = Wait-For {
        [DialogWindows]::SetFilename($edit, $path)
        if ([DialogWindows]::Text($edit) -eq $path) { $true }
    } "file name entry $control"
    $confirm = [DialogWindows]::Child($dialog, 'Button', 1)
    if ($confirm -eq [IntPtr]::Zero) { throw 'Dialog has no acceptance button.' }
    [DialogWindows]::Confirm($dialog, $confirm)
}

try {
    $main = Wait-For {
        $process.Refresh()
        if ($process.HasExited) { throw 'Portable WPF failed to start.' }
        if ($process.MainWindowHandle -ne 0) { $process.MainWindowHandle }
    } '4T main window'
    $root = $elementType::FromHandle($main)
    Click 'TwoStrokeButton'
    $root = Wait-For {
        $process.Refresh()
        if ($process.HasExited) { throw 'Portable exited after selecting 2T.' }
        foreach ($thread in $process.Threads) {
            foreach ($window in [DialogWindows]::Find([uint32]$thread.Id, 'HwndWrapper')) {
                $candidate = $elementType::FromHandle($window)
                if ($null -ne $candidate -and $candidate.Current.Name -like 'Dino2*2T') { return $candidate }
            }
        }
    } '2T window'
    File-Dialog 'OpenTwoStroke' $fixturePath
    $message = Status 'Proyecto 2T recuperado' 55
    "opened_status=$message"
    if ($message -notmatch 'otra revisión|obsoleto') { throw 'Historical result was not identified as obsolete.' }
    $old=Join-Path $output 'historical-original.csv'
    File-Dialog 'ExportButton' $old
    $null=Wait-For { Test-Path -LiteralPath $old } 'cached CSV'
    $oldText = Get-Content -LiteralPath $old -Raw
    if ($oldText -notmatch 'ports-v4' -or $oldText -notmatch 'df850ec') { throw 'Historical export lost original operator/build provenance.' }
    $oldRow = (Get-Content -LiteralPath $old | Where-Object { $_ -match '^two-stroke-reed-expansion-isooctane-v1,5000,periodic' } | Select-Object -First 1).Split(',')
    if ([Math]::Abs([double]::Parse($oldRow[5], [Globalization.CultureInfo]::InvariantCulture) - 5064.68711367464) -gt 1e-8) { throw 'Original historical power was changed.' }
    Click 'KeepButton'
    $null=Status 'Curva original A conservada'
    Edit 'RPM paso' '1000'
    Click 'CalculateButton'
    "recalculated_status=$(Status 'Curva 2T: 1/1' 55)"
    $new=Join-Path $output 'current-with-historical-A.csv'
    File-Dialog 'ExportButton' $new
    $null=Wait-For { Test-Path -LiteralPath $new } 'new CSV'
    $comparison = [IO.Path]::ChangeExtension($new,'.ab.csv')
    if (Test-Path -LiteralPath $comparison) { throw 'Incompatible historical A was exported as a current A/B comparison.' }
    Click 'KeepButton'
    $null=Status 'Curva original A conservada'
    Edit 'RPM paso' '1'
    Click 'CalculateButton'
    $null=Status 'Curva 2T: 1/1' 55
    $current=Join-Path $output 'current-step-one.csv'
    File-Dialog 'ExportButton' $current
    $currentAb=[IO.Path]::ChangeExtension($current,'.ab.csv')
    $null=Wait-For { Test-Path -LiteralPath $currentAb } 'current A/B CSV after recalculating both curves'
    $currentData = Get-Content -LiteralPath $currentAb | Where-Object { $_ -match '^5000,' } | Select-Object -First 1
    $delta = [double]::Parse($currentData.Split(',')[3], [Globalization.CultureInfo]::InvariantCulture)
    if ([Math]::Abs($delta) -gt 1e-9) { throw "Equivalent current configurations produced a false A/B delta: $delta W" }
    "PASS historical curve preserved and excluded; current one-point step-only A/B delta=$delta W; evidence=$output"
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id }
}



