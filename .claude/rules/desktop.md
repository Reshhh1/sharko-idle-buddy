---
paths:
  - "**/*.py"
  - "**/*.cs"
  - "**/*.ps1"
---
# Desktop rules (load only when Claude touches Python, C# or PowerShell files)
- Keep pure logic (maths, layout, state machines) out of window code, so it can be tested headless without opening a window.
- One module per job (capture, tray, window, settings...), each with a header comment: what it does, its public functions.
- Settings live in one file (e.g. settings.json via one settings module). Read that module before adding an option.
- Verify with the unit tests first, then a live check script with a safety quit; a screenshot only for how it looks.
- Never read recordings, media, `*.exe`, `bin/`, `obj/` or `__pycache__/` (settings.json denies them): list or grep instead.
- New code only runs after the app restarts. Say so in the reply instead of claiming a fix works in the running app.
