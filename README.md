# Minerva

> *Goddess of a Thousand Works*

Minerva is a developer desktop assistant for Windows, built with .NET 10 WPF. It surfaces git workflow, pull request tracking, ticket management, environment health, and AI-assisted context into a single dark-themed shell — so everything you need is one click away without alt-tabbing between seven tools.

---

## Features

### Dashboard

The home screen aggregates your development context at a glance.

- **Stats bar** — open PR count (with awaiting-review and changes-requested breakdowns), active ClickUp task count, environment health indicator, and current branch
- **What Was I Doing?** — on load, fans out `git status` + last commit across all watched repos and shows each repo's name, current branch, last commit message, commit age, and dirty-tree badge; remembers last-session timestamp so you know how long you were away
- **AI Orientation** *(Mens)* — sends recent commits, open PRs, and active tasks to GPT-4o and returns a natural-language "here's where you left off" summary
- **Standup Generator** — collects commits and PRs, formats a standup bullet list; adds AI polish when Mens is configured; one-click copy
- **Watchdog** — polls every 30 seconds for IIS Express processes that have stopped responding (correlates PIDs via `netstat` and HTTP-pings each port) and for MSBuild failure marker files written in the last 10 minutes; surfaces amber/red alerts only when something is actually wrong

---

### Git Butler

Full-screen git workflow panel with a tabbed rail.

#### Status tab
- Live dirty-file count and current branch display
- Refresh button

#### Branches tab
- Lists all local branches with last-commit age
- Switch branch, delete local branch (with Aegis confirmation gate)
- Protected-branch guard (`main`, `master`, `develop`, `development`, `release/*`, `hotfix/*` are never offered for deletion)

#### Release tab *(cherry-pick planner)*
- Pick commits from any source branch to cherry-pick onto a target release branch
- Ordered commit list with move-up / move-down
- Copy full cherry-pick command sequence to clipboard

#### Cleanup tab *(Branch Cleanup Assistant)*
- Identifies merged and stale branches that are safe to delete
- Select-all / deselect-all; delete selected with a single Aegis-gated confirmation
- **Prune Remotes** — runs `git remote prune origin` and shows output log inline

#### Stash tab
- Lists all stashes with `stash@{N}` index badge, branch label, and message
- Create named stash from current dirty tree
- Apply (keep stash), Pop (apply + drop), Drop (with inline confirm/cancel)

#### Hotfix tab
- Source branch selector (defaults to `main`) and target branch name input
- Commit picker from the source branch
- Pre-flight step checklist that runs automatically: verify clean tree → fetch origin → verify target branch exists → cherry-pick commits → push
- Live step status icons (Pending / Running / Done / Failed / Skipped) update in real time
- Success banner on completion; Aegis approval gate before any destructive git operations

---

### Pull Requests

Unified PR list across GitHub and Azure DevOps.

- **Polling** — background service refreshes PRs on a configurable interval
- **Filtering** — filter by provider (All / GitHub / Azure DevOps) and status (All / Open / Approved / Changes Requested / Draft / Merged)
- **Search** — live text filter across title, author, source branch, and linked ticket ID
- **Group by status or ticket** — toggle pills switch the `ICollectionView` grouping between PR status and linked ticket ID at runtime; the group header shows the count and a ticket icon when in ticket mode
- **PR Body Generator** *(Mens)* — generates a structured PR title and body from the source branch name and recent commits; shows in a collapsible side panel with one-click copy
- **AI Diff Explainer** *(Mens)* — fetches the PR diff from the provider API and sends it to GPT-4o; shows a plain-English summary inline below the PR card; cached per session so re-expanding doesn't re-fetch
- **Review Assignment Nudge** *(Arachne/Slack)* — background service checks every 30 minutes for open PRs older than a configurable threshold and Slack-pings the configured reviewer handle; 24-hour cooldown per PR to avoid repeated pings

---

### Work Center

