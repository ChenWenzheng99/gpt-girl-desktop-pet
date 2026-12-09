[CmdletBinding()]
param(
    [string]$PetExecutable = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'ChatGPTDesktopPet\GptGirl\GPT-Girl-Desktop-Pet.exe'),
    [string]$ManifestDirectory = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'ChatGPTDesktopPet\GptGirl\Mail'),
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'
$hostName = 'com.gptgirl.mail'
$addonId = 'gpt-girl-mail@chenwenzheng99.github.io'
$keyPath = "Software\Mozilla\NativeMessagingHosts\$hostName"
$manifestFile = Join-Path $ManifestDirectory "$hostName.json"

if ($Remove) {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($keyPath)
    if ($key) {
        $owned = [string]::Equals([string]$key.GetValue(''), $manifestFile, [StringComparison]::OrdinalIgnoreCase)
        $key.Dispose()
        if ($owned) { [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($keyPath, $false) }
    }
    if (Test-Path -LiteralPath $manifestFile -PathType Leaf) { Remove-Item -LiteralPath $manifestFile }
    return
}
$pet = Get-Item -LiteralPath $PetExecutable
if ($pet.PSIsContainer -or $pet.Extension -ne '.exe') { throw 'Select the updated GPT Girl Desktop Pet executable.' }
$null = New-Item -Path $ManifestDirectory -ItemType Directory -Force
$manifest = @{
    name               = $hostName
    description        = 'GPT Girl Desktop Pet mail reminders'
    path               = $pet.FullName
    type               = 'stdio'
    allowed_extensions = @($addonId)
} | ConvertTo-Json -Compress
[IO.File]::WriteAllText($manifestFile, $manifest, [Text.UTF8Encoding]::new($false))
$key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($keyPath)
try { $key.SetValue('', $manifestFile, [Microsoft.Win32.RegistryValueKind]::String) }
finally { $key.Dispose() }
Get-Item -LiteralPath $manifestFile
