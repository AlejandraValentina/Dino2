param(
    [Parameter(Mandatory)][string]$Application,
    [Parameter(Mandatory)][string]$CdFit,
    [Parameter(Mandatory)][string]$Destination,
    [switch]$VerifyPhysicalProfile,
    [string]$CdPhysicalCampaign,
    [switch]$ExpectUnresolvedCd,
    [int]$PhysicalFitTimeoutSeconds = 240
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. (Join-Path $PSScriptRoot 'native-file-dialog.ps1')
. (Join-Path $PSScriptRoot 'desktop-shell-automation.ps1')
$app = (Resolve-Path -LiteralPath $Application).Path
$fit = (Resolve-Path -LiteralPath $CdFit).Path
$examples = Join-Path (Split-Path -Parent $app) 'examples'
$out = [IO.Path]::GetFullPath($Destination)
if (Test-Path -LiteralPath $out) { throw "Output already exists: $out" }
New-Item -ItemType Directory -Path $out | Out-Null
$process = Start-Process -FilePath $app -WindowStyle Hidden -PassThru
$element = [System.Windows.Automation.AutomationElement]
$tree = [System.Windows.Automation.TreeScope]::Descendants

function Wait-For([scriptblock]$test, [string]$context, [int]$seconds = 30) {
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    do {
        $result = & $test
        if ($result) { return $result }
        $process.Refresh()
        if ($process.HasExited) { throw "Application exited while waiting for $context" }
        Start-Sleep -Milliseconds 70
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for $context"
}

function Find-Control($root, [string]$label, [switch]$ById) {
    $property = if ($ById) { $element::AutomationIdProperty } else { $element::NameProperty }
    $root.FindFirst($tree, [System.Windows.Automation.PropertyCondition]::new($property, $label))
}

function Invoke-Control($root, [string]$label, [switch]$ById) {
    $control = Wait-For { $item = Find-Control $root $label -ById:$ById; if ($item -and $item.Current.IsEnabled) { $item } } $label
    $control.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Window([string]$title) {
    Wait-For {
        foreach ($thread in $process.Threads) {
            foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id, 'HwndWrapper')) {
                try {
                    $window = $element::FromHandle($handle)
                    if ($window -and $window.Current.Name -eq $title -and !$window.Current.IsOffscreen) { return $window }
                }
                catch {
                    # WPF may close or replace a dialog between enumeration and the UI Automation call.
                    $cause = $_.Exception.GetBaseException()
                    if ($cause -isnot [System.Runtime.InteropServices.COMException] -and
                        $cause -isnot [System.Windows.Automation.ElementNotAvailableException]) { throw }
                }
            }
        }
    } $title
}

function Pick-File([string]$path) {
    $dialog = Wait-For {
        foreach ($thread in $process.Threads) {
            foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id)) {
                $edit = [DialogWindows]::Child($handle, 'Edit', 1001)
                if ($edit -ne [IntPtr]::Zero) { return $handle }
            }
        }
    } "picker for $path"
    $edit = [DialogWindows]::Child($dialog, 'Edit', 1001)
    [DialogWindows]::SetFilename($edit, $path)
    if ([DialogWindows]::Text($edit) -cne $path) { throw "Picker did not receive $path" }
    $button = [DialogWindows]::Child($dialog, 'Button', 1)
    if ($button -eq [IntPtr]::Zero) { throw 'Picker confirmation unavailable.' }
    [DialogWindows]::Confirm($dialog, $button)
    $null = Wait-For { [DialogWindows]::Child($dialog, 'Edit', 1001) -eq [IntPtr]::Zero } "exit picker for $path"
}

function Prompt([string]$title, [string]$value) {
    $window = Window $title
    $condition = [System.Windows.Automation.PropertyCondition]::new($element::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Edit)
    $input = $window.FindFirst($tree, $condition)
    $input.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
    Invoke-Control $window 'Aceptar'
}

