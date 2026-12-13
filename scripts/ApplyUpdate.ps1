[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$InstallDirectory,
    [ValidateSet('en', 'zh-CN')]
    [string]$Language = 'en'
)

$ErrorActionPreference = 'Stop'
try {
    & (Join-Path $PSScriptRoot 'scripts\Install.ps1') -SourceDirectory $PSScriptRoot -InstallDirectory $InstallDirectory -InAppUpdate
} catch {
    Add-Type -AssemblyName System.Windows.Forms
    $title = if ($Language -eq 'zh-CN') { 'GPT 娘桌宠' } else { 'GPT Girl Desktop Pet' }
    $message = if ($Language -eq 'zh-CN') { '桌宠更新失败。' } else { 'The desktop pet update failed.' }
    [void][Windows.Forms.MessageBox]::Show("$message`r`n`r`n$($_.Exception.Message)", $title, 'OK', 'Error')
    exit 1
} finally {
    if ((Split-Path -Leaf $PSScriptRoot) -match '^GptGirlUpdate-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $PSScriptRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
