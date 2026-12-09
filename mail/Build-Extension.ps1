[CmdletBinding()]
param([string]$OutputPath = (Join-Path $PSScriptRoot 'GPT-Girl-Mail-Reminders.xpi'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$source = Join-Path $PSScriptRoot 'thunderbird'
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
$temporary = $destination + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
$backup = $temporary + '.previous'
try {
    [IO.Compression.ZipFile]::CreateFromDirectory($source, $temporary, [IO.Compression.CompressionLevel]::Optimal, $false)
    if ([IO.File]::Exists($destination)) {
        [IO.File]::Move($destination, $backup)
        try {
            [IO.File]::Move($temporary, $destination)
        } catch {
            if (-not [IO.File]::Exists($destination)) { [IO.File]::Move($backup, $destination) }
            throw
        }
        [IO.File]::Delete($backup)
    } else {
        [IO.File]::Move($temporary, $destination)
    }
} finally {
    if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
}
Get-Item -LiteralPath $destination
