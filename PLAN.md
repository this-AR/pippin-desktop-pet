# Pippin • Windows desktop companion

## Experience

1. Extract a small ZIP and double-click Pippin.exe on Windows 10 or 11. No installer, startup entry, account, server or administrator access. Start visible near the bottom right, with Pippin as the editable default name.
2. A tiny cream bunny with peach cheeks and a green sprout floats over ordinary windows. Keep the background fully transparent, preserve keyboard focus, and let clicks outside its silhouette through. Give it a soft bob, ear flicks, blinks, occasional hops, sleepy moments and an affectionate response to a click.
3. Wander gently between destinations within the monitor work area. Keep clear of the taskbar, support dragging to another display, and recover from display changes. Offer a stay option and a pause for people who prefer stillness.
4. Alt+Space hides or restores the companion. Alt+M opens a small profile showing name and mood with rename, size and movement controls. Right-click or use the notification area for recovery and exit. Explain shortcut conflicts and provide alternatives. Release shortcuts on exit.
5. Store settings per Windows user under LocalAppData. Never include personal state in the shared ZIP. Keep all runtime behavior offline and silent.

## Delivery plan and interfaces

* GPT-6 Sol / shell owns App.cs, the single-instance WinForms message loop, layered window, animation scheduler, tray, shortcuts, settings and integration. Target C# 5 with inbox .NET Framework 4.8, x64. Use a small reusable alpha surface and stop the animation timer while hidden. Aim for under 50 MiB private memory and under 1% total CPU on this laptop. Measure and report actual usage.
* GPT-6 Sol / art owns Art.cs and the icon. Draw an original articulated character with GDI+ paths, expressive poses and small effects. Keep the drawing boundary replaceable. If Meshy connects, generate a reference-based model, inspect its appearance and bake compact imagery for distribution. Keep source models outside the ZIP.
* GPT-6 Sol / profile owns Profile.cs. Provide a polished keyboard-accessible profile and local preferences. Shell owns saving and applying changes.
* Review and release. Compile with the system compiler, check transparency and poses in a contact sheet, exercise visibility, renaming, persistence, movement, duplicate launch and cleanup where supported. Inspect resource use and packaging. Include a short guide and report any environment limits. No signing certificate is assumed.

## Shared contract

Global namespace. Art.Draw(Graphics g, float seconds, string action, float progress, bool left, int design) draws in a transparent 160 by 160 logical square. Action names are idle, hop, love, sleep, wave. Progress is 0 to 1. App scales the surface. Profile.ShowEditor(string name, string mood, int size, bool roam, bool paused, string shortcuts, int design) returns a ProfileResult with public fields Name, Size, Roam, Paused, Design or null on cancel. Sizes are 112, 160 and 208 pixels. Profile is modal and single-instance.


## Final design and build

Alt+M opens a live design preview. Choices persist as 0 Sprout bunny, 1 Ginger kitten, 2 Berry panda, 3 Meshy bunny (default). Additional choices are 4 Ember dragon, 5 Orbit bot, 6 Midnight wolf and 7 Beat shark. All eight are included. Stay here and Let my pet wander control one setting. Shift is added to a shortcut only when registration fails. The tray shows current bindings.

Meshy MCP generated eight textured T2.5 models. The default uses Pippin.glb and the others use models/pet<ID>.glb. Run python bake.py with NumPy, Numba and Pillow to regenerate frames. The executable decodes a single 5 by 3 sheet of 208 px views, about 2.48 MiB of raw pixels, and a small preview strip on demand. Opening the profile never decodes all eight sheets. Click to play a 2.4-second trick. Each trick can also occur spontaneously. Run .\build.ps1 -Preview to check pose boundaries and regenerate the lineup and preview frames.

Run .\build.ps1 with PowerShell on 64-bit Windows to build the app and archive. Run .\build.ps1 -Test for the isolated GUI test. It posts shortcut messages to the test window, checks movement, hide and restore, changes the profile and reloads the saved settings. The test records a profile preview in art-preview/smoke. For manual checks, try each look on a light and dark desktop, drag across displays, verify click reactions and close from the tray. Recheck shortcuts on machines with a launcher already bound to Alt+Space.
