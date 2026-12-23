raYUMA v1.2 — CYCLE BILLPOSTER EDITION

BUILD
1. Keep Program.cs, Build-raYUMA.bat, and the assets folder together.
2. Double-click Build-raYUMA.bat.
3. The script compiles publish\raYUMA.exe using the Windows .NET Framework C# compiler.
4. No .NET 8 SDK or internet connection is needed to build, provided the Windows .NET Framework compiler is installed.

FIRST RUN
1. Run publish\raYUMA.exe.
2. Configure all four existing farm drag rows in FARM LOOP.
3. In CYCLE SETTINGS, capture the Flaris teleport, farm-site teleport, and buffs coordinates.
4. Set short test values first, then save settings.
5. Set Repeat cycles to 1 for the first test. Set it to 0 for infinite cycles.

CYCLE ORDER
1. Run the four existing drag actions repeatedly for the Farming duration.
2. Wait for the Break time with no automation input.
3. Left-click Flaris teleport coordinate.
4. Wait for Flaris loading delay.
5. Left-click farm-site teleport coordinate.
6. Wait for farm-site loading delay.
7. Left-click buffs coordinate.
8. Hold W for the configured duration.
9. Begin the next full farming cycle.

DEFAULTS
- Repeat cycles: 0 (infinite)
- Farming duration: 600 seconds
- Break time: 60 seconds
- Flaris loading wait: 2 seconds
- Farm-site loading wait: 2 seconds
- Hold W: 5 seconds

HOTKEYS
- F6: Start / Stop
- F7: Emergency stop and release held inputs
- F8: Capture the selected coordinate

NOTES
- The automation starts directly with the farm drag loop; it does not press V at startup.
- Repeat count counts complete cycles, not individual drag loops.
- Coordinates are screen coordinates. Keep the game window in the same screen position and resolution after capturing them.
- Settings are saved beside publish\raYUMA.exe in raYUMA-settings.xml.
