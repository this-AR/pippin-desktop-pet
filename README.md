# Pippin

Pippin is a small Windows desktop pet with eight characters based on original Meshy 3D models. Each pet has a distinct silent trick. The app embeds rendered views and loads only the selected pet's sheet at runtime.

![Eight pets](https://raw.githubusercontent.com/this-AR/pippin-desktop-pet/main/frames/icons.png)

## Run

Download the Windows ZIP from [Releases](https://github.com/this-AR/pippin-desktop-pet/releases), extract it, and launch `Pippin.exe`. It runs on 64-bit Windows 10 or 11 with .NET Framework 4.8. There is no installer or account. The executable is unsigned.

- **Alt+Space** shows or hides the pet.
- **Alt+M** opens the profile to rename it, choose a design, change its size, or pause movement.
- **Click** plays the selected pet's trick.
- **Drag** moves it. Right-click or use the tray icon for the menu.

If a shortcut is taken by another app, Pippin tries the same shortcut with Shift. Preferences stay in `%LOCALAPPDATA%\Pippin\settings.xml` on each user's computer.

## Build

Run `powershell -ExecutionPolicy Bypass -File .\build.ps1` from this directory on Windows. The build uses the .NET Framework C# compiler already included with Windows and the checked-in `frames/*.png`. It creates `Pippin-Windows.zip` locally. Python and Meshy are needed only to rebuild the frame sheets from the included GLB models.

The 3D model sources are `Pippin.glb` and `models/pet*.glb`. To regenerate their views, install NumPy, Numba and Pillow, then run `python bake.py`.

## Privacy and performance

Pippin runs offline. It stores only local preferences and does not transmit usage data. The eight model files are development sources and are not included in the downloadable app. A local Windows test measured about 28 MiB private memory and 0.74% total CPU over ten seconds. Usage depends on the device.