- Displays ClickUp tasks assigned to you
- Shows task name, status, and priority
- Configurable via ClickUp API token + Team ID in Settings

---

### Sulis — Environment Health Monitor

Monitors local development services and surfaces their status.

- **SQL Server** — checks Windows service state; supports custom `host,port` endpoint (e.g. `localhost,14333` for Docker SQL)
- **IIS** — Windows service health check
- **IIS Express** — process + HTTP ping health check (also surfaced on the Dashboard Watchdog card)
- **Windows services** — any additional services listed in settings
- Status levels: Healthy (green pulsing dot) → Warning (amber) → Stopped (red)
- Dashboard "All systems nominal" banner appears only when every check is green
- System tray icon reflects worst health state; critical state turns the tray icon red

---

### Deployment

Monitors and triggers CI/CD pipelines.

- **GitHub Actions** — lists workflow runs for watched repos; shows status, branch, and duration; trigger a new run with one click
- **Azure Pipelines** — lists recent pipeline runs; shows result and queued/running/completed state; queue a new build with one click
- Both providers refresh on a background interval

---

### Settings

All configuration in one place; saved to `appsettings.json`.

| Section | Fields |
|---|---|
| GitHub | Personal Access Token, Username |
| Azure DevOps | Personal Access Token, Organization, Project, Username |
| ClickUp | API Token, Team ID, Ticket ID Prefix (for branch→ticket linking) |
| Arachne (Slack) | Webhook URL |
| Review Nudge | Enable toggle, nudge-after hours, reviewer Slack handle |
| Mens (AI) | OpenAI API Key, Model ID (default `gpt-4o`) |
| Sulis | SQL Server endpoint (leave empty for local Windows service auto-detect) |
| Preferences | Show mythology tooltips (Lore system), minimize to system tray on close |

---

## Mythology & Naming

Each major subsystem has a permanent mythological name with an in-app tooltip (the *Lore* system):

| Name | Subsystem |
|---|---|
| **Aegis** | Approval gate — confirms destructive operations before executing |
| **Arachne** | Slack integration — the web that carries messages |
| **Mens** | AI layer — the mind behind the summaries and explanations |
| **Sulis** | Health monitor — the healer watching the waters |
| **The Record** | Audit log — every action recorded |
| **Quinquatria** | Release ceremony — the ritual of shipping |

---

## Tech Stack

- **.NET 10 / C# 13** — `net10.0-windows` target
- **WPF** with **MahApps.Metro 2.4.11** — dark MetroWindow shell
- **CommunityToolkit.Mvvm 8.4.2** — MVVM source generation (`[ObservableProperty]`, `[RelayCommand]`)
- **Serilog** — rolling file log to `%LOCALAPPDATA%\Minerva\logs\`
- **SQLite via Dapper** — local data store for PRs, audit log, notifications
- **OpenAI SDK** — Mens AI integration (GPT-4o)
- **System.Speech** — Windows Speech Recognition (built-in, no API key)
- **H.NotifyIcon.Wpf** — system tray

### Project structure

```
src/
  Minerva.App/        # WPF shell — ViewModels, Views, Services, Controls
  Minerva.Core/       # Shared interfaces, DTOs, models
  Minerva.Data/       # SQLite repositories
  Minerva.Git/        # Git service (wraps git CLI)
  Minerva.ClickUp/    # ClickUp API client
  Minerva.Slack/      # Slack webhook client
  Minerva.Mens/       # OpenAI wrapper
tests/
  Minerva.Tests/
```

---

## Getting Started

1. Clone the repo
2. Open `Minerva.slnx` in Visual Studio 2022+ or Rider
3. Build and run `Minerva.App`
4. Open **Settings** and add your tokens (GitHub PAT, Azure DevOps PAT, ClickUp token, OpenAI key, Slack webhook)
5. Add watched repository paths under **Settings → Git**

Minerva stores all data locally — no cloud sync, no telemetry.
