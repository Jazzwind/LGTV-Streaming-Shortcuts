# Creates local shortcuts only. No TV commands are executed.
[CmdletBinding()]
param(
    [ValidateRange(1, 9999)]
    [int]$DeviceNumber = 1,
    [string]$AppPath,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'Shortcuts'),
    [ValidateSet('zh', 'en')]
    [string]$Language = $(if ((Get-UICulture).TwoLetterISOLanguageName -eq 'zh') { 'zh' } else { 'en' })
)

$ErrorActionPreference = 'Stop'
if (-not $AppPath) {
    $programRoot = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
    $AppPath = Join-Path $programRoot 'LGTV Companion\LGTV Companion.exe'
}

$app = Get-Item -LiteralPath $AppPath -ErrorAction Stop
if ($app -isnot [System.IO.FileInfo] -or $app.Name -ne 'LGTV Companion.exe') {
    throw 'Provide the path to the installed LGTV Companion.exe.'
}

$folder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$device = "Device$DeviceNumber"
$actions = @(
    @{ zh='1  电视也显示'; en='1  Show TV picture'; command='-screenon' }
    @{ zh='2  只熄灭电视面板'; en='2  Blank TV panel'; command='-screenoff' }
)
foreach ($action in $actions) {
    $action.file = Join-Path $folder ($action[$Language] + '.lnk')
    if (Test-Path -LiteralPath $action.file) {
        throw "Shortcut already exists. Choose another -OutputDirectory or move it first: $($action.file)"
    }
}

$shell = New-Object -ComObject WScript.Shell
[void][System.IO.Directory]::CreateDirectory($folder)
foreach ($action in $actions) {
    $link = $shell.CreateShortcut($action.file)
    $link.TargetPath = $app.FullName
    $link.WorkingDirectory = $app.DirectoryName
    $link.Arguments = "$($action.command) $device"
    $link.Description = "$($action[$Language]) ($device)"
    $link.IconLocation = "$($app.FullName),0"
    $link.Save()
    Write-Output $action.file
}
