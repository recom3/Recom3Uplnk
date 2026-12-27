# Recom3 Uplink Community 1.0

Windows desktop client for Recon Jet and Snow2. Connect one device by USB in MTP mode. Uplink requests read access to the device. It does not install software or change firmware.

## Using Uplink

- **Export GPX** saves local RIB files and converts tracks with at least 10 points to GPX. No account is required.
- **Back up maps** copies the available db_info.xml, resortinfo.db and mdmaps.zip files from MapData to a timestamped folder. It does not restore maps or download new ones.
- **Open folder** shows local files under `%LOCALAPPDATA%\Recom3\Community`. The first folder identifies the device. Activity folders are named by file content.
- **Sign in** uses your Recom3 account. **Sync activities** asks before sending all eligible activities, including GPS data and the device serial, to Recom3. Signing out clears the session. Local files remain on the PC.

Keep your local files private. Sync markers are specific to the account, device and source file. Retrying an interrupted GPX upload reuses the saved trip ID. Removing markers, using another PC or changing a RIB file can cause repeat uploads. Avoid syncing while recording.

## Build and test

Use Windows, Visual Studio with .NET desktop development, the .NET Framework 4.6.1 targeting pack and NuGet CLI. From a Visual Studio Developer PowerShell in the repository root run

```powershell
nuget restore Recom3Uplnk.sln
MSBuild.exe Recom3Uplnk.sln /t:Rebuild /p:Configuration=Release
.\Test-Community.ps1
.\Recom3Uplnk\bin\Release\Recom3Uplnk.Community.exe
```

The smoke test uses synthetic RIB data and an in-memory HTTP handler. More testing with physical Jet and Snow2 devices and the live service is needed. The reader expects the standard Internal storage/ReconApps layout and limits each activity file to 64 MiB.

For porting, start with TripConverter.cs, GisHelper.cs and XMLOutput.cs. The desktop UI uses Windows Forms and the USB reader uses Windows MediaDevices.

## License

See [LICENSE](LICENSE) and [MediaDevices license](Recom3Uplnk/MediaDevicesLicense.txt).
