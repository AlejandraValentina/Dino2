#Requires -Version 7
param(
    [Parameter(Mandatory)][string]$Application,
    [Parameter(Mandatory)][string]$Destination,
    [switch]$SkipResolution,
    [switch]$Physical,
    [string]$RadiatingProject
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. (Join-Path $PSScriptRoot 'native-file-dialog.ps1')
. (Join-Path $PSScriptRoot 'desktop-shell-automation.ps1')
$exe = (Resolve-Path -LiteralPath $Application).Path
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$output = (Resolve-Path -LiteralPath $Destination).Path
foreach ($name in @('motor.json','curva.csv','ciclo.csv','cilindros.csv','comparacion.csv','estudio.csv','caso.json')) {
    if (Test-Path -LiteralPath (Join-Path $output $name)) { throw "Ya existe evidencia: $name. Elegí un directorio nuevo." }
}
$process = Start-Process -FilePath $exe -PassThru -WindowStyle Hidden
$type = [System.Windows.Automation.AutomationElement]
$desc = [System.Windows.Automation.TreeScope]::Descendants
function Wait-For($test, [string]$description, [int]$seconds = 30) {
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    do {
        $value = & $test
        if ($value) { return $value }
        if ($process.HasExited) { throw 'Dino2 se cerró durante el recorrido.' }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Tiempo agotado: $description"
}
function Control([string]$id) {
    Wait-For {
        $root.FindFirst($desc, [System.Windows.Automation.PropertyCondition]::new($type::AutomationIdProperty, $id))
    } "control $id" 10
}
function Click([string]$id) {
    (Control $id).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Tab([string]$name) {
    $condition = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($type::NameProperty, $name),
        [System.Windows.Automation.PropertyCondition]::new($type::ControlTypeProperty, [System.Windows.Automation.ControlType]::TabItem))
    $tab = Wait-For { $root.FindFirst($desc, $condition) } "pestaña $name"
    $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
}
function Set-Value([string]$id, [string]$value) {
    (Control $id).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value)
}
function Status([string]$prefix, [int]$seconds = 35) {
    $last = [ref]''
    Wait-For {
        $message = (Control 'M2Status').Current.Name
        if ($message.StartsWith('No se completó')) { throw $message }
        if ($last.Value -ne $message) {
            $last.Value = $message
            Write-Host $message
        }
        if ($message.StartsWith($prefix)) { return $message }
    } $prefix $seconds
}
function File-Dialog([string]$id, [string]$path) {
    Click $id
    $dialog = Wait-For {
        foreach ($thread in $process.Threads) {
            foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id)) {
                $edit = [DialogWindows]::Child($handle, 'Edit', 1001)
                if ($edit -eq [IntPtr]::Zero) { continue }
                [DialogWindows]::SetFilename($edit, $path)
                if ([DialogWindows]::Text($edit) -ceq $path) { return $handle }
            }
        }
    } "nombre de archivo listo para $id"
    $button = [DialogWindows]::Child($dialog, 'Button', 1)
    if ($button -eq [IntPtr]::Zero) { throw 'Falta la confirmación del diálogo.' }
    [DialogWindows]::Confirm($dialog, $button)
    $null = Wait-For { [DialogWindows]::Child($dialog, 'Edit', 1001) -eq [IntPtr]::Zero } "cierre del diálogo de $id"
}
function Select-EditorGroup([string]$name) {
    $box = Control 'EditorGroups'
    $expand = $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    $item = Wait-For {
        $box.FindFirst($desc, [System.Windows.Automation.PropertyCondition]::new($type::NameProperty, $name))
    } "grupo $name"
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $expand.Collapse()
}
$example = Join-Path (Split-Path -Parent $exe) 'examples/multi-2t-inline2.json'
$case = Get-Content -LiteralPath $example -Raw | ConvertFrom-Json
$case.project.current.cylinder.speeds.start = 5000
$case.project.current.cylinder.speeds.end = 5000
$case.project.current.cylinder.speeds.step = 1
$case.project.current.cylinder.intakeDuct.cells = 8
$case.project.current.cylinder.expansion.cells = 16
$case.project.current.sharedExhaust.primary.cells = 8
if ($Physical) { $case.project.current.cylinder.numerics | Add-Member -NotePropertyName exterior -NotePropertyValue 1 -Force }
$fixture = Join-Path $output 'caso.json'
$case | ConvertTo-Json -Depth 35 | Set-Content -LiteralPath $fixture -Encoding utf8
try {
    $main = Wait-For { $process.Refresh(); if ($process.MainWindowHandle -ne 0) { $process.MainWindowHandle } } 'inicio 4T'
    $root = $type::FromHandle($main)
    if ($null -ne ($root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,'EngineNav')))) {
        Select-DinoDocument $root 'Multicilíndrico 2T'
    } else {
        Click 'MultiTwoStrokeButton'
        $root = Wait-For {
            foreach ($thread in $process.Threads) {
                foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id, 'HwndWrapper')) {
                    $candidate = $type::FromHandle($handle)
                    if ($null -ne $candidate -and $candidate.Current.Name -like 'Dino2*Multicilíndrico 2T') { return $candidate }
                }
            }
        } 'ventana multicilíndrica 2T'
    }
    if ($RadiatingProject) {
        $radiatingCurve = Join-Path $output 'radiating-curve.csv'
        $radiatingTrace = Join-Path $output 'radiating-trace.csv'
        foreach ($target in $radiatingCurve, $radiatingTrace) {
            if (Test-Path -LiteralPath $target) { throw "Ya existe evidencia: $target" }
        }
        File-Dialog 'M2Open' (Resolve-Path -LiteralPath $RadiatingProject).Path
        $null = Status 'Proyecto 2T multicilíndrico abierto'
        File-Dialog 'M2Export' $radiatingCurve
        $null = Status 'CSV exportado'
        Tab 'Ciclo y barrido'
        File-Dialog 'M2Trace' $radiatingTrace
        $null = Status 'CSV exportado'
        $rows = @(Get-Content -LiteralPath $radiatingCurve | Where-Object { $_ -notlike '#*' } | ConvertFrom-Csv)
        if ($rows.Count -ne 1 -or $rows[0].status -ne 'Periodic' -or
            [double]$rows[0].periodic_error -gt 2e-5 -or [double]$rows[0].radiated_acoustic_energy_J -le 0 -or
            !(Select-String -Quiet -LiteralPath $radiatingTrace -Pattern 'incident_acoustic_pressure_Pa')) {
            throw 'El portable no recuperó el resultado periódico con traza de la boca radiativa.'
        }
        $process.Refresh()
        $runtime = ($process.Modules | Where-Object ModuleName -eq 'coreclr.dll' | Select-Object -First 1).FileName
        if (!(Split-Path -Parent $runtime).Equals((Split-Path -Parent $exe), [StringComparison]::OrdinalIgnoreCase)) {
            throw "Runtime fuera del portable: $runtime"
        }
        "PASS proyecto periódico radiativo reabierto, curva y traza de la boca exportadas ($runtime)"
        return
    }
    File-Dialog 'M2Open' $fixture
    $null = Status 'Proyecto 2T multicilíndrico abierto'
    Click 'M2Run'
    $first = Status 'Cálculo terminado' 70
    if (!$first.Contains('1/1 RPM periódicas')) { throw $first }
    Click 'M2Keep'
    $null = Status 'Configuración conservada como A'
    Select-EditorGroup 'Colector de escape'
    Set-Value 'M2Network_EVolume' '0.75'
    Click 'M2Run'
    $second = Status 'Cálculo terminado' 70
    if (!$second.Contains('1/1 RPM periódicas')) { throw $second }
    Tab 'A/B'
    if (!$SkipResolution) {
        $contrastClock = [Diagnostics.Stopwatch]::StartNew()
        Click 'M2Compare'
        $checked = Status '5000 RPM · ' 300
        $contrastClock.Stop()
    }
    $comparison = Join-Path $output 'comparacion.csv'
    File-Dialog 'M2ExportAB' $comparison
    $null = Status 'CSV exportado'
    if (!$SkipResolution) {
        $lines = Wait-For {
            if (Test-Path -LiteralPath $comparison) {
                $text = Get-Content -LiteralPath $comparison -ErrorAction SilentlyContinue
                if ($text -match '^5000,') { $text }
            }
        } 'CSV de contraste legible'
        $header = $lines -match '^# contrast='
        $details = ($header -replace '^# contrast=', '') | ConvertFrom-Json
        $rows = @($lines -notmatch '^#' | ConvertFrom-Csv)
        if ($rows.Count -ne 1 -or $details.rpm -ne 5000 -or ($details.check.levels.scale -join ',') -ne '1,2,4' -or
            @($details.check.levels | Where-Object { $null -eq $_.advantage -or $_.error }).Count -ne 0) {
            throw 'Falta un contraste periódico de los tres refinamientos a 5000 RPM.'
        }
        $a, $b, $c = $details.check.levels.advantage
        $firstChange = [Math]::Abs($b - $a)
        $lastChange = [Math]::Abs($c - $b)
        $band = 2 * [Math]::Max($firstChange, $lastChange)
        $verdict = if ([Math]::Sign($a) -ne [Math]::Sign($b) -or [Math]::Sign($b) -ne [Math]::Sign($c) -or
            $lastChange -gt $firstChange) { 'DiscretizationSensitive' }
        elseif ([Math]::Abs($c) -le $band) { 'Indistinguishable' }
        elseif ($c -gt 0) { 'Superior' }
        else { 'Inferior' }
        if ($rows[0].verdict -ne $verdict -or [Math]::Abs([double]$rows[0].observed_band_Nm - $band) -gt 1e-12) {
            throw 'El veredicto y la banda exportados discrepan de los niveles calculados.'
        }
    }
    Tab 'Ciclo y barrido'
    File-Dialog 'M2Trace' (Join-Path $output 'ciclo.csv')
    $null = Wait-For {
        $path = Join-Path $output 'ciclo.csv'
        (Test-Path -LiteralPath $path) -and
            (Select-String -Quiet -Path $path -Pattern '^5000,1,0,360,') -and
            (Select-String -Quiet -Path $path -Pattern '^5000,2,180,360,')
    } 'ciclo de 360° de ambos cilindros'
    File-Dialog 'M2Cylinders' (Join-Path $output 'cilindros.csv')
    $null = Wait-For {
        $path = Join-Path $output 'cilindros.csv'
        (Test-Path -LiteralPath $path) -and (Select-String -Quiet -Path $path -Pattern '^5000,2,')
    } 'datos de barrido de ambos cilindros'
    Tab 'Estudios'
    Click 'M2TakeBase'
    Set-Value 'M2StudyAxis1Fin' '160'
    Set-Value 'M2StudyAxis1Paso' '20'
    Click 'M2StudyRun'
    $study = Status 'Estudio terminado' 90
    if (!$study.Contains('3 casos')) { throw $study }
    File-Dialog 'M2StudyExport' (Join-Path $output 'estudio.csv')
    $null = Wait-For { Test-Path -LiteralPath (Join-Path $output 'estudio.csv') } 'CSV del estudio'
    File-Dialog 'M2Save' (Join-Path $output 'motor.json')
    $null = Status 'Proyecto 2T multicilíndrico guardado'
    File-Dialog 'M2Open' (Join-Path $output 'motor.json')
    $null = Status 'Proyecto 2T multicilíndrico abierto'
    File-Dialog 'M2Export' (Join-Path $output 'curva.csv')
    $null = Status 'CSV exportado'
    Tab 'Estudios'
    Tab 'Clasificación'
    Click 'M2Apply'
    $null = Status 'Caso '
    Click 'M2Run'
    Click 'M2Cancel'
    $null = Status 'Cancelado'
    $process.Refresh()
    $runtime = ($process.Modules | Where-Object ModuleName -eq 'coreclr.dll' | Select-Object -First 1).FileName
    if (!(Split-Path -Parent $runtime).Equals((Split-Path -Parent $exe), [StringComparison]::OrdinalIgnoreCase)) {
        throw "Runtime fuera del portable: $runtime"
    }
    "PASS $first"
    "PASS $second"
    if (!$SkipResolution) { "PASS $checked · $($contrastClock.Elapsed.TotalSeconds) s" }
    "PASS $study"
    "PASS portable: barrido, archivos, A/B, estudio, aplicar B, cancelar y runtime incluido ($runtime)"
    "Evidencia: $output"
}
finally {
    $process.Refresh()
    if (!$process.HasExited) {
        $null = $process.CloseMainWindow()
        if (!$process.WaitForExit(5000)) { $process.Kill() }
    }
    $process.Dispose()
}
