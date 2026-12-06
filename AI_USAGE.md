# AI Usage

Honest record of where AI was used as a **development assistant**. The
final product contains no AI functionality: no LLM, no ML model, no AI
SDK, no AI service, no AI-based feature of any kind. All business logic
is deterministic code (fixed formulas, explicit rules, database
transactions). See `DECISIONS.md`.

## What AI (Muse) did in Milestone 1

- Scaffolded the solution: Clean Architecture project layout, solution
  file, project references, minimal `/health` API, xUnit project.
- Wrote the `Guard` argument-validation helper and its 5 unit tests.
- Wrote the React 18 + TypeScript (Vite) shell page and the
  `docker-compose.yml` for PostgreSQL + Redis.
- Wrote `README.md`, `DECISIONS.md` and this file.
- Verified: `dotnet build` (0 warnings, 0 errors), frontend
  `npm run build`, API smoke test (`GET /health` → 200).

## Where AI was wrong, and how it was caught

- The first scaffolding command ran in the wrong directory (the `cd`
  failed silently) and created the projects under `$HOME` instead of the
  repo. Caught by inspecting the output paths; the tree was moved into
  `backend/` and re-verified before committing.
- The Vite template installed React 19; the brief requires React 18+.
  Caught by reading `package.json`; React was pinned back to 18.3.1.
- The template's `Program.cs` (WeatherForecast + Swagger) was replaced,
  and the unused Swashbuckle/OpenAPI packages were removed, to keep the
  dependency list auditable.
- `dotnet test` (vstest) cannot run in this sandbox: the testhost's TCP
  channel to vstest is intercepted by the sandbox egress proxy — the
  testhost connects to 127.0.0.1 but lands on the proxy, which returns
  non-JSON bytes, so the run aborts after the connection timeout. This
  was diagnosed from the vstest diagnostic logs, not guessed. It is an
  environment limitation, not a code failure. The tests were instead
  verified by executing the test methods directly in a throwaway console
  runner (in `/tmp`, not part of the repo): all 5 `GuardTests` passed.
  On a normal machine `dotnet test` is the command to use.

## AI usage policy for this project

- AI writes, reviews, debugs and explains code. AI never decides
  business rules at runtime.
- Every AI-written piece is built, tested and verified before it is
  committed. Nothing is claimed complete without verification.
- This file is updated in every milestone with what AI did and where it
  was wrong.
