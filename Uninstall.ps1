$installDir = "$env:ProgramFiles\SpeakSelection"
$commonStartMenu = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Speak Selection.lnk"
$commonStartup = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp\Speak Selection.lnk"

# Stop running process across all sessions
Get-Process -Name "SpeakSelection" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

# Remove shortcuts and install folder
Remove-Item -Path $commonStartMenu -Force -ErrorAction SilentlyContinue
Remove-Item -Path $commonStartup -Force -ErrorAction SilentlyContinue
Remove-Item -Path $installDir -Recurse -Force -ErrorAction SilentlyContinue

exit 0