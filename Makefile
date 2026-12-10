SHELL := cmd.exe

include .github/cache.mk
include .github/sha.mk

# Lazy-once cache key - computed on first use, then cached for rest of Make invocation
CACHE_KEY = $(eval CACHE_KEY := $$(call get_cache_key))$(CACHE_KEY)

.PHONY: test test1 test-mine coverage-mine copy-assets updatecwf restore format format-all format-check class-size-mine no-regions-mine test-cache test-sha install-cli delta pr-size clean prebuild quit-vs benchmark tag-test-release test-release-flow

# You might need something like:
# export PATH="$PATH:/mnt/c/Program Files/dotnet:/mnt/c/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Current/Bin:/mnt/c/Program Files/Microsoft Visual Studio/18/Community/Common7/IDE/Extensions/TestPlatform"

# NOTE: tasks default to silenced output (unless they fail) for AI efficency.

# NOTE: Make's wildcard function doesn't support ** for recursive matching like other glob implementations.
# We must explicitly specify multiple directory depth levels to track all .cs files.
CS_FILES := $(wildcard Codescene.VSExtension.VS2022/*.cs) \
            $(wildcard Codescene.VSExtension.VS2022/**/*.cs) \
            $(wildcard Codescene.VSExtension.VS2022/**/**/*.cs) \
            $(wildcard Codescene.VSExtension.VS2022/**/**/**/*.cs) \
            $(wildcard Codescene.VSExtension.VS2022/**/**/**/**/*.cs)

PROJ_FILES_RAW := $(wildcard Codescene.VSExtension.VS2022/*.csproj) \
                  $(wildcard Codescene.VSExtension.VS2022/*.sln) \
                  $(wildcard Codescene.VSExtension.VS2022/**/*.csproj) \
                  $(wildcard Codescene.VSExtension.VS2022/**/**/*.csproj)
PROJ_FILES := $(filter-out %_wpftmp.csproj,$(PROJ_FILES_RAW))

cs-cwf.zip: cwf.version
	@pwsh.exe .github/cwf.ps1 > cs-cwf.log 2>&1 && del cs-cwf.log || (type cs-cwf.log && del cs-cwf.log && exit /b 1)

updatecwf:
	@pwsh.exe -File .github/cwf.ps1 -Local

cs-ide.zip: Codescene.VSExtension.VS2022/Codescene.VSExtension.Core/Application/Cli/CliSettingsProvider.cs
	@pwsh.exe .github/cli.ps1 > cs-ide.log 2>&1 && del cs-ide.log || (type cs-ide.log && del cs-ide.log && exit /b 1)

cs-agent.zip: Codescene.VSExtension.VS2022/Codescene.VSExtension.Core/Application/Cli/CliSettingsProvider.cs
	@pwsh.exe .github/cs-agent.ps1 > cs-agent.log 2>&1 && del cs-agent.log || (type cs-agent.log && del cs-agent.log && exit /b 1)

.copy-assets: cs-cwf.zip cs-ide.zip cs-agent.zip
	@pwsh.exe .github/copy-assets.ps1 > copy-assets.log 2>&1 && del copy-assets.log || (type copy-assets.log && del copy-assets.log && exit /b 1)
	@type nul > .copy-assets

copy-assets: .copy-assets

restore:
	@dotnet.exe restore Codescene.VSExtension.VS2022/Codescene.VSExtension.sln > restore.log 2>&1 && del restore.log || (type restore.log && del restore.log && exit /b 1)

quit-vs:
	@pwsh.exe -File .github/quit-vs.ps1 > quit-vs.log 2>&1 && del quit-vs.log || (type quit-vs.log && del quit-vs.log && exit /b 1)

prebuild: $(CS_FILES) $(PROJ_FILES) .copy-assets clean

# Build only runs if source files or assets are newer than .build-timestamp
.build-timestamp: quit-vs prebuild
	@dotnet.exe restore Codescene.VSExtension.VS2022/Codescene.VSExtension.sln > restore.log 2>&1 && del restore.log || (type restore.log && del restore.log && exit /b 1)
	@cd Codescene.VSExtension.VS2022 && MSBuild.exe Codescene.VSExtension.sln -p:Configuration=Release -v:minimal > build.log 2>&1 && del build.log || (pwsh.exe -File ..\.github\filter-build-log.ps1 -LogFile build.log && del build.log && exit /b 1)
	@echo Build completed at %date% %time% > .build-timestamp

build: .build-timestamp

test: quit-vs build
	$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/test.ps1)

# make test1 TEST=IdeServerClientTests
test1: build
	$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/test1.ps1 -TestName $(TEST))

# Runs tests for changed *Tests.cs files (per Git)
test-mine: build
	$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/test-mine.ps1)

coverage-mine: build
	$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/coverage-mine.ps1)

# Formats just the .cs files you've worked on (per Git)
format:
	$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/format-mine.ps1) > format.log 2>&1 && del format.log || (type format.log && del format.log && exit /b 1)

# Formats all files.
format-all:
	$(call call_cached,$(CACHE_KEY),dotnet.exe format Codescene.VSExtension.VS2022/Codescene.VSExtension.sln) > format.log 2>&1 && del format.log || (type format.log && del format.log && exit /b 1)

format-check:
	$(call call_cached,$(CACHE_KEY),dotnet.exe format Codescene.VSExtension.VS2022/Codescene.VSExtension.sln --verify-no-changes) > format-check.log 2>&1 && del format-check.log || (type format-check.log && del format-check.log && exit /b 1)

class-size-mine:
	@$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/check-class-size-mine.ps1)

no-regions-mine:
	@$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/check-no-regions-mine.ps1)

# iter - iterate. Good as a prompt: "iterate to success using `make iter`"
# `format` temporarily removed.
iter: build class-size-mine no-regions-mine delta test-mine test-release-flow   

install-cli:
	@pwsh.exe -Command "Set-ExecutionPolicy RemoteSigned -Scope CurrentUser -Force; Invoke-WebRequest -Uri 'https://downloads.codescene.io/enterprise/cli/install-cs-tool.ps1' -OutFile install-cs-tool.ps1; .\install-cs-tool.ps1; Remove-Item install-cs-tool.ps1"

delta:
	@if not exist "%USERPROFILE%\AppData\Local\Programs\CodeScene\cs.exe" make install-cli
	$(call call_cached,$(CACHE_KEY),pwsh.exe -File .github/delta.ps1) > delta.log 2>&1 && del delta.log || (type delta.log && del delta.log && exit /b 1)

pr-size:
	@pwsh.exe -File .github/pr-size.ps1

clean:
	@pwsh.exe -Command "Get-ChildItem \"$$env:LOCALAPPDATA\Microsoft\VisualStudio\" -Filter '*Exp' -Directory | ForEach-Object { Remove-Item \"$$_.FullName\" -Recurse -Force -ErrorAction SilentlyContinue }"

benchmark: restore cs-ide.zip
	@cd Codescene.VSExtension.VS2022 && dotnet.exe build .\Codescene.VSExtension.Core.Benchmarks\Codescene.VSExtension.Core.Benchmarks.csproj -c Release > benchmark-build.log 2>&1 && del benchmark-build.log || (type benchmark-build.log && del benchmark-build.log && exit /b 1)
	@cd Codescene.VSExtension.VS2022 && dotnet.exe run --project .\Codescene.VSExtension.Core.Benchmarks\Codescene.VSExtension.Core.Benchmarks.csproj -c Release -- $(BENCH_ARGS) > benchmark.log 2>&1 && del benchmark.log || (type benchmark.log && del benchmark.log && exit /b 1)

tag-test-release:
	@pwsh.exe -NoProfile -File tag-test-release.ps1 -Bump $(or $(BUMP),patch)

test-release-flow:
	@pwsh.exe -NoProfile -File .github/test-release-flow.ps1 > test-release-flow-pwsh.log 2>&1 && del test-release-flow-pwsh.log || (type test-release-flow-pwsh.log && del test-release-flow-pwsh.log && exit /b 1)
	@powershell.exe -NoProfile -ExecutionPolicy Bypass -File .github/test-release-flow.ps1 > test-release-flow-winps.log 2>&1 && del test-release-flow-winps.log || (type test-release-flow-winps.log && del test-release-flow-winps.log && exit /b 1)
