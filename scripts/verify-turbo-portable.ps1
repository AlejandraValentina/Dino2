param(
    [string]$Archive = 'artifacts/dino2-1.6-final/distribucion/Dino2-1.6-win-x64.zip',
    [string]$ExpectedCommit = 'HEAD'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$hash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
$sidecar = (Get-Content -LiteralPath "$archivePath.sha256" -Raw).Trim().Split(' ')[0]
if ($hash -ne $sidecar) { throw 'SHA-256 del ZIP inválido.' }
$target = (New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) ('Dino2-1.6-verify-' + [guid]::NewGuid()))).FullName
Expand-Archive -LiteralPath $archivePath -DestinationPath $target
$paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($line in Get-Content -LiteralPath (Join-Path $target 'SHA256SUMS.txt')) {
    $digest, $relative = $line -split '  ', 2
    if ($digest -notmatch '^[A-Fa-f0-9]{64}$' -or !$relative) { throw "Entrada del manifiesto inválida: $line" }
    $path = [IO.Path]::GetFullPath((Join-Path $target $relative))
    if (!$path.StartsWith("$target\", [StringComparison]::OrdinalIgnoreCase) -or !$paths.Add($path) -or
        (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $digest) { throw "Archivo inválido: $relative" }
}
if (@(Get-ChildItem -LiteralPath $target -Recurse -File).Count -ne $paths.Count + 1) {
    throw 'La extracción contiene archivos fuera del manifiesto.'
}
$release = Get-Content -LiteralPath (Join-Path $target 'RELEASE.json') -Raw | ConvertFrom-Json
$repository = Split-Path -Parent $PSScriptRoot
$commit = git -C $repository rev-parse --verify "$ExpectedCommit^{commit}"
if ($LASTEXITCODE -or $release.commit -ne $commit -or !$release.cleanTree -or !$release.selfContained -or
    $release.configuration -ne 'Release' -or $release.rid -ne 'win-x64' -or $release.version -ne '1.6.0.0' -or
    $release.runtime -ne '10.0.15') {
    throw 'RELEASE.json no coincide con la distribución Release esperada.'
}
$exe = Join-Path $target 'Dino2.Desktop.exe'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if ($version.FileVersion -ne $release.version -or !$version.ProductVersion.Contains($commit)) {
    throw "Metadatos del ejecutable incompatibles: $($version.ProductVersion)"
}
$dependencies = Get-Content -LiteralPath (Join-Path $target 'Dino2.Desktop.deps.json') -Raw | ConvertFrom-Json
$runtimeLibrary = "runtimepack.Microsoft.NETCore.App.Runtime.win-x64/$($release.runtime)"
if ($runtimeLibrary -notin $dependencies.libraries.PSObject.Properties.Name -or
    !(Test-Path -LiteralPath (Join-Path $target 'PresentationFramework.dll') -PathType Leaf)) {
    throw 'El paquete de runtime o las bibliotecas WPF no coinciden con la publicación autónoma.'
}
Write-Output "PASS SHA-256 $hash | manifiesto $($paths.Count) archivos | commit $commit | versión $($version.FileVersion)"

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. (Join-Path $PSScriptRoot 'native-file-dialog.ps1')
$fixture = (Resolve-Path -LiteralPath (Join-Path $target 'examples/turbo-l4-mapped.d4m')).Path
$savedProject = Join-Path $target 'L4-turbo-verificado.d4m'
$process = Start-Process -FilePath $exe -WorkingDirectory $target -PassThru -WindowStyle Hidden
$ui = [System.Windows.Automation.AutomationElement]
function Wait-Value([scriptblock]$Read, [string]$Description, [int]$Seconds = 25) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $value = & $Read
        if ($value) { return $value }
        Start-Sleep -Milliseconds 150
    } while ($timer.Elapsed.TotalSeconds -lt $Seconds)
    throw "No se encontró $Description."
}
function Find-Control($Root, [string]$Key, [switch]$ByName) {
    $property = if ($ByName) { $ui::NameProperty } else { $ui::AutomationIdProperty }
    $condition = [System.Windows.Automation.PropertyCondition]::new($property, $Key)
    $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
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
    if ($confirm -eq [IntPtr]::Zero) { throw 'El selector de archivos no tiene confirmación.' }
    [DialogWindows]::Confirm($dialog, $confirm)
    $null = Wait-Value { (Find-Control $editor 'StatusText').Current.Name.StartsWith($Expected) } $Expected
}
function Show-Plot([string]$Label, [int]$Index) {
    $combo = Find-Control $editor 'SignalBox'
    # Navigate the live combo and verify the requested plot by its rendered caption.
    $shellInput = New-Object -ComObject WScript.Shell
    if (!$shellInput.AppActivate($process.Id)) { throw 'No se pudo activar la aplicación extraída.' }
    $combo.SetFocus()
    $shellInput.SendKeys("{HOME}{DOWN $Index}")
    $null = Wait-Value {
        $plot = Find-Control $editor 'GeneralizedPlot'
        $plot -and $plot.Current.Name.StartsWith($Label) -and
            (Find-Control $editor 'PlotStatus').Current.Name.StartsWith('Mapa ')
    } "datos en $Label"
    Write-Output "PASS $Label"
}
try {
    $shell = Wait-Value {
        $process.Refresh()
        if ($process.HasExited) { throw 'La aplicación terminó antes de abrir.' }
        if ($process.MainWindowHandle -ne 0) { return $ui::FromHandle($process.MainWindowHandle) }
    } 'la ventana principal'
    $footer = Wait-Value { Find-Control $shell 'Dino2 1.6' -ByName } 'Dino2 1.6 en la aplicación'
    Write-Output "PASS interfaz $($footer.Current.Name) | $($shell.Current.Name)"
    Invoke-Control (Find-Control $shell 'HomeButton')
    Invoke-Control (Wait-Value { Find-Control $shell 'Multicilíndrico 4T generalizado · V, W y bóxer' -ByName } 'el acceso de Inicio')
    $editor = Wait-Value {
        $process.Refresh()
        foreach ($thread in $process.Threads) {
            foreach ($handle in [DialogWindows]::Find([uint32]$thread.Id, 'HwndWrapper')) {
                $window = $ui::FromHandle($handle)
                if ($window -and (Find-Control $window 'CreateTemplateButton')) { return $window }
            }
        }
    } 'el editor generalizado'
    Choose-File (Find-Control $editor 'Abrir…' -ByName) $fixture 'Proyecto reabierto'
    Invoke-Control (Find-Control $editor 'RunButton')
    $result = Wait-Value {
        $value = (Find-Control $editor 'StatusText').Current.Name
        if ($value.StartsWith('Simulación fallida')) { throw $value }
        if ($value.StartsWith('Convergido') -and $value.Contains('Turbo:')) { return $value }
    } 'el L4 turbo periódico' 240
    Write-Output "PASS L4 turbo | $result"
    Select-Item (Find-Control $editor 'Gráficas' -ByName)
    Show-Plot 'Mapa del compresor centrífugo' 23
    Show-Plot 'Mapa de turbina' 24
    Choose-File (Find-Control $editor 'Guardar como…' -ByName) $savedProject 'Proyecto guardado'
    Choose-File (Find-Control $editor 'Abrir…' -ByName) $savedProject 'Proyecto reabierto'
    Select-Item (Find-Control $editor 'Turbocompresores' -ByName)
    $summary = (Find-Control $editor 'TurboResultBalance').Current.Name
    if (!$summary.Contains('residuo medio')) { throw "No se reabrió el balance: $summary" }
    $runtime = ($process.Modules | Where-Object ModuleName -eq 'coreclr.dll' | Select-Object -First 1).FileName
    if ($runtime -ne (Join-Path $target 'coreclr.dll')) { throw "Runtime inesperado: $runtime" }
    Write-Output "PASS guardado y reapertura | $savedProject | $summary"
    Write-Output "PASS runtime incluido | $runtime"
    Write-Output "PASS portable ejecutado fuera del repositorio | $target"
}
finally {
    $process.Refresh()
    if (!$process.HasExited) {
        $null = $process.CloseMainWindow()
        if (!$process.WaitForExit(5000)) { $process.Kill() }
    }
    $process.Dispose()
}
