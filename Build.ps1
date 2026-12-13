[CmdletBinding()]
param([string]$OutputPath)

$ErrorActionPreference = 'Stop'
if (-not $OutputPath) {
    $OutputPath = Join-Path $PSScriptRoot 'GPT-Girl-Desktop-Pet.exe'
}
$framework = [Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()
$wpf = Join-Path $framework 'WPF'
$compiler = Join-Path $framework 'csc.exe'
$art = Join-Path $PSScriptRoot 'art'
$resources = @(Get-ChildItem -LiteralPath $art -Filter '*.png' -File | Where-Object Name -NotLike 'look-*.png' | Sort-Object Name)
if ($resources.Count -ne 80) {
    throw "Expected 80 animation PNGs, found $($resources.Count)."
}
$arguments = @(
    '/nologo', '/target:winexe', '/optimize+', '/codepage:65001',
    "/out:$OutputPath",
    "/win32icon:$(Join-Path $art 'pet.ico')",
    "/reference:$(Join-Path $wpf 'WindowsBase.dll')",
    "/reference:$(Join-Path $wpf 'PresentationCore.dll')",
    "/reference:$(Join-Path $wpf 'PresentationFramework.dll')",
    "/reference:$(Join-Path $framework 'System.Xaml.dll')",
    '/reference:System.IO.Compression.dll', '/reference:Microsoft.CSharp.dll', '/reference:System.Web.Extensions.dll', '/reference:System.Management.dll', '/reference:System.Xml.Linq.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll'
)
foreach ($resource in $resources) {
    $arguments += "/resource:$($resource.FullName),PetArt.$($resource.Name)"
}
$arguments += "/resource:$(Join-Path $PSScriptRoot 'LICENSE-Artwork.txt'),PetArt.LICENSE.txt"
$arguments += "/resource:$(Join-Path $art 'pet.ico'),PetArt.pet.ico"
$arguments += "/resource:$(Join-Path $PSScriptRoot 'scripts\ApplyUpdate.ps1'),PetApp.ApplyUpdate.ps1"
foreach ($source in 'GptGirlPet.cs', 'PetSettings.cs', 'PetSettingsWindow.cs', 'PetUpdate.cs', 'PetUpdateWindow.cs', 'PetMenuSettingsWindow.cs', 'PetMenuStyle.cs', 'PetMenuFan.cs', 'PetWindow.Menu.cs', 'PetWindow.Tray.cs', 'PetWindow.EdgeDock.cs', 'PetWindow.ChatTasks.cs', 'WindowsAppIcons.cs', 'PetBoard.cs', 'PetBoardSettingsWindow.cs', 'PetWindow.Board.cs', 'UiText.cs', 'PetMailConnection.cs', 'PetWindow.Mail.cs', 'PetWindow.Chat.cs', 'PetReminders.cs', 'PetReminderWindow.cs', 'PetWindow.Reminders.cs', 'PetQuickPrompt.cs', 'PetWindow.QuickPrompt.cs', 'PetSyncData.cs', 'PetGitHubSync.cs', 'PetSyncWindow.cs', 'PetWindow.Sync.cs') {
    $arguments += Join-Path $PSScriptRoot $source
}
& $compiler @arguments
if ($LASTEXITCODE -ne 0) {
    throw "Windows C# compiler returned $LASTEXITCODE."
}
$null = & (Join-Path $PSScriptRoot 'mail\Build-Extension.ps1')
Get-Item -LiteralPath $OutputPath
