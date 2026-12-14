# PowerPOS win — repository instructions

## Release rule (always)

Every recompile must also be uploaded to GitHub. After any build of this app:

1. Bump the version with `..\tools\next-version.ps1 -StateFile version.json`
   (patch increments `1.0.build`; `1.0.99` rolls over to `1.1.0`, then `1.1.99` → `1.2.0`).
2. Build the installer with `powershell -ExecutionPolicy Bypass -File build-msi.ps1`,
   producing `PowerPOS-win-<version>.msi` and `PowerPOS-win-<version>.zip`.
3. Verify the exe `FileVersion`, the MSI `ProductVersion` and that the app starts.
4. Update the version strings in `README.md`, then commit every changed file and push to
   `origin main` (<https://github.com/powerplayx/PowerPOS-win>) with the stored
   Git Credential Manager credential for the `powerplayx` account.
5. Publish the GitHub release: run `tools/publish-release.ps1`. It creates the `v<version>`
   tag at the release commit, creates the GitHub Release, and uploads the MSI and ZIP assets.

A build only counts as uploaded once the Releases page shows the new `v<version>` with both
assets attached. Pushing commits or `version.json` alone does **not** create a release, and the
installer/ZIP are git-ignored, so they never reach GitHub through a normal push.

Never leave a recompiled build uncommitted, unpushed or without a published release.

## Build environment notes

- `build.ps1` and `build-msi.ps1` call `..\tools\next-version.ps1`, i.e.
  `C:\Works\tools\next-version.ps1` for this checkout; keep that sibling in place.
- `build-msi.ps1` downloads the WiX 3.14 toolset into `build\wix` on first packaging.
- The app builds with the Windows C# compiler (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`);
  no SDK or NuGet is needed.
- If WiX `light.exe` reports that it cannot create a file in the user Temp folder, point
  `TEMP` and `TMP` at `build\tmp` for the packaging command.
- `dist\` and `build\` are build output and stay untracked; `*.msi`, `*.zip` and `*.wixpdb`
  are ignored by git.
