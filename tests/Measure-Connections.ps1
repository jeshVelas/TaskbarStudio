[CmdletBinding()]
param([ValidateRange(1,120)][int]$IdleSeconds = 30)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
if (!('DesktopProbe' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'DesktopProbe.cs') }
$exe = Join-Path $PSScriptRoot '..\src\FloatingDock\bin\Release\net10.0-windows\FloatingDock.exe'
# Measure a visible WinForms window. Enumerate owned tool windows as well as the dock.
if (!('DockTestWindows' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class DockTestWindows {
    private delegate bool Visit(IntPtr hwnd, IntPtr argument);
    [DllImport("user32")] private static extern bool EnumWindows(Visit visit, IntPtr argument);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
    public static IntPtr Find(int pid, string title) {
        IntPtr result = IntPtr.Zero;
        EnumWindows(delegate(IntPtr hwnd, IntPtr unused) {
            int owner; GetWindowThreadProcessId(hwnd, out owner);
            if (owner != pid) return true;
            var text = new StringBuilder(128);
            GetWindowText(hwnd, text, text.Capacity);
            if (text.ToString() != title) return true;
            result = hwnd; return false;
        }, IntPtr.Zero);
        return result;
    }
}
'@
}
$process = Start-Process -FilePath $exe -PassThru -WindowStyle Normal
Write-Output "FloatingDock PID=$($process.Id)"
function Named($parent, $scope, $name) {
    $byName = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $name)
    $byProcess = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
    $parent.FindFirst($scope, [Windows.Automation.AndCondition]::new($byName, $byProcess))
}
function Window($name) {
    $handle = [DockTestWindows]::Find($process.Id, $name)
    if ($handle -ne [IntPtr]::Zero) { [Windows.Automation.AutomationElement]::FromHandle($handle) }
}
function Wait-Ui([scriptblock]$predicate) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $value = & $predicate
        if ($value) { return $value }
        if ($process.HasExited) { throw 'El dock de prueba terminó antes de tiempo.' }
        Start-Sleep -Milliseconds 60
    } while ($timer.Elapsed.TotalSeconds -lt 15)
    throw "Tiempo agotado en la comprobación de escritorio: $predicate"
}
function Invoke-Button($button) {
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Open-Panel {
    Invoke-Button $connections
    $panel = Wait-Ui { Window 'Conexiones' }
    $null = Wait-Ui { $refresh = Named $panel Descendants 'Actualizar'; $refresh -and $refresh.Current.IsEnabled }
}
function Close-Panel {
    Invoke-Button $connections
    $null = Wait-Ui { !(Window 'Conexiones') }
}
function Sample($name, [int]$seconds) {
    $process.Refresh()
    $cpu = $process.TotalProcessorTime
    $timer = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds $seconds
    $process.Refresh()
    [pscustomobject]@{
        State=$name; ElapsedMs=$timer.ElapsedMilliseconds
        CpuMs=[Math]::Round(($process.TotalProcessorTime - $cpu).TotalMilliseconds,1)
        PrivateMiB=[Math]::Round($process.PrivateMemorySize64 / 1MB,2)
        WorkingSetMiB=[Math]::Round($process.WorkingSet64 / 1MB,2)
        Handles=$process.HandleCount; Threads=$process.Threads.Count
        GDI=[DesktopProbe]::GetGuiResources($process.Handle,0); USER=[DesktopProbe]::GetGuiResources($process.Handle,1)
    } | ConvertTo-Json -Compress
}
try {
    $dock = Wait-Ui { Window 'Taskbar Studio · Dock' }
    $connections = Wait-Ui { Named $dock Descendants 'Conexiones' }
    Open-Panel
    Close-Panel
    Sample 'Closed warm' 2
    Open-Panel
    Sample 'Open' 2
    Close-Panel
    for ($cycle = 0; $cycle -lt 20; $cycle++) { Open-Panel; Close-Panel }
    Sample 'Closed after 20' 2
    Sample 'Closed idle' $IdleSeconds
}
finally {
    if (!$process.HasExited) {
        $handle = [DockTestWindows]::Find($process.Id, 'Taskbar Studio · Dock')
        if ($handle -ne [IntPtr]::Zero) { $null = [DockTestWindows]::PostMessage($handle, 16, [IntPtr]::Zero, [IntPtr]::Zero) }
        else { $null = $process.CloseMainWindow() }
        if (!$process.WaitForExit(6000)) { Write-Warning 'El proceso de prueba sigue abierto.' }
    }
    $process.Dispose()
}