try {
    $main = Wait-For {
        if ($process.MainWindowHandle -ne 0) { $element::FromHandle($process.MainWindowHandle) }
    } 'main window'
    $hosted = $null -ne (Find-Control $main 'EngineNav' -ById)
    if ($hosted) {
        Select-DinoDocument $main 'Calibración'
        $calibration = $main
    } else {
        Invoke-Control $main 'OttoReferenceButton' -ById
        $otto = Window 'Dino2'
        Invoke-Control $otto 'Calibración…'
        $calibration = Window 'Dino2 · Calibración experimental'
    }
    Invoke-Control $calibration 'Abrir campaña física…'
    Pick-File (Join-Path $examples 'physical-4t-friction-campaign.json')
    Invoke-Control $calibration 'RunButton' -ById
    $run = Join-Path $out 'fit.json'
    Pick-File $run
    $null = Wait-For { Test-Path -LiteralPath $run } 'physical fit result' $PhysicalFitTimeoutSeconds

    Invoke-Control $calibration 'ContinueButton' -ById
    Pick-File "$run.checkpoint.json"
    $continued = Join-Path $out 'continued.json'
    Pick-File $continued
    $null = Wait-For { Test-Path -LiteralPath $continued } 'continued fit' 90
    $initial = Get-Content -LiteralPath $run -Raw | ConvertFrom-Json
    $resumed = Get-Content -LiteralPath $continued -Raw | ConvertFrom-Json
    if ($initial.optimization.evaluations -ne $resumed.optimization.evaluations -or
        $initial.optimization.weightedObjective -ne $resumed.optimization.weightedObjective -or
        $initial.solverEvaluations -ne $resumed.solverEvaluations) { throw 'Desktop continuation changed the result or counts.' }
    "PASS Desktop continuation persisted $($resumed.optimization.evaluations) evaluations and $($resumed.solverEvaluations) solver runs."
    if ($hosted) {
        Invoke-Control $calibration 'ExportButton' -ById
        $exported = Join-Path $out 'exported.json'
        Pick-File $exported
        $null = Wait-For {
            (Test-Path -LiteralPath $exported) -and (Find-Control $calibration 'Status' -ById).Current.Name.StartsWith('Diagnóstico y configuración')
        } 'exportación de la campaña'
        $exportDocument = Get-Content -LiteralPath $exported -Raw | ConvertFrom-Json
        if ($exportDocument.optimization.weightedObjective -ne $resumed.optimization.weightedObjective -or
            $exportDocument.classification -cne $resumed.classification -or
            !(Test-Path -LiteralPath $exportDocument.calibratedConfigurationPath)) {
            throw 'Desktop export did not preserve scientific results and configuration.'
        }
        'PASS Desktop exported the diagnosis and the calibrated configuration with its classification.'
    }

    Invoke-Control $calibration 'RefineButton' -ById
    Pick-File $continued
    $refinement = Join-Path $out 'refinement.json'
    Pick-File $refinement
    $null = Wait-For { Test-Path -LiteralPath $refinement } 'refinement output' 90
    $refined = Get-Content -LiteralPath $refinement -Raw | ConvertFrom-Json
    if ($refined.numericalIdentificationStatus -ne 'WithinNumericalBudget' -or
        ($refined.categories | Where-Object category -eq 'joint').status -ne 'Evaluated') { throw 'Desktop refinement diagnostic is incomplete.' }
    'PASS Desktop refinement executed the solver and wrote the error budget.'

    if ($VerifyPhysicalProfile) {
        if ($hosted) { Select-DinoTab $calibration 'Parámetros' }
        $grid = Find-Control $calibration 'Parameters' -ById
        $rowType = [System.Windows.Automation.PropertyCondition]::new($element::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::DataItem)
        $row = Wait-For { $grid.FindFirst($tree, $rowType) } 'parameter row'
        $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Invoke-Control $calibration 'ProfileButton' -ById
        $profilePath = Join-Path $out 'profile.json'
        Pick-File $profilePath
        $null = Wait-For {
            (Test-Path -LiteralPath $profilePath) -and (Find-Control $calibration 'ProfileButton' -ById).Current.IsEnabled
        } 'physical profile output' 90
        $profile = Get-Content -LiteralPath $profilePath -Raw | ConvertFrom-Json
        if ($profile.parameter -ne 'friction_constant' -or $profile.points.Count -ne 9 -or
            $profile.bestValue -ne 60000 -or @($profile.points | Where-Object { $_.searchSolverRuns -lt 1 -or $_.finalSolverRuns -ne 1 }).Count -ne 0) {
            throw 'Desktop exported an incomplete physical profile.'
        }
        'PASS Desktop exported nine physical profile points and the per-point solver counts.'
    }

    if ($hosted) { Select-DinoTab $calibration 'Bancos y mapas' }
    $inlineInstallation = $null -ne (Find-Control $calibration 'MapTarget' -ById)
    Invoke-Control $calibration 'Instalar ajuste Cd en proyecto 2T…'
    Pick-File $fit
    Pick-File (Join-Path $examples '2t-125cc.json')
    if (!$inlineInstallation) {
        Prompt 'Destino' 'aggregate-transfer-0d'
        Prompt 'Cara' 'transfer'
        Prompt 'Dirección' 'forward'
        Prompt 'Índice de ruta' '0'
    }
    $project = Join-Path $out 'installed-2t.json'
    Pick-File $project
    $null = Wait-For { Test-Path -LiteralPath $project } 'native map project'
    $installed = (Get-Content -LiteralPath $project -Raw | ConvertFrom-Json).project.current.transfer.dischargeMap
    $nodal = $installed.metadata.nodeDiagnosticsJson | ConvertFrom-Json
    if ($installed.metadata.observedCoverageFraction -ne 1 -or $nodal.covariance.Count -ne 4) { throw 'Installed map lacks coverage or nodal covariance.' }
    'PASS Desktop installation persisted 4 Cd nodes, full coverage and nodal covariance.'

    if ($CdPhysicalCampaign) {
        Invoke-Control $calibration 'Abrir campaña física…'
        Pick-File (Resolve-Path -LiteralPath $CdPhysicalCampaign).Path
        Invoke-Control $calibration 'RunButton' -ById
        $cdResult = Join-Path $out 'cd-physical-fit.json'
        Pick-File $cdResult
        $null = Wait-For {
            (Test-Path -LiteralPath $cdResult) -and (Find-Control $calibration 'ExportButton' -ById).Current.IsEnabled
        } 'physical Cd fit' 180
        Invoke-Control $calibration 'Incertidumbre de nodos Cd…'
        $fitDocument = Get-Content -LiteralPath $cdResult -Raw | ConvertFrom-Json
        $nodeType = [System.Windows.Automation.PropertyCondition]::new($element::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::DataItem)
        if ($hosted) {
            $nodeGrid = Wait-For { Find-Control $calibration 'NodeRows' -ById } 'tabla nodal en el documento'
            $node = Wait-For { $nodeGrid.FindFirst($tree, $nodeType) } 'nodo Cd visible'
            $summary = Find-Control $calibration 'NodeSummary' -ById
            if ($summary.Current.Name -notlike "*$($fitDocument.numericalIdentificationStatus)*") { throw 'Missing numerical assessment on the nodal page.' }
        } else {
            $nodeWindow = Window "Nodos Cd · $($fitDocument.numericalIdentificationStatus)"
            $node = $nodeWindow.FindFirst($tree, $nodeType)
            $nodeWindow.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
        }
        if ($null -eq $node -or $fitDocument.calibratedMapNodes.Count -lt 1) { throw 'Desktop Cd node audit is empty.' }
        'PASS Desktop inspected Cd node uncertainty and the numerical assessment.'
        if ($ExpectUnresolvedCd) {
            if (!$hosted) { throw 'The unresolved display check requires the integrated calibration document.' }
            Invoke-Control $calibration 'RefineButton' -ById
            Pick-File $cdResult
            $cdAudit = Join-Path $out 'cd-unresolved-audit.json'
            Pick-File $cdAudit
            $null = Wait-For {
                $state = Find-Control $calibration 'Status' -ById
                (Test-Path -LiteralPath $cdAudit) -and $state.Current.Name.Contains('NumericallyUnresolved') -and
                    $null -ne (Find-Control $calibration 'RefinementObservables' -ById)
            } 'diagnóstico diferencial Cd visible' 420
            Invoke-Control $calibration 'ExportButton' -ById
            $auditedExport = Join-Path $out 'cd-unresolved-export.json'
            Pick-File $auditedExport
            $null = Wait-For {
                (Test-Path -LiteralPath $auditedExport) -and (Find-Control $calibration 'Status' -ById).Current.Name.StartsWith('Diagnóstico y configuración')
            } 'diagnóstico Cd exportado'
            $audited = Get-Content -LiteralPath $auditedExport -Raw | ConvertFrom-Json
            if ($audited.numericalIdentificationStatus -cne 'NumericallyUnresolved' -or $null -ne $audited.optimization.jointCovariance -or
                @($audited.optimization.parameters | Where-Object status -ne 'Indeterminate').Count -ne 0) {
                throw 'Desktop export published uncertainty from a numerically unresolved calibration.'
            }
            'PASS Desktop displays NumericallyUnresolved and exports the assessed fit without parameter covariance.'
        }
    }
}
finally {
    if (!$process.HasExited) {
        $null = $process.CloseMainWindow()
        if (!$process.WaitForExit(3000)) { Stop-Process -Id $process.Id }
    }
}
