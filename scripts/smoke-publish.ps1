# Exercises the actual self-contained entry point using Windows UI Automation.
param([string]$Application = 'artifacts/win-x64/Dino2.Desktop.exe', [string]$ProjectOutput, [switch]$KeepDefaultModel)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. (Join-Path $PSScriptRoot 'native-file-dialog.ps1')
. (Join-Path $PSScriptRoot 'desktop-shell-automation.ps1')
$repoRoot = Split-Path -Parent $PSScriptRoot
$applicationPath = if ([System.IO.Path]::IsPathRooted($Application)) { $Application }
    else { [System.IO.Path]::GetFullPath((Join-Path $repoRoot $Application)) }
$applicationProcess = Start-Process -FilePath $applicationPath -PassThru -WindowStyle Hidden
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    do {
        Start-Sleep -Milliseconds 200
        $applicationProcess.Refresh()
        if ($applicationProcess.HasExited) { throw 'Published app exited before opening a window' }
    } while ($applicationProcess.MainWindowHandle -eq 0 -and [DateTime]::UtcNow -lt $deadline)
    if ($applicationProcess.MainWindowHandle -eq 0) { throw 'Published window did not appear' }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($applicationProcess.MainWindowHandle)
    function Find-Control([string]$automationId) {
        $condition = [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $automationId)
        $element = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -eq $element) { throw "Missing control: $automationId" }
        return $element
    }
    $calculateCondition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'CalculateButton')
    $calculate = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $calculateCondition)
    if ($null -eq $calculate) {
        $template = $null
        $deadline = [DateTime]::UtcNow.AddSeconds(20)
        while ($null -eq $template -and [DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 100
            $root = [System.Windows.Automation.AutomationElement]::FromHandle($applicationProcess.MainWindowHandle)
            $elements = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
                [System.Windows.Automation.Condition]::TrueCondition)
            for ($i = 0; $i -lt $elements.Count; $i++) {
                $element = $elements.Item($i)
                if ($element.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and
                    $element.Current.Name.StartsWith('Abrir plantilla: 4T', [StringComparison]::Ordinal)) {
                    $template = $element
                    break
                }
            }
        }
        if ($null -eq $template) { throw 'Home screen did not expose the 4T starter template.' }
        $template.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        $deadline = [DateTime]::UtcNow.AddSeconds(20)
        do {
            Start-Sleep -Milliseconds 100
            $calculate = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $calculateCondition)
        } while ($null -eq $calculate -and [DateTime]::UtcNow -lt $deadline)
    }
    if ($null -eq $calculate) { throw 'Opening the 4T template did not expose CalculateButton.' }
    $invoke = $calculate.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $invoke.Invoke()
    $deadline = [DateTime]::UtcNow.AddSeconds(240)
    do {
        Start-Sleep -Milliseconds 100
        $modelStatus = (Find-Control 'Status').Current.Name
        if ($modelStatus.StartsWith('No se completó')) { throw "Published 4T calculation failed: $modelStatus" }
    } while (!$modelStatus.Contains('11/11 RPM') -and [DateTime]::UtcNow -lt $deadline)
    $summary = (Find-Control 'Summary').Current.Name
    if (!$modelStatus.Contains('11/11 RPM') -or !$modelStatus.Contains('Pseudoaire v1')) {
        throw "Published default 4T calculation or model missing: $modelStatus · $summary"
    }
    Write-Output "PASS published 4T app opens and calculates: $summary"
    $fourWindow = $root
    $shellNavigation = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'EngineNav')
    $hosted = $null -ne $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $shellNavigation)
    if ($hosted) {
        Select-DinoDocument $root 'Otto ideal'
        $ottoWindow = $root
    } else {
        $reference = Find-Control 'OttoReferenceButton'
        $reference.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        $deadline = [DateTime]::UtcNow.AddSeconds(10)
        $ottoWindow = $null
        do {
            Start-Sleep -Milliseconds 100
            $applicationProcess.Refresh()
            foreach ($thread in $applicationProcess.Threads) {
                foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id, 'HwndWrapper')) {
                    $window = [System.Windows.Automation.AutomationElement]::FromHandle($handle)
                    if ($null -ne $window -and $window.Current.Name -eq 'Dino2' -and !$window.Current.IsOffscreen) {
                        $ottoWindow = $window
                        break
                    }
                }
            }
        } while ($null -eq $ottoWindow -and [DateTime]::UtcNow -lt $deadline)
        if ($null -eq $ottoWindow) { throw 'Independent Otto reference did not open' }
    }
    $root = $ottoWindow
    (Find-Control 'CalculateButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 200
    $ottoSummary = (Find-Control 'Summary').Current.Name
    if (!$ottoSummary.Contains('249.875')) { throw "Published Otto reference failed: $ottoSummary" }
    Write-Output "PASS independent Otto reference: $ottoSummary"
    if ($hosted) { Select-DinoDocument $root 'Motor 4T' }
    else { $ottoWindow.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() }
    $runtimePath = ($applicationProcess.Modules | Where-Object ModuleName -eq 'coreclr.dll' | Select-Object -First 1).FileName
    if (!$runtimePath.StartsWith((Split-Path -Parent $applicationPath), [StringComparison]::OrdinalIgnoreCase)) {
        throw "Runtime was not loaded from the distribution: $runtimePath"
    }
    Write-Output "PASS bundled runtime: $runtimePath"
    $root = $fourWindow
    if (!$KeepDefaultModel) {
        $advancedTab = Find-Control 'AdvancedModelTab'
        $advancedTab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $models = Find-Control 'ModelFamily'
        $dropdown = $models.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
        $dropdown.Expand()
        $ductModel = $models.FindAll([System.Windows.Automation.TreeScope]::Descendants,
            [System.Windows.Automation.Condition]::TrueCondition) |
            Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::ListItem -and
                $_.Current.Name.Contains('MUSCL') } | Select-Object -First 1
        if ($null -eq $ductModel) { throw 'Published v4 model not found' }
        $ductModel.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $dropdown.Collapse()
        (Find-Control 'CalculateButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        $deadline = [DateTime]::UtcNow.AddSeconds(240)
        do {
            Start-Sleep -Milliseconds 250
            $status = (Find-Control 'Status').Current.Name
        } while ((!$status.Contains('11/11 RPM') -or !$status.Contains('v4')) -and !$status.StartsWith('No se complet') -and [DateTime]::UtcNow -lt $deadline)
    } else {
        $status = $modelStatus
    }
    if ($KeepDefaultModel) {
        if (!$status.Contains('11/11 RPM') -or !$status.Contains('Pseudoaire v1')) { throw "Published default 4T calculation failed: $status" }
        Write-Output "PASS published default 4T calculation: $status"
    } else {
        if (!$status.Contains('v4')) { throw "Published v4 calculation failed: $status" }
        if (!$status.StartsWith('11/11 RPM') -or $status -notmatch 'CFL 0[.,]2' -or $status -notmatch 'paso m.*ximo 0[.,]15' -or
            $status -notmatch 'tolerancia peri.*dica 1E-06') { throw "Cobertura o controles 1D incorrectos: $status" }
        Write-Output "PASS published 1D calculation: $status"
    }
    if ($ProjectOutput) {
        $output = [IO.Path]::GetFullPath($ProjectOutput)
        New-Item -ItemType Directory -Force -Path $output | Out-Null
        $project = Join-Path $output 'motor-4t.json'
        $curve = Join-Path $output 'motor-4t.csv'
        $trace = Join-Path $output 'motor-4t.trace.csv'
        foreach ($target in $project, $curve, $trace) {
            if (Test-Path -LiteralPath $target) { throw "Existing smoke evidence: $target" }
        }
        function Find-Button([string]$name) {
            $condition = [System.Windows.Automation.AndCondition]::new(
                [System.Windows.Automation.PropertyCondition]::new(
                    [System.Windows.Automation.AutomationElement]::NameProperty, $name),
                [System.Windows.Automation.PropertyCondition]::new(
                    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                    [System.Windows.Automation.ControlType]::Button))
            $button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
            if ($null -eq $button) { throw "Missing button: $name" }
            return $button
        }
        function Choose-File($button, [string]$path, [string]$expectedStatus) {
            $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            $deadline = [DateTime]::UtcNow.AddSeconds(15)
            $dialog = [IntPtr]::Zero
            do {
                foreach ($thread in $applicationProcess.Threads) {
                    foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id)) {
                        $edit = [DialogWindows]::Child($handle, 'Edit', 1001)
                        if ($edit -eq [IntPtr]::Zero) { continue }
                        [DialogWindows]::SetFilename($edit, $path)
                        if ([DialogWindows]::Text($edit) -ceq $path) { $dialog = $handle }
                    }
                }
                if ($dialog -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 100 }
            } while ($dialog -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline)
            if ($dialog -eq [IntPtr]::Zero) { throw "File dialog not found for $path" }
            $confirm = [DialogWindows]::Child($dialog, 'Button', 1)
            if ($confirm -eq [IntPtr]::Zero) { throw "File dialog confirmation not found for $path" }
            [DialogWindows]::Confirm($dialog, $confirm)
            $deadline = [DateTime]::UtcNow.AddSeconds(15)
            do {
                Start-Sleep -Milliseconds 100
                $message = (Find-Control 'Status').Current.Name
                if ($message.StartsWith('No se completó')) { throw $message }
            } while (!$message.StartsWith($expectedStatus) -and [DateTime]::UtcNow -lt $deadline)
            if (!$message.StartsWith($expectedStatus)) { throw "Expected $expectedStatus for $path, found $message" }
        }
        Choose-File (Find-Control 'ExportButton') $curve 'Se exportaron curvas'
        if (!(Test-Path -LiteralPath $curve) -or !(Test-Path -LiteralPath $trace)) {
            throw 'Published 4T export did not create the sweep and the trace.'
        }
        Choose-File (Find-Control 'SaveButton') $project 'Proyecto guardado'
        Choose-File (Find-Control 'OpenButton') $project 'Proyecto 4T recuperado'
        (Find-Control 'AdvancedModelTab').GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $selection = (Find-Control 'ModelFamily').GetCurrentPattern(
            [System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
        if (!$selection[0].Current.Name.Contains('MUSCL')) { throw 'Saved model was not restored.' }
        Write-Output "PASS portable 4T advanced project save, reopen and CSV curve/trace: $output"
    }
}
finally {
    $applicationProcess.Refresh()
    if (!$applicationProcess.HasExited) {
        $null = $applicationProcess.CloseMainWindow()
        if (!$applicationProcess.WaitForExit(5000)) { $applicationProcess.Kill() }
    }
    $applicationProcess.Dispose()
}
