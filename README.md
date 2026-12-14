# Speak Selection

A lightweight Windows system tray utility that reads highlighted text aloud using Windows Speech Synthesis (`Ctrl + Shift + S`), complete with an interactive Stop banner, voice switcher, speed controls, and machine-wide PDQ Deploy scripts.

## Features
- **Global Hotkey:** Highlight text in any application and press `Ctrl + Shift + S` (or right-click the tray icon -> *Read Selected Text*).
- **Interactive Stop Banner:** Non-intrusive bottom-right popup with an immediate **Stop** button.
- **Voice & Speed Controls:** Right-click the tray icon to switch between installed Windows voices (including unlocked OneCore voices) with instant audio preview and adjustable reading speed.
- **Enterprise Deployment Ready:** Includes machine-wide `Install.ps1` and `Uninstall.ps1` scripts designed for PDQ Deploy or manual administrative installation.

## Quick Start (Pre-built Release)
1. Download `SpeakSelection.exe`, `Install.ps1`, and `Uninstall.ps1` from the **Releases** page.
2. Run `Install.ps1` in an elevated PowerShell prompt to install to `C:\Program Files\SpeakSelection`, unlock Windows OneCore voices, and register All-Users Start Menu and Startup shortcuts.
   *(Note: Because the executable is unsigned, Windows SmartScreen may prompt you before running it, or you can compile it directly from source below.)*

## Build from Source
No Visual Studio or external SDK required—uses the built-in Windows .NET Framework 4.x compiler:

    powershell -ExecutionPolicy Bypass -File .\build_EXE.ps1

## PDQ Deploy Setup
1. Stage `SpeakSelection.exe`, `Install.ps1`, and `Uninstall.ps1` in your PDQ Repository.
2. **Install Package:**
   - **Step 1 (PowerShell):** Run `& '.\Install.ps1'` and attach `SpeakSelection.exe` in the **Files** field.
   - **Step 2 (Optional Command):** Run `start "" "%ProgramFiles%\SpeakSelection\SpeakSelection.exe"` with **Options -> Run As** set to `Logged on User` and **Conditions -> Logged On State** set to `Only run if a user is logged on`.
3. **Uninstall Package:**
   - **Step 1 (PowerShell):** Run `& '.\Uninstall.ps1'`.
