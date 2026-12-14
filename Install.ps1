$sourceFolder = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceExe = Join-Path $sourceFolder "SpeakSelection.exe"

if (-not (Test-Path $sourceExe)) {
    Write-Error "SpeakSelection.exe not found in $sourceFolder"
    exit 1
}

$installDir = "$env:ProgramFiles\SpeakSelection"
$installedExe = Join-Path $installDir "SpeakSelection.exe"
$commonStartMenu = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Speak Selection.lnk"
$commonStartup = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp\Speak Selection.lnk"

# 1. Stop existing instance
Get-Process -Name "SpeakSelection" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

# 2. Unlock Windows OneCore Voices for SAPI5 (32-bit & 64-bit)
$paths = @(
    "HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens",
    "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Speech\Voices\Tokens"
)
$sourcePath = "HKLM:\SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens"

if (Test-Path $sourcePath) {
    Get-ChildItem $sourcePath | ForEach-Object {
        $voiceName = $_.PSChildName
        foreach ($target in $paths) {
            if (Test-Path $target) {
                $dest = Join-Path $target $voiceName
                if (-not (Test-Path $dest)) {
                    New-Item -Path $dest -Force | Out-Null
                    Copy-Item -Path $_.PSPath -Destination $target -Recurse -Force | Out-Null
                }
            }
        }
    }
}

# 3. Copy executable
New-Item -ItemType Directory -Path $installDir -Force | Out-Null
Copy-Item -Path $sourceExe -Destination $installedExe -Force

# 4. Create All-Users Start Menu and Startup shortcuts
$wsh = New-Object -ComObject WScript.Shell
foreach ($lnkPath in @($commonStartMenu, $commonStartup)) {
    $sc = $wsh.CreateShortcut($lnkPath)
    $sc.TargetPath = $installedExe
    $sc.WorkingDirectory = $installDir
    $sc.Description = "Speak Selection System Tray Utility"
    $sc.Save()
}

exit 0