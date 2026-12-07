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

## What AI (Muse) did in Milestone 2

- Added EF Core 8.0.11 + Npgsql provider wiring (`LedgerDbContext`,
  `BranchConfiguration`, `BranchRepository`), the `Branch` entity with
  its invariants, the branch service, DTOs and the `POST/GET
  /branches` endpoints.
- Hand-wrote the `AddBranches` migration and the model snapshot.
- Added domain, service and API tests (WebApplicationFactory +
  SQLite in-memory) and a migration test.
- Built the Setup screen (create + list branches, Bangla UI).
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- `dotnet add package` failed three times in a row with `Value cannot
  be null. (Parameter 'version')` for `Microsoft.EntityFrameworkCore.Design`,
  `Microsoft.AspNetCore.Mvc.Testing` and
  `Microsoft.EntityFrameworkCore.Sqlite` — the version could not be
  resolved through the sandbox proxy. Caught by reading the command
  output and the unchanged csproj files; the package references were
  added by editing the csproj files directly instead, and a plain
  `dotnet restore` was used.
- The `dotnet-ef` tool could not be downloaded in the sandbox, so the
  migration was written by hand. Caught by design, not by accident:
  the migration was verified by applying it to a scratch database in
  the verification run (see below).
- `dotnet restore` for the new packages needed a user approval that
  was still pending when the build was first verified; the approval
  was later granted and the restore completed (the first attempt
  failed with a transient NuGet service-index error, a retry
  succeeded).
- The hand-written `AddBranches` migration was not discovered by EF
  Core at first: it lacked the `[DbContext(typeof(LedgerDbContext))]`
  attribute, which EF Core's migration discovery requires. Caught by
  the migration test failing; fixed by adding the attribute.
- All 9 API tests failed at first with "Solution root could not be
  located": `WebApplicationFactory` resolves the content root from
  the `MvcTestingAppManifest.json` file in the current directory (or
  by walking up to a `.sln` file), and the throwaway runner was
  started from `/tmp`, where neither exists. Two wrong turns were
  tried first: setting the content root in the factory's
  `ConfigureWebHost` override (too late — resolution throws before
  the override runs) and the `TEST_CONTENTROOT_…` environment
  variable (the factory reads it through the web host builder's
  configuration, which does not see process environment variables).
  Fixed by running the runner's built dll with the working directory
  set to the output directory that contains the generated manifest
  file. Under `dotnet test` this is automatic.
- `dotnet test` (vstest) cannot run in this sandbox — same diagnosed
  proxy limitation as M1 (confirmed again this milestone: the
  vstest console failed to connect to the testhost process after 90
  seconds). Tests were verified by executing the test methods
  directly in a throwaway console runner (in `/tmp`, not part of the
  repo). On a normal machine `dotnet test` is the command to use.

## Verification status (Milestone 2, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 warnings,
  0 errors (all projects, including Infrastructure, Api and tests).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **33 passed, 0 failed** — 5 Guard, 10 Branch domain, 8
  Branch service, 9 Branch API (WebApplicationFactory, real
  endpoints end to end), 1 migration test (applies
  `AddBranches` to a scratch database and checks the table, columns
  and unique indexes). Verified by executing the test methods
  directly in a throwaway console runner in `/tmp` (not part of the
  repo); `dotnet test` itself still fails in this sandbox
  (vstest cannot connect to the testhost process — proxy
  limitation, same as M1).
- ✅ Secret grep: clean (only `CancellationToken`/`CreateAsync`
  false positives and `ConnectionStrings` key names; no values, no
  `.env` file, only `.env.example` files with dev placeholders).
- ⛔ No real PostgreSQL run yet: no Docker and no PostgreSQL in
  this sandbox, so the API tests use EF Core's SQLite in-memory
  database as the test double and the migration test applies the
  migration to SQLite. The PostgreSQL wiring (Npgsql, connection
  via env var) is in place but unproven against a real server —
  that is verified in M12 via `docker compose up`.
- ✅ Pushed to GitHub (see the commit history); remote verified
  with `list_commits`.
