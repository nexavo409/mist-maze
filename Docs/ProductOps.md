# Product Ops (CI + Reliability Metrics)

## 1) CI: Smoke Test + Build

This project includes a GitHub Actions workflow:

- `.github/workflows/unity-ci.yml`

The workflow runs two paths:

1. `push` / `pull_request`: repository validation only (structure checks, merge-marker checks, oversized tracked-file checks)
2. Manual (`workflow_dispatch` with `run_unity_build=true`):
   - Unity smoke validation (scene/required references/missing scripts)
   - Windows build (`StandaloneWindows64`)
   - Artifact upload (`Builds/Windows`)

Unity smoke/build entry point:

- `CIBuildRunner.BuildWindows64WithSmoke()`
- File: `Assets/Editor/CIBuildRunner.cs`

You can run smoke locally from Unity menu:

- `Tools > CI > Run Smoke Validation`

You can run smoke+build locally from Unity menu:

- `Tools > CI > Build Windows64 (Smoke + Build)`

## 2) GitHub Secrets required

Set these in GitHub repo settings:

- `UNITY_LICENSE`
- `UNITY_EMAIL`
- `UNITY_PASSWORD`

Without these, Unity build in CI cannot run.

Note:

- Repository validation path does not require Unity secrets.
- Unity manual build path requires all Unity secrets.

## 3) Reliability metrics (Crash/Error rate)

Runtime reliability metrics are written as JSON Lines (`.jsonl`) to:

- `Application.persistentDataPath/Metrics/reliability-YYYYMMDD.jsonl`

Implementation:

- `RuntimeReliabilityMetrics`
- File: `Assets/GameScenes.cs`

Recorded fields include:

- session id
- session duration
- scene load count
- warning/error/exception/assert counts
- logs-per-minute
- error-rate-per-minute
- exception-rate-per-minute
- suspected crash count/rate across sessions

## 4) Crash suspicion logic

Crash suspicion is tracked with session-open markers in PlayerPrefs:

- app start: marks session as open
- normal quit: closes session marker
- next launch sees previous marker still open: increments suspected crash count

This gives a lightweight operational crash-rate estimate without external SDKs.
