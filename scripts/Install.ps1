[CmdletBinding()]
param(
    [string]$SourceDirectory,
    [string]$InstallDirectory = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'ChatGPTDesktopPet\GptGirl'),
    [string]$ShortcutDirectory = [Environment]::GetFolderPath('Programs'),
    [switch]$NoLaunch,
    [switch]$InAppUpdate
)

$ErrorActionPreference = 'Stop'
if (!$SourceDirectory) { $SourceDirectory = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path) }
$SourceDirectory = [IO.Path]::GetFullPath($SourceDirectory)
$InstallDirectory = [IO.Path]::GetFullPath($InstallDirectory)
$name = 'GPT-Girl-Desktop-Pet.exe'
$destination = Join-Path $InstallDirectory $name
$mailSource = Join-Path $SourceDirectory 'mail'
$mailDestination = Join-Path $InstallDirectory 'Mail'

$files = @(
    @{ Source = Join-Path $SourceDirectory $name; Target = $destination },
    @{ Source = Join-Path $SourceDirectory 'LICENSE-Artwork.txt'; Target = Join-Path $InstallDirectory 'LICENSE-Artwork.txt' }
)
if (Test-Path -LiteralPath $mailSource -PathType Container) {
    foreach ($asset in @('Enable-MailReminders.cmd', 'Register-MailBridge.ps1', 'GPT-Girl-Mail-Reminders.xpi')) {
        $files += @{ Source = Join-Path $mailSource $asset; Target = Join-Path $mailDestination $asset }
    }
}
$browserSource = Join-Path $SourceDirectory 'browser'
$browserDestination = Join-Path $InstallDirectory 'Browser'
if (Test-Path -LiteralPath $browserSource -PathType Container) {
    $browserFiles = @(
        'Enable-ChatGPT-Tasks.cmd',
        'Register-ChatGptTaskBridge.ps1',
        'chatgpt-tasks\manifest.json',
        'chatgpt-tasks\background.js',
        'chatgpt-tasks\popup.html',
        'chatgpt-tasks\popup.js'
    )
    foreach ($asset in $browserFiles) {
        $files += @{ Source = Join-Path $browserSource $asset; Target = Join-Path $browserDestination $asset }
    }
}
foreach ($file in $files) {
    if (!(Test-Path -LiteralPath $file.Source -PathType Leaf)) {
        throw "Missing installation file: $($file.Source). Extract the complete ZIP or build the program first."
    }
}

if (!('GptGirlInstallerWindows' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class GptGirlInstallerWindows
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rectangle { public int Left, Top, Right, Bottom; }

    private delegate bool WindowCallback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rectangle bounds);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    public static IntPtr FindPetWindow(int processId)
    {
        return FindPetWindow(processId, true);
    }

    public static IntPtr FindPetWindow(int processId, bool visibleOnly)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr window, IntPtr ignored)
        {
            int owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner != processId || (visibleOnly && !IsWindowVisible(window))) return true;

            var name = new StringBuilder(80);
            GetClassName(window, name, name.Capacity);
            if (!name.ToString().StartsWith("HwndWrapper", StringComparison.Ordinal)) return true;

            var title = new StringBuilder(120);
            GetWindowText(window, title, title.Capacity);
            if (title.ToString() != "GPT Girl Desktop Pet" && title.ToString() != "GPT \u5a18\u684c\u5ba0") return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    public static bool RequestClose(IntPtr window, int processId)
    {
        int owner;
        GetWindowThreadProcessId(window, out owner);
        return owner == processId && PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
    }
}
'@
}

function Get-PetProcesses {
    Get-Process -Name 'GPT-Girl-Desktop-Pet' -ErrorAction SilentlyContinue |
        Where-Object { $_.SessionId -eq $installerSession -and $_.Path -and [IO.Path]::GetFullPath($_.Path) -eq $destination }
}

function Get-InstalledPet {
    foreach ($process in Get-PetProcesses) {
        $window = [GptGirlInstallerWindows]::FindPetWindow($process.Id, $false)
        if ($window -ne [IntPtr]::Zero) { return @{ Process = $process; Window = $window } }
    }
}

function Request-PetExit($pet) {
    if (!$pet -or $pet.Process.HasExited) { return }
    if (![GptGirlInstallerWindows]::RequestClose($pet.Window, $pet.Process.Id) -and !$pet.Process.HasExited) {
        throw 'Could not ask the installed desktop pet to close.'
    }
    if (!$pet.Process.WaitForExit(10000)) {
        throw 'Desktop pet is still busy. Close its open dialogs and run Install again.'
    }
}

