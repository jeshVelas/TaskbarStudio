$ErrorActionPreference = 'Stop'
if (!('DesktopProbe' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'DesktopProbe.cs') }
if (!('Measurements.OwnedWindow' -as [type])) { Add-Type -MemberDefinition '[System.Runtime.InteropServices.DllImport("user32")] public static extern bool ShowWindowAsync(System.IntPtr hwnd, int command); [System.Runtime.InteropServices.DllImport("user32")] public static extern bool IsIconic(System.IntPtr hwnd);' -Name OwnedWindow -Namespace Measurements }
$desktop = [DesktopProbe]::Snapshot()
$logical = [Environment]::ProcessorCount
Write-Output "Desktop=$desktop CPUs=$logical"
$session = (Get-Process -Id $PID).SessionId
if (Get-Process FloatingDock -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session) {throw 'Ya hay un dock en la sesion.'}
function Wait-Window($process) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $process.Refresh()
        if ($process.HasExited) {throw 'El proceso salio antes de mostrar ventana.'}
        if ($process.MainWindowHandle -ne 0) {return}
        Start-Sleep -Milliseconds 25
    } while ($clock.ElapsedMilliseconds -lt 6000)
    throw 'Sin ventana principal.'
}
function Close-Owned($process) {
    $process.Refresh()
    if (!$process.HasExited) {
        if (!$process.CloseMainWindow() -or !$process.WaitForExit(5000)) {throw "Cierre pendiente PID=$($process.Id)"}
    }
}
function Sample($label, [scriptblock]$operation) {
    $dock.Refresh()
    $cpu = $dock.TotalProcessorTime.TotalMilliseconds
    $t = [Diagnostics.Stopwatch]::StartNew()
    if ($operation) {& $operation}
    Start-Sleep -Milliseconds 1000
    $dock.Refresh()
    $elapsed = $t.Elapsed.TotalMilliseconds
    [pscustomobject]@{
        Scenario=$label
        ms=[math]::Round($elapsed)
        CPU_pct=[math]::Round(100*($dock.TotalProcessorTime.TotalMilliseconds-$cpu)/($elapsed*$logical),3)
        WS_MiB=[math]::Round($dock.WorkingSet64/1MB,2)
        Private_MiB=[math]::Round($dock.PrivateMemorySize64/1MB,2)
        Threads=$dock.Threads.Count
        Handles=$dock.HandleCount
        GDI=[DesktopProbe]::GetGuiResources($dock.Handle,0)
        USER=[DesktopProbe]::GetGuiResources($dock.Handle,1)
    } | ConvertTo-Csv -NoTypeInformation | Select-Object -Last 1
}
$targets = [Collections.Generic.List[Diagnostics.Process]]::new()
$start = [Diagnostics.Stopwatch]::StartNew()
$dock = Start-Process -FilePath (Join-Path $PSScriptRoot '../src/FloatingDock/bin/Release/net10.0-windows/FloatingDock.exe') -PassThru
try {
    Wait-Window $dock
    "MainHWND_ms=$($start.ElapsedMilliseconds)"
    Start-Sleep -Seconds 2
    'Scenario,ms,CPU_pct,WS_MiB,Private_MiB,Threads,Handles,GDI,USER'
    1..3 | ForEach-Object {Sample "A$_" $null}
    Sample 'C-open' {
        foreach ($index in 1..2) {
            $target = Start-Process -FilePath (Join-Path $PSScriptRoot 'Phase1.Tests/bin/Release/net10.0-windows/Phase1.Tests.exe') -ArgumentList '--window-action-target',"TBS63-$index" -PassThru
            $targets.Add($target)
            Wait-Window $target
        }
    }
    1..3 | ForEach-Object {Sample "B$_" $null}
    foreach ($mode in 6,9) {
        Sample "C-show$mode" {
            $hwnd = $targets[0].MainWindowHandle
            if (![Measurements.OwnedWindow]::ShowWindowAsync($hwnd,$mode)) {throw 'ShowWindowAsync fallo'}
            $transition = [Diagnostics.Stopwatch]::StartNew()
            while ([Measurements.OwnedWindow]::IsIconic($hwnd) -ne ($mode -eq 6)) {
                if ($transition.ElapsedMilliseconds -gt 2000) {throw 'Cambio de estado pendiente'}
                Start-Sleep -Milliseconds 10
            }
            "Show$($mode)_observed_ms=$($transition.ElapsedMilliseconds)"
        }
    }
    Sample 'C-close' {foreach ($target in $targets) {Close-Owned $target}}
} finally {
    foreach ($target in $targets) {
        try {Close-Owned $target} catch {Write-Warning $_} finally {$target.Dispose()}
    }
    $closing = [Diagnostics.Stopwatch]::StartNew()
    try {Close-Owned $dock
        $recovered = $desktop -eq [DesktopProbe]::Snapshot()
        "G_ms=$($closing.ElapsedMilliseconds) ExitCode=$($dock.ExitCode) DesktopRecovered=$recovered"
        if (!$recovered -or $dock.ExitCode -ne 0) {throw 'Fallo al recuperar el escritorio o cerrar el dock.'}
    } finally {$dock.Dispose()}
}
