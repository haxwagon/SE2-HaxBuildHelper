# Contributing to HaxBuildHelper

Start with the [player guide](README.md) and [roadmap](ROADMAP.md). Use [Issues](https://github.com/haxwagon/SE2-HaxBuildHelper/issues) for bugs and proposals. For gameplay bugs, include the SE2 build, commit, how you launched the game, enabled plugins and the shortest reproduction you can find. Remove player names, local paths and server details from logs.

## Hook regression test

With .NET 10, set `Game2Dir` to the retail Game2 folder and `HarmonyPath` to Pulsar Modern's `0Harmony.dll` in your environment. Run `dotnet run --project tests/hook-safety -c Release`. The test patches only a method in its own process. It checks game exception frames, plugin error isolation, profile selection and log retention.

## Make a change

1. Fork the project, clone your fork and branch from `main`.
2. Install PowerShell 7, Node.js 20 or newer and the .NET 9 SDK. Run `./Test.ps1` from the repository root. These checks work without game binaries.
3. Edit the source in `native/` or `Plugin/`. Add a test for behavior changes. Run `node tools/pulsar.cjs` to refresh the generated C# in `Pulsar/`. Include those changes in the same commit. Run `node tools/pulsar.cjs --check` to catch stale files.
4. For integration changes use `./Test.ps1 -Plugin` with SE2 installed. Test in a copy of a single-player world. Follow the relevant [checklist](ROADMAP.md).
5. Open a pull request describing what changed and which checks you ran. Flag save compatibility concerns. Keep game files, build outputs, credentials and machine-specific settings out of the repository.

## Test a Pulsar source build

From a clean standalone clone run `node tools/pulsar.cjs --descriptor`. It writes `HaxBuildHelper.xml` at the root with the current commit and plugin ID. In Pulsar Modern add this folder and XML as a local source, choose Release and enable only HaxBuildHelper. Launch with source loading enabled. Disable any standalone copy of the same plugin.

No additional project arguments are needed. Check the plugin log in `%APPDATA%\SpaceEngineers2\HaxBuildHelper`. The XML is a local test descriptor. A public PluginHub entry requires a separate submission.

## Rights

Submit only work you can share under the [MIT license](LICENSE). Preserve third-party notices. The [Keen prototype helpers](licenses/Keen-prototype.txt) carry their own MIT notice. The game, SDK, game assets referenced by ID and external dependencies retain their respective terms.
