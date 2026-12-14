# Crimson Spider

An interactive Windows desktop overlay built with C#, Windows Forms and GDI+. A red spider made of tiny glyphs charges after your pointer on eight jointed legs. Each footstep leaves a crack that fades after two seconds. The effects let clicks pass through to your apps.

![Crimson Spider in motion](Preview.gif)

## What is new in 1.9

- Fast, heavy movement with footfalls that squash the body.
- Deeper red, and rebuilt jointed legs that stay intact through sharp turns.
- The spider ties the pointer up with its fangs, carries it to its web and examines it.
- An irregular web in the top-right corner that sags and bounces under the spider.
- Nothing stays on screen until you call it.

## How to run it

Requirements: Windows 10 or 11 with .NET Framework 4.x (included in both). Tested on Windows 11.

1. Download **CrimsonSpider-Setup.exe** from the [latest release](../../releases/latest).
2. Run it. The installer is not code-signed, so Windows SmartScreen may warn you: choose **More info**, then **Run anyway** if you trust this repository.
3. Press **Ctrl + Alt + F9** to call the spider. Press it again to send it away.

The app installs for the current user only and starts with Windows, hidden until you call it.

## Controls

- Right-click the spider wearing a Santa hat near the clock to switch modes or exit. The tray menu is in Russian.
- Leave the pointer still for ten seconds and the spider catches it. Shake the mouse back and forth twice to get it back.
- In candy hunt mode, guide the spider to 25 candies. It grows larger and heavier with each one.
- To uninstall, open Windows Settings, go to **Apps** and remove **Crimson Spider**.

## Building from source

On Windows, run Build.ps1 from Windows PowerShell. The script uses the .NET Framework 4.x C# compiler and produces the app and its installer.

Run CrimsonSpider.exe with the --smoke argument to check the app. Run CrimsonSpider-Setup.exe with --verify to extract and test the packaged app in a temporary directory. Both checks return exit code 0 on success.
