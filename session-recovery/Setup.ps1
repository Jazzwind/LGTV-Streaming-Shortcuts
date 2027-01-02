# Windows PowerShell 5.1 or PowerShell 7, x64. Run once in each user's own session.
[CmdletBinding()]
param(
    [ValidateSet('Test','Check','Install','Uninstall')]
    [string]$Mode = 'Check',
    [switch]$RetryError50
)
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitProcess -or $env:OS -ne 'Windows_NT') {
    throw 'Use 64-bit PowerShell on Windows x64.'
}

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$sid = $identity.User.Value
$taskName = "LGTV Streaming Shortcuts - Recovery $sid"
$homeDir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'LGTV-Streaming-Shortcuts\SessionRecovery'
$exe = Join-Path $homeDir 'LGTVSessionRecovery.exe'
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot 'Recovery.cs'
$retrySource = Join-Path $PSScriptRoot 'Retry50.cs'

function Invoke-RecoveryCheck([string]$Program, [string]$Argument) {
    $info = [Diagnostics.ProcessStartInfo]::new($Program, $Argument)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $run = [Diagnostics.Process]::Start($info)
    try {
        $run.WaitForExit()
        $code = $run.ExitCode
    } finally { $run.Dispose() }
    switch ($code) {
        0 { return }
        21 { throw 'Decision tests failed.' }
        22 { throw 'Check Device1, HDMI input checking, topology, streaming support and Display blanked.' }
        23 { throw 'Choose only your non-TV monitor in Win + P before checking or installing.' }
        24 { throw 'Cannot read the required LG configuration, scheduled task, or local files. See README.' }
        25 { throw 'Run this on the active, unlocked Windows desktop.' }
        26 { throw 'Invalid display binding. Reinstall to bind the displays again.' }
        default { throw "Helper returned exit code $code." }
    }
}

function New-RecoveryDefinition($Scheduler) {
    $d = $Scheduler.NewTask(0)
    $d.RegistrationInfo.Description = 'Restore the LGTV Companion listener on the active desktop.'
    $d.Principal.UserId = $sid
    $d.Principal.LogonType = 3  # Interactive token
    $d.Principal.RunLevel = 0
    $d.Settings.Enabled = $true
    $d.Settings.DisallowStartIfOnBatteries = $false
    $d.Settings.StopIfGoingOnBatteries = $false
    $d.Settings.ExecutionTimeLimit = 'PT0S'
    $d.Settings.MultipleInstances = 2
    $d.Settings.StartWhenAvailable = $true
    $d.Settings.RestartInterval = 'PT1M'
    $d.Settings.RestartCount = 3
    $logon = $d.Triggers.Create(9)
    $logon.UserId = $sid
    $logon.Delay = 'PT3S'
    foreach ($change in @(1,3,8)) { # Console connect, remote connect, unlock
        $trigger = $d.Triggers.Create(11)
        $trigger.StateChange = $change
        $trigger.UserId = $sid
        $trigger.Delay = 'PT2S'
    }
    $action = $d.Actions.Create(0)
    $action.Path = $exe
    $action.WorkingDirectory = $homeDir
    return $d
}

function Remove-RecoveryFiles {
    foreach ($leaf in @('LGTVSessionRecovery.exe','displays.txt','status.log','retry50.flag')) {
        $path = Join-Path $homeDir $leaf
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            Remove-Item -LiteralPath $path -ErrorAction Stop
        }
    }
    if ((Test-Path -LiteralPath $homeDir) -and !(Get-ChildItem -LiteralPath $homeDir -Force)) {
        [IO.Directory]::Delete($homeDir, $false)
    }
}

if ($Mode -ne 'Test') {
    $scheduler = New-Object -ComObject Schedule.Service
    $scheduler.Connect()
    $root = $scheduler.GetFolder('\')
    $existing = $root.GetTasks(1) | Where-Object { $_.Name -eq $taskName }
}

if ($Mode -eq 'Uninstall') {
    if (!$existing) { throw 'No matching task for the current user. No files removed.' }
    if ($existing.Definition.Actions.Count -ne 1 -or $existing.Definition.Actions.Item(1).Path -ne $exe) {
        throw 'Task target does not match this installation. No changes made.'
    }
    $existing.Enabled = $false
    if ($existing.State -in 2,4) { $existing.Stop(0) }
    for ($i=0; $i -lt 20 -and $existing.State -in 2,4; $i++) { Start-Sleep -Milliseconds 250 }
    if ($existing.State -in 2,4) { throw 'Cannot stop the worker. Close the process and retry.' }
    Remove-RecoveryFiles
    $root.DeleteTask($taskName, 0)
    Write-Output 'Removed the current user recovery task and its local files.'
    return
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ('lg-recovery-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
$build = Join-Path $stage 'LGTVSessionRecovery.exe'
try {
    & $compiler /nologo /platform:x64 /target:winexe /optimize+ /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll "/out:$build" $source $retrySource
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    Invoke-RecoveryCheck $build '--test'
    Write-Output 'Build and offline decision tests passed.'
    if ($Mode -eq 'Test') { return }

    Invoke-RecoveryCheck $build '--check'
    $definition = New-RecoveryDefinition $scheduler
    if ($definition.Triggers.Count -ne 4 -or $definition.Principal.RunLevel -ne 0) {
        throw 'Unexpected task definition.'
    }
    Write-Output 'TV configuration, monitor, session and task definition checked.'
    if ($Mode -eq 'Check') { return }

    if ($existing -or (Test-Path -LiteralPath $homeDir)) {
        throw 'Existing task or installation folder found. Check it before reinstalling.'
    }
    if (Get-Process -Name LGTVSessionRecovery -ErrorAction SilentlyContinue |
        Where-Object { $_.SessionId -eq [Diagnostics.Process]::GetCurrentProcess().SessionId }) {
        throw 'A recovery helper is already running on this desktop.'
    }
    Invoke-RecoveryCheck $build '--bind'
    $binding = Join-Path $stage 'displays.txt'
    [void](New-Item -ItemType Directory -Path $homeDir -Force)
    $registered = $false
    try {
        [IO.File]::Copy($build, $exe, $false)
        [IO.File]::Copy($binding, (Join-Path $homeDir 'displays.txt'), $false)
        if ($RetryError50) {
            [IO.File]::WriteAllText((Join-Path $homeDir 'retry50.flag'), '')
        }
        $task = $root.RegisterTaskDefinition($taskName, $definition, 2, $sid, $null, 3, $null)
        $registered = $true
        [void]$task.Run($null)
        Start-Sleep -Seconds 3
        if ($root.GetTask($taskName).State -ne 4) { throw 'The recovery task did not stay running.' }
    } catch {
        if ($registered) {
            $task.Enabled = $false
            if ($task.State -eq 4) { $task.Stop(0) }
            $root.DeleteTask($taskName, 0)
        }
        Remove-RecoveryFiles
        throw
    }
    Write-Output 'Recovery installed and running for this Windows user.'
} finally {
    foreach ($leaf in @('LGTVSessionRecovery.exe','displays.txt')) {
        $temporaryFile = Join-Path $stage $leaf
        if (Test-Path -LiteralPath $temporaryFile) { Remove-Item -LiteralPath $temporaryFile }
    }
    if (!(Get-ChildItem -LiteralPath $stage -Force)) { [IO.Directory]::Delete($stage, $false) }
}
