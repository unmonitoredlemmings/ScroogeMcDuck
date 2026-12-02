# Publishing an update

The stable Dalamud feed is `https://raw.githubusercontent.com/unmonitoredlemmings/ScroogeMcDuck/main/repo.json`.

1. Make and review the source changes. Increase `Version` in `ScroogeMcDuck/ScroogeMcDuck.csproj`, keeping the fourth part zero (for example `1.0.1.0`).
2. Run `./build.ps1` from the repository root. This builds against API 15, runs the tracker checks, and writes a versioned package under `dist/`.
3. Run `./scripts/Prepare-Repository.ps1`. It validates the package manifest and required files, copies the ZIP to `releases/`, and regenerates `repo.json` from the built manifest.
4. Complete the relevant checks in [TESTING.md](TESTING.md), especially when changing game-data reads or UI behavior.
5. Publish the changed source, the new `releases/ScroogeMcDuck-<version>.zip`, and `repo.json` together on `main`. Keep previously published ZIPs available. These files must be public and downloadable without signing in.
6. Check the raw feed and follow its `DownloadLinkInstall` and `DownloadLinkUpdate`. Confirm that the downloaded ZIP's manifest, DLL version, and feed version agree, then test the update in Dalamud.

Dalamud detects the increased `AssemblyVersion` and uses the feed's download URL. GitHub Pages and a separate GitHub Release are optional. GitHub Actions checks builds and produces a downloadable artifact; it does not modify the stable feed or publish a new plugin version automatically.

When Dalamud moves to another API level, deliberately update the SDK version, game API usage, build-script version check, and pinned CI distribution together. A successful build against API 15 does not establish compatibility with future game versions.