function Wait-ForPetWindow($process, [bool]$hidden = $false) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while (!$process.HasExited -and $clock.Elapsed.TotalSeconds -lt 15) {
        $window = [GptGirlInstallerWindows]::FindPetWindow($process.Id, !$hidden)
        if ($window -ne [IntPtr]::Zero) { return $window }
        Start-Sleep -Milliseconds 120
    }
    throw 'The installed build did not open its desktop window.'
}

function Start-InstalledPet([bool]$hidden) {
    $options = @{ FilePath = $destination; WorkingDirectory = $InstallDirectory; PassThru = $true }
    if ($hidden) { $options.ArgumentList = '--hidden' }
    Start-Process @options
}

function Restore-PetPosition([IntPtr]$window) {
    if (!$hasOldPosition) { return }
    $bounds = [GptGirlInstallerWindows+Rectangle]::new()
    if ([GptGirlInstallerWindows]::GetWindowRect($window, [ref]$bounds)) {
        $top = $oldPosition.Bottom - ($bounds.Bottom - $bounds.Top)
        [void][GptGirlInstallerWindows]::SetWindowPos($window, [IntPtr]::Zero, $oldPosition.Left, $top, 0, 0, 0x15)
    }
}

function Set-InstalledFile($file) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        try {
            if (Test-Path -LiteralPath $file.Target -PathType Leaf) {
                [IO.File]::Replace($file.Stage, $file.Target, $file.Backup)
            } else {
                [IO.File]::Move($file.Stage, $file.Target)
            }
            return
        } catch [IO.IOException] {
            # Native messaging hosts can briefly hold the executable after the desktop window exits.
            $code = $_.Exception.HResult -band 0xFFFF
            if ($code -notin @(32, 33) -or $clock.Elapsed.TotalSeconds -ge 8) { throw }
            Start-Sleep -Milliseconds 180
        }
    }
}

$installerSession = (Get-Process -Id $PID).SessionId
if ($InAppUpdate -and !(Test-Path -LiteralPath $destination -PathType Leaf)) {
    throw 'The running desktop pet was not found at the update destination.'
}
$null = New-Item -ItemType Directory -Force -Path $InstallDirectory
if (!$InAppUpdate) { $null = New-Item -ItemType Directory -Force -Path $ShortcutDirectory }
$lockPath = Join-Path $InstallDirectory '.install.lock'
try {
    $installLock = [IO.File]::Open($lockPath, 'OpenOrCreate', 'ReadWrite', 'None')
} catch [IO.IOException] {
    throw 'Another desktop pet installer is already running for this location.'
}

