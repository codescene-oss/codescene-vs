SHELL := cmd.exe

# NOTE: all logic lives in .github/dev.ps1. Each step prints one status line, writes its full output
# to .logs/<step>.log, prints a heartbeat while running and is killed after its timeout.

DEV := pwsh.exe -NoProfile -ExecutionPolicy Bypass -File .github/dev.ps1

TASKS := build test test1 test-mine coverage-mine iter format format-all format-check class-size-mine \
         no-regions-mine delta install-cli restore copy-assets quit-vs clean updatecwf benchmark

.PHONY: $(TASKS) pr-size tag-test-release

# make test1 TEST=IdeServerClientTests
# make benchmark BENCH_ARGS="--filter *Foo*"
$(TASKS):
	@$(DEV) $@

pr-size:
	@pwsh.exe -NoProfile -File .github/pr-size.ps1

tag-test-release:
	@pwsh.exe -NoProfile -File tag-test-release.ps1 -Bump $(or $(BUMP),patch)
