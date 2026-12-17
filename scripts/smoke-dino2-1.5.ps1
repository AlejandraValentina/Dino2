param([Parameter(Mandatory)][string]$Application, [Parameter(Mandatory)][string]$ProjectOutput,
    [Parameter(Mandatory)][string]$BoostedProject)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. (Join-Path $PSScriptRoot 'native-file-dialog.ps1')
$exe = (Resolve-Path -LiteralPath $Application).Path
$output = (New-Item -ItemType Directory -Force -Path $ProjectOutput).FullName
$savePath = Join-Path $output 'W12-portable.d4m'
$boostSavePath = Join-Path $output 'V8-Roots-portable.d4m'
foreach ($path in $savePath, $boostSavePath) {
    if (Test-Path -LiteralPath $path) { throw "El proyecto de prueba ya existe: $path" }
}
$boostedProjectPath = (Resolve-Path -LiteralPath $BoostedProject).Path
$process = Start-Process -FilePath $exe -WorkingDirectory (Split-Path -Parent $exe) -PassThru -WindowStyle Hidden
$ui = [System.Windows.Automation.AutomationElement]
$descendants = [System.Windows.Automation.TreeScope]::Descendants
function Wait-Value([scriptblock]$Read, [string]$Label, [int]$Seconds = 20) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $value = & $Read
        if ($value) { return $value }
        Start-Sleep -Milliseconds 150
    } while ($timer.Elapsed.TotalSeconds -lt $Seconds)
    throw "No se encontró $Label."
}
function Find-Control($Root, [string]$Key, [switch]$ByName) {
    $property = if ($ByName) { $ui::NameProperty } else { $ui::AutomationIdProperty }
    $condition = [System.Windows.Automation.PropertyCondition]::new($property, $Key)
    $Root.FindFirst($descendants, $condition)
}
function Invoke-Control($Control) {
    $Control.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Select-Item($Control) {
    $Control.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
}
function Choose-File($Button, [string]$Path, [string]$Expected) {
    Invoke-Control $Button
    $dialog = Wait-Value {
        $process.Refresh()
        foreach ($thread in $process.Threads) {
            foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id)) {
                $edit = [DialogWindows]::Child($handle, 'Edit', 1001)
                if ($edit -eq [IntPtr]::Zero) { continue }
                [DialogWindows]::SetFilename($edit, $Path)
                if ([DialogWindows]::Text($edit) -ceq $Path) { return $handle }
            }
        }
    } 'el selector de archivos'
    $confirm = [DialogWindows]::Child($dialog, 'Button', 1)
    if ($confirm -eq [IntPtr]::Zero) { throw 'El diálogo no tiene botón de confirmación.' }
    [DialogWindows]::Confirm($dialog, $confirm)
    $null = Wait-Value {
        if ((Find-Control $editor 'StatusText').Current.Name.StartsWith($Expected)) { return $true }
    } $Expected
}
try {
    $shell = Wait-Value {
        $process.Refresh()
        if ($process.HasExited) { throw 'La aplicación terminó antes de abrir.' }
        if ($process.MainWindowHandle -ne 0) { return $ui::FromHandle($process.MainWindowHandle) }
    } 'la ventana principal'
    Invoke-Control (Find-Control $shell 'HomeButton')
    $entry = Wait-Value { Find-Control $shell 'Multicilíndrico 4T generalizado · V, W y bóxer' -ByName } 'el acceso de Inicio'
    Invoke-Control $entry
    $editor = Wait-Value {
        $process.Refresh()
        foreach ($thread in $process.Threads) {
            foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id, 'HwndWrapper')) {
                $window = $ui::FromHandle($handle)
                if ($window -and (Find-Control $window 'CreateTemplateButton')) { return $window }
            }
        }
    } 'el editor generalizado'
    function Create-Template([string]$Name) {
        $combo = Find-Control $editor 'TemplateBox'
        $dropDown = $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
        $dropDown.Expand()
        $item = Wait-Value { Find-Control $combo $Name -ByName } "la plantilla $Name"
        Select-Item $item
        $dropDown.Collapse()
        Invoke-Control (Find-Control $editor 'CreateTemplateButton')
        $null = Wait-Value {
            if ((Find-Control $editor 'StatusText').Current.Name.Contains("Plantilla $Name creada")) { return $true }
        } "la creación de $Name"
        Write-Output "PASS plantilla $Name"
    }
    Create-Template 'V12 60°'
    Create-Template 'W12 4 filas'
    Invoke-Control (Find-Control $editor 'RunButton')
    $status = Wait-Value {
        $line = (Find-Control $editor 'StatusText').Current.Name
        if ($line.StartsWith('Simulación fallida')) { throw $line }
        if ($line.StartsWith('Convergido')) { return $line }
    } 'la simulación W12 periódica' 150
    Write-Output "PASS W12 calculado | $status"
    Select-Item (Find-Control $editor 'Gráficas' -ByName)
    $plot = Wait-Value {
        $candidate = Find-Control $editor 'GeneralizedPlot'
        if ($candidate -and $candidate.Current.Name.StartsWith('Potencia al eje')) { return $candidate }
    } 'la gráfica de potencia'
    Write-Output "PASS gráfico $($plot.Current.Name)"
    Choose-File (Find-Control $editor 'Guardar como…' -ByName) $savePath 'Proyecto guardado'
    Create-Template 'V12 60°'
    Choose-File (Find-Control $editor 'Abrir…' -ByName) $savePath 'Proyecto reabierto'
    Select-Item (Find-Control $editor 'Resultados' -ByName)
    $restored = (Find-Control $editor 'TotalsText').Current.Name
    if ($restored -cne $status) { throw "No se recuperaron los resultados: $restored" }
    $runtime = ($process.Modules | Where-Object ModuleName -eq 'coreclr.dll' | Select-Object -First 1).FileName
    Write-Output "PASS guardado y reabierto con resultados persistidos | $savePath"

    # Reopen a reproducible mechanically supercharged project, rerun it in the
    # extracted portable, then save/reopen and verify the compressor power and plot.
    Choose-File (Find-Control $editor 'Abrir…' -ByName) $boostedProjectPath 'Proyecto reabierto'
    Select-Item (Find-Control $editor 'Resultados' -ByName)
    $boostBefore = (Find-Control $editor 'TotalsText').Current.Name
    if (!$boostBefore.Contains('Compresor:', [StringComparison]::OrdinalIgnoreCase)) {
        throw "El proyecto sobrealimentado no recuperó potencia absorbida: $boostBefore"
    }
    Invoke-Control (Find-Control $editor 'RunButton')
    $boostStatus = Wait-Value {
        $line = (Find-Control $editor 'StatusText').Current.Name
        if ($line.StartsWith('Simulación fallida')) { throw $line }
        if ($line.StartsWith('Convergido')) { return $line }
    } 'la simulación sobrealimentada desde el portable' 180
    $boostTotals = (Find-Control $editor 'TotalsText').Current.Name
    if (!$boostTotals.Contains('Compresor:', [StringComparison]::OrdinalIgnoreCase)) {
        throw "No se recuperó el resultado neto/bruto sobrealimentado: $boostTotals"
    }
    Select-Item (Find-Control $editor 'Gráficas' -ByName)
    $boostPlot = Wait-Value {
        $candidate = Find-Control $editor 'GeneralizedPlot'
        if ($candidate -and $candidate.Current.Name.StartsWith('Potencia al eje')) { return $candidate }
    } 'la gráfica del motor sobrealimentado' 15
    Choose-File (Find-Control $editor 'Guardar como…' -ByName) $boostSavePath 'Proyecto guardado'
    Create-Template 'V8 90°'
    Choose-File (Find-Control $editor 'Abrir…' -ByName) $boostSavePath 'Proyecto reabierto'
    Select-Item (Find-Control $editor 'Resultados' -ByName)
    $boostRestored = (Find-Control $editor 'TotalsText').Current.Name
    if ($boostRestored -cne $boostTotals -or !$boostRestored.Contains('Compresor:', [StringComparison]::OrdinalIgnoreCase)) {
        throw "La reapertura no reprodujo potencia y resultados: $boostRestored"
    }
    Write-Output "PASS portable sobrealimentado | $boostStatus | $boostRestored"
    Write-Output "PASS gráfica recuperada | $($boostPlot.Current.Name)"
    Write-Output "PASS guardado y reapertura sobrealimentada | $boostSavePath"
    Write-Output "RUNTIME=$runtime"
}
finally {
    $process.Refresh()
    if (!$process.HasExited) {
        $null = $process.CloseMainWindow()
        if (!$process.WaitForExit(5000)) { $process.Kill() }
    }
    $process.Dispose()
}
