# Crimson Spider

An interactive Windows desktop overlay built with C#, Windows Forms and GDI+. A spider made of tiny glyphs follows your pointer on eight articulated legs. Each footstep leaves a crack that fades after two seconds. The effects let clicks pass through to your apps.

![Crimson Spider in motion](Preview.gif)

## Getting started

Download **CrimsonSpider-Setup.exe** from [Releases](../../releases/latest) and run it. The app starts hidden in the system tray and launches when you sign in to Windows.

- Press **Ctrl + Alt + F9** to show or hide the spider.
- Right-click the spider wearing a Santa hat near the clock to switch modes. The tray menu is in Russian.
- Leave the pointer still for ten seconds to see the spider wrap it in a gift sack. Shake the mouse back and forth twice to escape.
- In candy hunt mode, guide the spider to 25 candies. It grows larger and slower with each candy.

## Building from source

On Windows, run Build.ps1 from Windows PowerShell. The script uses the .NET Framework 4.x C# compiler and produces the app and its installer.

Run CrimsonSpider.exe with the --smoke argument to check the app. Run CrimsonSpider-Setup.exe with --verify to extract and test the packaged app in a temporary directory. Both checks return exit code 0 on success.
