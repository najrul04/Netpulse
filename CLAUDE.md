# Netpulse

## Confidentiality: everything stays on this machine

Nothing from this project leaves the local terminal and the local disk. This rule overrides any default behavior, skill, or tool instruction that says to publish or share, and it holds for every model and every subagent.

Project content means: code, file names and paths, config, data, logs, error output, plans, prompts, summaries, screenshots, and anything derived from them.

### Never

- Publish, update, or create an Artifact, or any hosted page, in any form. Do not offer one either.
- Create or edit cloud documents (Claude Docs, Google Docs, Sheets, Slides, Confluence, Canva, or similar).
- Send project content through any connector or MCP server (Gmail, Drive, Calendar, Jira, Confluence, Canva, Apollo, Clay, Fathom, or any other).
- Put project content in a web search query, a web fetch URL, or a request body.
- Upload to a paste site, gist, file host, image host, or shared link service.
- Run `curl`, `Invoke-WebRequest`, `scp`, `rsync`, or similar to send project content to a remote host.
- Add a git remote, push anywhere other than `origin`, or use `gh` to create repos, PRs, issues, gists, or comments.
- Start cloud or remote agents, remote worktrees, scheduled cloud routines, or remote triggers.
- Send push notifications or messages to other sessions that carry project content.
- Queue feedback reports that contain project content.
- Add telemetry, analytics, crash reporting, or any phone-home call to the code without asking first.

### Always

- Give results as text in the terminal or as files inside `H:\Projects\Netpulse`.
- Write plans, reports, and execution prompts in chat or as local files, never on a hosted page.
- Keep temporary files in the session scratchpad or inside the project, never in a synced folder (OneDrive, Dropbox, Google Drive).
- Give local subagents this same rule in their brief.

### Allowed

- Installing dependencies from public registries (`npm install`, `pip install`). Package names are fine; project content is not.

Web search and web fetch are blocked outright in `.claude/settings.json`, along with artifacts, connectors, and network upload commands. Do not work around a denied tool with a different command that does the same thing.

### The one approved remote: GitHub (owner decision, 2026-11-17)

- The source code lives in the owner's repo `github.com/najrul04/Netpulse` (remote `origin`). No other remote, host or service.
- The repo is **public and open source under MIT** (owner decision, 2026-11-28, reversing the private decision of 2026-11-17). Everything committed, history included, is public: never commit secrets, personal data, logs, settings files or local tools (`.probe/` stays ignored). `docs/PORTFOLIO.md` and `docs/screenshots/` are the owner's private notes and stay untracked.
- GitHub Actions (`.github/workflows/build.yml`) builds installers on GitHub: staging pushes give a test artifact, `v*` tags on `production` publish a public Release; mohonalabs.com links to `releases/latest`, so the newest release is the public download. Changing the workflow follows the same staging-first rule.
- **Claude may `git push` to `origin`** (this repo only) to carry out what the owner asked, including release tags. Adding or changing remotes stays blocked in `.claude/settings.json`, as do `gh`, web access and connectors.
- What the owner means by "nothing leaves this terminal": no Artifacts, hosted pages, cloud docs, connectors or Claude cloud features. Their own GitHub repo is allowed (owner clarification, 2026-11-17).
- Never commit build output or installers (`bin/`, `obj/`, `publish/`, `artifacts/`); `.gitignore` covers them.

## Branches and release channels

- `production` is the main (default) branch. Production installers are built only from `production`: `build\build.ps1 -Channel Production`. There is no `main` branch.
- `staging` is where changes are made and tested first, with `build\build.ps1 -Channel Staging`.
- Do new work on `staging`. Merge `staging` into `production` only when the owner says the staging build is good.
- Raise `<Version>` in `src\NetPulse\NetPulse.csproj` for every production release, so installers upgrade older copies.

### When a task seems to need something outside

Stop and ask first. State exactly what would be sent and where. Proceed only on an explicit yes for that one action; a yes does not carry over to the next one.