$stage = Join-Path $InstallDirectory ('.install-' + [Guid]::NewGuid().ToString('N'))
$changed = [Collections.Generic.List[hashtable]]::new()
$applied = [Collections.Generic.List[hashtable]]::new()
$oldPet = $null
$newProcess = $null
$hasOldPosition = $false
$oldPosition = [GptGirlInstallerWindows+Rectangle]::new()
$keepBackup = $false
$stoppedOldPet = $false
$wasHidden = $false
try {
    if ($InAppUpdate) {
        $installedVersion = [Reflection.AssemblyName]::GetAssemblyName($destination).Version
        $incomingVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $SourceDirectory $name)).Version
        if ($incomingVersion -le $installedVersion) {
            throw 'The downloaded version is no longer newer than the installed version.'
        }
    } else {
        $shortcutPath = Join-Path $ShortcutDirectory 'GPT Girl Desktop Pet.lnk'
        $shell = New-Object -ComObject WScript.Shell
        $shortcut = $shell.CreateShortcut($shortcutPath)
        if ($shortcut.TargetPath -and $shortcut.TargetPath -ne $destination) {
            throw 'The Start menu shortcut is already assigned to another program.'
        }
    }

    $null = New-Item -ItemType Directory -Path $stage
    foreach ($file in $files) {
        $hash = (Get-FileHash -LiteralPath $file.Source -Algorithm SHA256).Hash
        if ((Test-Path -LiteralPath $file.Target -PathType Leaf) -and
            (Get-FileHash -LiteralPath $file.Target -Algorithm SHA256).Hash -eq $hash) { continue }

        $file.Stage = Join-Path $stage ('new-' + $changed.Count)
        $file.Backup = Join-Path $stage ('previous-' + $changed.Count)
        Copy-Item -LiteralPath $file.Source -Destination $file.Stage
        if ((Get-FileHash -LiteralPath $file.Stage -Algorithm SHA256).Hash -ne $hash) {
            throw "Could not verify the staged copy of $($file.Source)."
        }
        $file.Hash = $hash
        $changed.Add($file)
    }
    $wasInstalled = Test-Path -LiteralPath $destination -PathType Leaf
    $updatesExecutable = @($changed | Where-Object { $_.Target -eq $destination }).Count -ne 0
    if ($updatesExecutable) {
        $startup = [Diagnostics.Stopwatch]::StartNew()
        $oldPet = Get-InstalledPet
        while (!$oldPet -and (Get-PetProcesses) -and $startup.Elapsed.TotalSeconds -lt 3) {
            Start-Sleep -Milliseconds 100
            $oldPet = Get-InstalledPet
        }
        if ($oldPet) {
            $wasHidden = ![GptGirlInstallerWindows]::IsWindowVisible($oldPet.Window)
            $hasOldPosition = [GptGirlInstallerWindows]::GetWindowRect($oldPet.Window, [ref]$oldPosition)
            Request-PetExit $oldPet
            $stoppedOldPet = $true
        }
    }

    foreach ($file in $changed) {
        $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $file.Target)
        Set-InstalledFile $file
        $applied.Add($file)
        if ((Get-FileHash -LiteralPath $file.Target -Algorithm SHA256).Hash -ne $file.Hash) {
            throw "Could not verify the installed copy of $($file.Target)."
        }
    }

    if (!$NoLaunch -and !(Get-InstalledPet)) {
        $anotherCopy = Get-Process -Name 'GPT-Girl-Desktop-Pet' -ErrorAction SilentlyContinue |
            Where-Object { $_.SessionId -eq $installerSession -and $_.Path -and [IO.Path]::GetFullPath($_.Path) -ne $destination -and
                [GptGirlInstallerWindows]::FindPetWindow($_.Id, $false) -ne [IntPtr]::Zero } |
            Select-Object -First 1
        if ($anotherCopy -and $InAppUpdate) {
            throw 'Another copy of the desktop pet opened during the update.'
        }
        if ($anotherCopy) {
            Write-Warning 'Another copy of the pet is open. Start the newly installed copy from the Start menu after closing it.'
        } else {
            $newProcess = Start-InstalledPet $wasHidden
            Restore-PetPosition (Wait-ForPetWindow $newProcess $wasHidden)
        }
    }

    if (!$InAppUpdate) {
        $shortcut.TargetPath = $destination
        $shortcut.WorkingDirectory = $InstallDirectory
        $shortcut.IconLocation = "$destination,0"
        $shortcut.Save()
    }

    if ($wasInstalled -and $changed.Count -eq 0) {
        Write-Output "GPT Girl Desktop Pet is already installed with these files at $InstallDirectory"
    } elseif ($wasInstalled) {
        Write-Output "Updated GPT Girl Desktop Pet at $InstallDirectory"
    } else {
        Write-Output "Installed GPT Girl Desktop Pet to $InstallDirectory"
    }
} catch {
    $failure = $_
    try {
        if ($newProcess -and !$newProcess.HasExited) {
            # Only this installer-owned launch may be stopped forcibly during rollback.
            $newWindow = [GptGirlInstallerWindows]::FindPetWindow($newProcess.Id, $false)
            if ($newWindow -ne [IntPtr]::Zero) {
                [void][GptGirlInstallerWindows]::RequestClose($newWindow, $newProcess.Id)
            }
            if (!$newProcess.WaitForExit(1800)) {
                Stop-Process -Id $newProcess.Id -ErrorAction Stop
                if (!$newProcess.WaitForExit(3500)) { throw 'Could not stop the failed launch.' }
            }
        }
        for ($i = $applied.Count - 1; $i -ge 0; $i--) {
            $file = $applied[$i]
            if (Test-Path -LiteralPath $file.Backup -PathType Leaf) {
                [IO.File]::Replace($file.Backup, $file.Target, (Join-Path $stage "failed-$i"))
            } else {
                Remove-Item -LiteralPath $file.Target
            }
        }
        if ($stoppedOldPet -and !$NoLaunch) {
            $previous = Start-InstalledPet $wasHidden
            Restore-PetPosition (Wait-ForPetWindow $previous $wasHidden)
        }
    } catch {
        $keepBackup = $true
        throw "The update failed and recovery needs attention. The recovery files were kept in $stage. $($_.Exception.Message)"
    }
    throw $failure
} finally {
    $installLock.Dispose()
    if (!$keepBackup -and (Test-Path -LiteralPath $stage -PathType Container)) {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}
