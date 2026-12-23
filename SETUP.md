## Table of contents

- [Getting started](#getting-started)
- [Test releases](#test-releases)
- [Webview Framework (CWF) management](#webview-framework-cwf-management)
- [CS IDE contract bundle](#cs-ide-contract-bundle)
- [License](#license)

## Getting started

Open `Codescene.VSExtension.sln` at the repository root. The `Codescene.VSExtension` project builds one VSIX for Visual Studio 2022 (17.14 or later) and Visual Studio 2026.

All build, test and lint commands are `make` targets (`make build`, `make test`, `make iter`, `make test1 TEST=IdeServerClientTests`, ...). The Makefile only forwards to `.github/dev.ps1`, which needs PowerShell 7 (`pwsh`), `dotnet`, and `MSBuild.exe` on `PATH`.

Each step prints a start and a finish line, and its full output goes to `.logs/<step>.log` as it runs. While a step runs it prints a heartbeat every 30 seconds with the log size, and notes when the log has stopped growing. Every step has a timeout; when it is reached the whole process tree is killed and the end of the log is printed. On failure only an excerpt (compiler errors, failed tests) is printed, followed by the log path.

The downloaded assets are fetched again when they are older than their pin: `cs-cwf.zip` against `cwf.version`, `cs-ide.zip` against `CliSettingsProvider.cs`. Delete a zip to force a new download.

## Test releases

GitHub test builds use a tag that includes the commit SHA; the VSIX keeps a numeric `X.Y.Z` version only, which is the version in the tag.

| | Example |
|---|---------|
| Git tag | `v0.9.2-test.9c31e24` |
| VSIX `Identity` version | `0.9.2` |

The tagged commit does not need a manifest edit: the workflow sets the VSIX version (and `source.extension.cs`) from the tag. Merge `main` into the branch you want to ship first so the tagged commit includes the current release workflow.

Create and push a test tag from that commit:

```text
make tag-test-release BUMP=patch
```

`BUMP` is `patch`, `minor` or `major` (default `patch`) and is applied to the highest published stable release to get the test version. Or dry-run: `pwsh -File tag-test-release.ps1 -WhatIf`. Use `-NoPush` to create the tag locally only.

Prerequisites: the GitHub CLI (`gh`) installed and authenticated (`gh auth login`), and a clean git worktree.

The workflow validates that the tag matches `vX.Y.Z-test.<sha>`, that `<sha>` prefixes the tagged commit, and that the base version exceeds the previous stable release. It creates a **Pre-release** with the `.vsix` attached and never publishes to the Marketplace.

Production releases are described in [.github/RELEASING.md](.github/RELEASING.md).

Repeated test tags may reuse the same VSIX version; Visual Studio may not treat that as an upgrade between builds.

## Webview Framework (CWF) management

The Centralized Webviews Framework (CWF) used by the extension, which provides shared webview components across all supported IDEs, is maintained in a private repository.

**Note:** Access to the CWF repository requires appropriate permissions.

A normal build downloads the release pinned in `cwf.version` (at the repository root). Bumping the pin is a one-line commit to that file.

`make updatecwf` builds the sibling checkout at `../cs-webview` and copies it into the extension instead.

The release also ships `webview-schema.json` and `message-schema.json`; `.github/cwf.ps1` unpacks them to `cs-cwf/` next to the assets and fails when the release lacks them. The contract tests (`ContractWebviewTests`) validate what the extension sends to the webview, and the messages it reads from it, against these closed schemas and fail when they are missing. They are not shipped in the VSIX.

Limitations to be aware of:

- `CWF_VERSION` overrides the pin only when `.github/cwf.ps1` is run directly (for example `$env:CWF_VERSION = '2.5.9'; pwsh .github/cwf.ps1`). The build does not see environment overrides, so it will not re-run the download when only the variable changes.
- After `make updatecwf`, returning to the pinned release needs `.github/cwf.ps1` run directly, or `cs-cwf.zip` deleted so the build downloads it again.

## CS IDE contract bundle

`.github/cli.ps1` also downloads `cs-ide-contract-<RequiredDevToolVersion>.zip` (the schemas, wire manifest and fixtures published next to the CLI zips) and expands it to `cs-ide-contract/` at the repository root. The contract tests (`ContractBundle` in `Codescene.VSExtension.Core.Tests`) read it from there and fail when it is missing.

Set `CS_IDE_CONTRACT_BUNDLE` to an unpacked bundle directory or a bundle zip to use a local bundle (for example `../codescene/cli/target/cs-ide-contract`) instead of the download. `.github/cli.ps1` honours it as well.

## License

See LICENSE file.
