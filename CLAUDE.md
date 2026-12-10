This project is a Visual Studio extension using the classic VSSDK approach. Write code accordingly.

Don't add comments to any code you add, however keep any existing comments you find.

All commands for building, testing, linting etc are maintained at the Makefile, which forwards to `.github/dev.ps1`. Each step prints only a start line, a finish line and a heartbeat every 30 seconds; that's normal. Use a 10 minute timeout.

On failure the step prints an excerpt (compiler errors, failed tests) and the path of its full log in `.logs/`. Act on the excerpt first; if you need more, search or `tail` the log rather than reading all of it. A heartbeat saying `no new output for` several minutes means the step is probably stuck; every step is killed at its own timeout and reports `TIMEOUT`.

When you deem it necessary, run `make iter` which runs tests and linters related to the current set of Git changes.
