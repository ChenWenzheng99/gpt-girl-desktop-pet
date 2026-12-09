[CmdletBinding()]
param(
    [string]$SourceDirectory = (Split-Path -Parent $PSScriptRoot),
    [string]$InstallDirectory = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'ChatGPTDesktopPet\GptGirl'),
    [string]$ShortcutDirectory = [Environment]::GetFolderPath('Programs'),
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
$name = 'GPT-Girl-Desktop-Pet.exe'
$source = Join-Path $SourceDirectory $name
$license = Join-Path $SourceDirectory 'LICENSE-Artwork.txt'
if (-not (Test-Path -LiteralPath $source -PathType Leaf) -or -not (Test-Path -LiteralPath $license -PathType Leaf)) {
    throw 'Extract the complete release ZIP or build the executable first.'
}

$null = New-Item -ItemType Directory -Force -Path $InstallDirectory, $ShortcutDirectory
$destination = Join-Path $InstallDirectory $name
$shortcutPath = Join-Path $ShortcutDirectory 'GPT Girl Desktop Pet.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
if ($shortcut.TargetPath -and $shortcut.TargetPath -ne $destination) {
    throw 'The Start menu shortcut is already assigned to another program.'
}
$hash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
if (-not (Test-Path -LiteralPath $destination -PathType Leaf) -or (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $hash) {
    $running = Get-Process -Name 'GPT-Girl-Desktop-Pet' -ErrorAction SilentlyContinue |
        Where-Object Path -eq $destination | Select-Object -First 1
    if ($running) { throw 'Exit GPT Girl Desktop Pet from its menu, then run Install again.' }
    $staged = Join-Path $InstallDirectory (([Guid]::NewGuid().ToString('N')) + '.tmp')
    try {
        Copy-Item -LiteralPath $source -Destination $staged
        if ((Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash -ne $hash) {
            throw 'The installation copy failed its integrity check.'
        }
        if (Test-Path -LiteralPath $destination) {
            $previous = $staged + '.previous'
            [IO.File]::Replace($staged, $destination, $previous)
            Remove-Item -LiteralPath $previous
        } else {
            [IO.File]::Move($staged, $destination)
        }
    } finally {
        if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
    }
}
if ([IO.Path]::GetFullPath($SourceDirectory) -ne [IO.Path]::GetFullPath($InstallDirectory)) {
    Copy-Item -LiteralPath $license -Destination $InstallDirectory
}
$shortcut.TargetPath = $destination
$shortcut.WorkingDirectory = $InstallDirectory
$shortcut.IconLocation = "$destination,0"
$shortcut.Save()
if (-not $NoLaunch) {
    Start-Process -FilePath $destination -WorkingDirectory $InstallDirectory
}
Write-Output "Installed GPT Girl Desktop Pet to $InstallDirectory"
