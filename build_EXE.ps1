$folder = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = Join-Path $folder "Program.cs"
$output = Join-Path $folder "SpeakSelection.exe"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe" }

Add-Type -AssemblyName System.Speech
$speechDll = ([System.Speech.Synthesis.SpeechSynthesizer].Assembly).Location

Write-Host "Building SpeakSelection.exe..." -ForegroundColor Cyan

& $csc /nologo /optimize /target:winexe /out:"$output" `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:"$speechDll" `
    "$source"

if (Test-Path $output) {
    Write-Host "Build succeeded: $output" -ForegroundColor Green
} else {
    Write-Host "Build failed." -ForegroundColor Red
}