[CmdletBinding()]
param(
    [string]$Executable = (Join-Path (Split-Path $PSScriptRoot -Parent) 'GPT-Girl-Desktop-Pet.exe')
)

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $Executable).ProviderPath
$manifest = Join-Path $PSScriptRoot 'com.gptgirl.chat_tasks.json'
@{
    name = 'com.gptgirl.chat_tasks'
    description = 'GPT Girl Desktop Pet ChatGPT task notification relay'
    path = $exe
    type = 'stdio'
    allowed_origins = @('chrome-extension://eponaffgkanplcaiokgcpfpcimeonjja/')
} | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding ASCII

foreach ($provider in @('Google\Chrome', 'Microsoft\Edge')) {
    $location = "HKCU:\Software\$provider\NativeMessagingHosts\com.gptgirl.chat_tasks"
    $null = New-Item -Path $location -Force
    Set-Item -LiteralPath $location -Value $manifest
}
Write-Output "Browser extension folder: $(Join-Path $PSScriptRoot 'chatgpt-tasks')"
