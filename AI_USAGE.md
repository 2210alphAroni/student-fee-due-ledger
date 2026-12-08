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

## What AI (Muse) did in Milestone 3

- Added the `Program` and `Course` entities (aggregate with
  invariants), the program service, DTOs and the `POST/GET
  /programs` and `PATCH /courses/{id}` endpoints.
- Added EF Core configurations, the `ProgramRepository`, the
  hand-written `AddPrograms` migration and the model snapshot.
- Added domain, service and API tests (WebApplicationFactory +
  SQLite in-memory) and extended the migration test to two
  migrations.
- Built the Setup screen section for programs (create with courses,
  list with current fees, change a course fee, Bangla UI).
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- The first version of `ProgramRepository.IsUniqueViolation` had
  tangled boolean logic (mixed `&&`/`||` across the PostgreSQL and
  SQLite message checks) that would have matched the wrong index.
  Caught by re-reading the code before building; rewritten as a
  clean per-index check (PostgreSQL index name, or the exact
  SQLite "UNIQUE constraint failed" text).
- The first `ProgramResponse.From` sorted courses by creation
  timestamp with a name tiebreak — two courses share one timestamp,
  so the tiebreak reordered them alphabetically (Backend before
  Frontend) and the API tests failed. Caught by the tests; fixed by
  storing an explicit `Position` column set at creation time.
- `GET /programs` returned 500 even on an empty list. Caught by
  the API tests; diagnosed with a throwaway probe that ran the
  real `ListAsync` query: SQLite cannot translate `ORDER BY` on
  `DateTimeOffset` (`NotSupportedException`). Fixed by ordering
  programs by name instead (deterministic on every provider).
- The global-namespace trap: the API's entry-point class is
  `Program` in the global namespace, and a global-namespace member
  wins over `using` directives. The test files' bare `Program`
  resolved to the API entry point, not the domain entity
  (`'Program' does not contain a definition for 'Create'`, and
  the fake repository "did not implement" the interface). Two
  wrong turns: a `using Program = ...` alias is itself illegal
  (CS0576 — the alias name conflicts with the global type), and
  fully qualifying only the fake left the domain tests broken.
  Fixed with a differently-named alias (`DomainProgram`) in the
  domain tests and fully qualified names in the fake repository.
  Recorded here so M4+ does not repeat it: never name a domain
  type `Program` in a test file without qualifying it.
- `/tmp` was wiped between milestones, so the M2 throwaway test
  runner was gone; it was recreated from scratch for M3
  (`/tmp/m3-test-runner`). The runner is a throwaway in both
  cases — never part of the repo.

## Verification status (Milestone 3, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 warnings,
  0 errors.
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **92 passed, 0 failed** — 33 from M1/M2 (regression)
  plus 59 new: 16 Program domain, 23 Program service, 18 Program
  API (WebApplicationFactory, real endpoints end to end), 2
  migration tests (both migrations applied to a scratch database;
  history count 2; programs/courses tables usable). Verified by
  executing the test methods directly in a throwaway console
  runner in `/tmp` (not part of the repo); `dotnet test` itself
  still fails in this sandbox (vstest cannot connect to the
  testhost process — proxy limitation, same as M1/M2).
- ✅ Secret grep: clean (only `CancellationToken`/`CreateAsync`
  false positives and `ConnectionStrings` key names; no values, no
  `.env` file, only `.env.example` files with dev placeholders).
- ⛔ No real PostgreSQL run yet: same as M2 — API tests use
  SQLite in-memory as the test double; Npgsql wiring unproven
  against a real server, verified in M12 via `docker compose up`.
- ✅ Pushed to GitHub (commit 170f5a43, "Milestone 3: Program &
  course management"); remote verified with `list_commits` (head is
  170f5a43, on top of M2's 113a43f8) and `get_file_contents` of the
  new migration file.

## What AI (Muse) did in Milestone 4

- Added the `Student` aggregate and `StudentCourse` snapshot rows,
  the pure `EnrollmentPricing` discount rules (total formula plus
  largest-remainder split), the enrolment service, DTOs and the
  `POST /students` endpoint.
- Added EF Core configurations, the `StudentRepository`, the
  hand-written `AddStudents` migration and the model snapshot.
- Added domain, service and API tests (WebApplicationFactory +
  SQLite in-memory) and extended the migration test to three
  migrations.
- Built the Enrollment screen (Bangla UI) with the top-of-page
  branch dropdown, course checkboxes, discount input and a
  course-wise fee/discount/payable breakdown on save.
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- The first draft of the `EnrollmentPricing` comments claimed the
  largest-remainder leftover is always between 0 and course-count
  − 1. Re-reading the arithmetic showed it can be the full course
  count (three exact shares of 0.9 round a total of 2.7 to 3, all
  three floors are 0). The code was already correct (the loop
  indexes a full ordered list), but the comment was wrong — fixed
  before committing, with the reason the result stays safe.
- The first `StudentRepository.GetProgramAsync` had a confused
  comment justifying no `AsNoTracking` ("the same context must not
  track two copies of anything"), which is not a real reason.
  Caught by re-reading; simplified to `AsNoTracking` like the
  branch lookup.
- The test file called `GetByIdAsync(studentId)` with no
  cancellation token, but the interface declares the token without
  a default. Caught by the build (CS7036); fixed by passing
  `CancellationToken.None`.
- The throwaway test runner did not convert `[InlineData]` values
  to the test method's parameter types the way xUnit does, so the
  20 decimal-parameter theory cases failed with
  `ArgumentException: Object of type 'System.Int32' cannot be
  converted to type 'System.Decimal'` — a runner limitation, not a
  code failure. Caught by reading the failure messages (all 20
  were the same conversion error, everything else passed); fixed
  by converting arguments to the parameter types in the runner,
  which now matches xUnit's behaviour. The runner is a throwaway
  in `/tmp`, never part of the repo.
- One pre-existing warning remains, not from this milestone:
  `xUnit2013` in M3's `ProgramServiceTests.cs` (line 183,
  `Assert.Equal` for a collection size). Left untouched — M3's
  verified test file is not refactored for a style warning; the
  M12 audit can fix it.

## Verification status (Milestone 4, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning above).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **173 passed, 0 failed** — 92 from M1–M3 (regression)
  plus 81 new: 35 Student domain (discount formula incl. the
  brief's 87.5 → 88 example, largest-remainder splits, enrolment
  validation), 24 Student service (fake repository), 21 Student
  API (WebApplicationFactory, real endpoint end to end, incl. the
  fee-change-after-enrolment snapshot test), 1 migration test
  (third migration applies; history count 3; students and
  student_courses tables usable). Verified by executing the test
  methods directly in a throwaway console runner in `/tmp` (not
  part of the repo); `dotnet test` itself still fails in this
  sandbox (vstest cannot connect to the testhost process — proxy
  limitation, same as M1–M3).
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}`;
  `POST /students` with `{}` → 400 (validation works).
- ✅ Secret grep: clean (only `CancellationToken`/`CreateAsync`
  false positives and `ConnectionStrings` key names; no values, no
  `.env` file, only `.env.example` files with dev placeholders).
- ⛔ No real PostgreSQL run yet: same as M2/M3 — API tests use
  SQLite in-memory as the test double; Npgsql wiring unproven
  against a real server, verified in M12 via `docker compose up`.
- ✅ Pushed to GitHub (commit 4cd33be4, "Milestone 4: Enrollment
  (POST /students, fee snapshot, discount split, Enrollment
  screen)"); remote verified with `list_commits`.

## What AI (Muse) did in Milestone 5

- Added the student list query: `ListAsync` on the student
  repository (EF Core join for program/branch names, `?search=`
  matching), the `ListStudentsAsync` service method, the
  `StudentListItemResponse` DTO and the `GET /students` endpoint.
- Added 11 service tests (fake repository with the same matching
  semantics) and 10 API tests (WebApplicationFactory + SQLite
  in-memory), reusing the M4 factory.
- Built the student list screen (Bangla UI): debounced search box,
  table with program, branch, total payable, total paid and due;
  the list reloads after a successful enrolment.
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- The first `ListAsync` ordered the projected rows
  (`OrderBy(row => row.Student.Name)`) — EF Core cannot translate
  an ordering that reaches into the projected record, so every list
  API test failed with 500. Caught by the tests; diagnosed with a
  throwaway probe that ran the real query and printed the
  translation exception. Fixed by ordering the entity query before
  the join-projection (the same ordering, translated on every
  provider). The probe also confirmed the fix before the suite was
  re-run.
- The first full-suite run after the fix still showed the same 10
  failures: the throwaway runner's `bin` directory held a stale
  copy of the test assembly — rebuilding the solution does not
  rebuild the runner. Caught by noticing the failures were
  identical to the pre-fix run; fixed by rebuilding the runner,
  after which all 194 tests passed. Recorded here so M6+ rebuilds
  the runner whenever the tests change.

## Verification status (Milestone 5, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **194 passed, 0 failed** — 173 from M1–M4
  (regression) plus 21 new: 11 Student service (search
  normalization, totals, ordering) and 10 Student API
  (WebApplicationFactory, real endpoint end to end: list totals,
  name/mobile search, no-match, empty, blank search). Verified by
  executing the test methods directly in a throwaway console
  runner in `/tmp` (not part of the repo); `dotnet test` itself
  still fails in this sandbox (vstest cannot connect to the
  testhost process — proxy limitation, same as M1–M4).
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API process.
- ✅ Secret grep: clean (no values, no `.env` file, only
  `.env.example` files with dev placeholders).
- ⛔ No real PostgreSQL run yet: same as M2–M4 — API tests use
  SQLite in-memory as the test double; Npgsql wiring unproven
  against a real server, verified in M12 via `docker compose up`.
- ✅ Pushed to GitHub (commit b454643b, "Milestone 5: Student list &
  search (GET /students, name/mobile search, list screen)");
  remote verified with `list_commits` (head is b454643, on top of
  M4's 8992d93) and `get_file_contents` of the fixed repository
  file on the remote.

## What AI (Muse) did in Milestone 6

- Added the student details query: `StudentNotFoundException`,
  the `StudentDetailsResponse` DTO (snapshot breakdown, totals,
  total paid/due, payments and reversals lists — empty until
  M7/M8), the `GetStudentDetailsAsync` service method reusing the
  existing repository lookups, and the `GET /students/{id}`
  endpoint (404 for an unknown id).
- Added 2 service tests and 3 API tests (WebApplicationFactory +
  SQLite in-memory), including a test that the details still show
  the snapshot fees after a live course-fee change.
- Built the Student details screen (Bangla UI): a "হিসাব দেখুন"
  button on each list row opens the details below the list —
  course-wise fee/discount/payable table, totals, total paid and
  due, payments and reversals sections with honest empty states,
  and a close button. Payment/reversal dates render in
  Asia/Dhaka.
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- The recreated throwaway test runner checked `Fact` before
  `Theory` — but `TheoryAttribute` derives from `FactAttribute`,
  so `GetCustomAttribute<FactAttribute>()` also matches a
  `[Theory]` method. Every theory ran once with no arguments: 27
  `TargetParameterCountException` failures, and the total came out
  as 144 instead of 199. Caught by reading the failure labels
  (no argument list) and counting the total; fixed by checking
  `Theory` first. The same edit fixed a second runner bug:
  `[InlineData(null)]` passes null as the `params` array itself,
  so `GetData` yields a null row — now treated as one null
  argument, matching xUnit. Recorded here so M7+ checks theory
  before fact in any throwaway runner.
- The API smoke-test command killed its own shell: `pkill -f
  "StudentFeeLedger.Api"` matched the shell's own command line
  (it contained the project path). The `/health` check itself had
  already returned 200 before that. Caught by the exit signal;
  verified afterwards that the port was closed and the API had
  shut down cleanly. Recorded here so M7+ uses a pattern that
  cannot match the invoking shell (e.g. `pkill -f
  "StudentFeeLedger.Api.dll"` from a fresh shell).

## Verification status (Milestone 6, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **199 passed, 0 failed** — 194 from M1–M5
  (regression) plus 5 new: 2 Student service and 3 Student API
  (WebApplicationFactory, real endpoint end to end: details
  breakdown and totals, 404, snapshot fees after a live fee
  change). Verified by executing the test methods directly in a
  throwaway console runner in `/tmp/m6-test-runner` (not part of
  the repo); `dotnet test` itself still fails in this sandbox
  (vstest cannot connect to the testhost process — proxy
  limitation, same as M1–M5).
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API process (started, checked, stopped; port 8080
  confirmed closed afterwards).
- ✅ Secret grep: clean (no values, no `.env` file, only
  `.env.example` files with dev placeholders).
- ⛔ No real PostgreSQL run yet: same as M2–M5 — API tests use
  SQLite in-memory as the test double; Npgsql wiring unproven
  against a real server, verified in M12 via `docker compose up`.
- ✅ Pushed to GitHub (commit f0ecc13e, "Milestone 6: Student
  details (GET /students/{id}, details screen)"); remote verified
  with `list_commits` (head is f0ecc13, on top of M5's a96430c)
  and `get_file_contents` of the endpoint file (contains
  `GetStudentDetailsAsync`) and the frontend (contains the
  "হিসাব দেখুন" button).

## What AI (Muse) did in Milestone 7

- Added the payment domain: `ReceiptNumber` (10-digit format,
  branch code + per-branch sequence), `ReceiptCounter` (one row
  per branch, allocated inside the payment transaction),
  `Payment` (never edited or deleted — reversed in M8), the
  payment DTOs/exceptions (`TakePaymentRequest`,
  `PaymentResponse`, `PaymentExceedsDueException` → 422,
  `StudentOperationInProgressException` → 409,
  `ReceiptSequenceExhaustedException` → 409) and the
  `IStudentOperationLock` abstraction (Acquired / Busy /
  StoreUnavailable).
- Added the `AddPayments` migration (hand-written, same as M4:
  `payments` + `receipt_counters` tables, unique index on the
  receipt number) and updated the model snapshot; added the
  serializable `TakePaymentAsync` repository method (live due
  check, counter allocation and insert in one transaction;
  `DbUpdateException` → 409) and `ListPaymentsAsync`; wired
  totals (total paid, due) into the student list and details.
- Added the Redis per-student lock (`RedisStudentOperationLock`:
  SET NX PX 10000, token + Lua release, 2-second wait then Busy,
  lazy connect with a 5-second retry delay so a down Redis costs
  at most one 1-second attempt per window) and registered it in
  DI; the service falls back to database-only serialization when
  Redis is unreachable, so payments work with no Redis running.
- Added `POST /students/{studentId}/payments` (201 with the
  receipt number and the totals after the payment; 400 invalid
  input / future `receivedAt`, 404 unknown student/branch, 422
  above due with the numbers in the body, 409 in progress or
  receipt sequence exhausted).
- Added 56 tests: 24 payment domain, 19 payment service
  (including the 10-way parallel-payment test — total never
  exceeds due, receipts unique and gapless — plus lock Busy →
  409, lock StoreUnavailable → payment still succeeds, and a
  failed payment consuming no receipt number), 12 payment API
  (WebApplicationFactory + SQLite in-memory, including 422 with
  the due in the body and a past `receivedAt` round-trip), and 1
  migration test (history count 3 → 4).
- Built the "টাকা নাও" form on the details screen (Bangla UI):
  amount + optional receivedAt, payment at the cashier's selected
  branch, double-submit guard (button disabled while saving),
  client-side amount/due/future-time checks with Bangla messages,
  422/409 mapped to Bangla, success shows the receipt number and
  the new due, the payment joins the list and the totals move
  without another round trip, and the student list reloads. The
  form is replaced by a "no due left" note when the due is zero.
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- `Payment.Create` called `ReceiptNumber.IsValid(...)`, but
  inside the `Payment` class that name resolves to the instance
  property, not the static rules class — the build failed with
  CS0120. Caught by the build; fixed by fully qualifying the
  call. Recorded in DECISIONS.md as a naming trap.
- The first `ListPaymentsAsync` ordered by `ReceivedAtUtc` in
  the query, which SQLite cannot translate (ORDER BY on
  DateTimeOffset) — the details endpoint returned 500 in the API
  tests. Caught by the tests (3 failures, all on GET details);
  fixed by ordering in memory after a plain read, the same
  reason the M5 list orders by name, not enrolment time.
- The first full-suite run after the M7 tests were added showed
  the same 3 failures as before the fix: the throwaway runner
  had not been rebuilt after the test assembly changed (the M5
  lesson, repeated). Rebuilding the runner cleared them.
- The smoke-test kill used the PID file pattern from M6; the
  shell that started the API was the same shell that killed it,
  which is safe here because the kill targets the recorded PID,
  not a `pkill` pattern.

## Verification status (Milestone 7, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **255 passed, 0 failed** — 199 from M1–M6
  (regression) plus 56 new: 24 payment domain, 19 payment
  service, 12 payment API, 1 migration. Verified by executing
  the test methods directly in the throwaway console runner in
  `/tmp/m6-test-runner` (rebuilt before the run, per the M5
  lesson); `dotnet test` itself still fails in this sandbox
  (vstest cannot connect to the testhost process — proxy
  limitation, same as M1–M6).
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API process (started, checked, stopped).
- ✅ Secret grep: clean (no values, no `.env` file; the only
  "token" hits are the runtime-generated Redis lock token, a
  Guid created per lock acquisition, and "password" hits are
  comments saying no password is stored).
- ⛔ No real PostgreSQL run yet: same as M2–M6 — API tests use
  SQLite in-memory as the test double; Npgsql wiring and the
  Redis lock against a real Redis are unproven against real
  servers, verified in M12 via `docker compose up`.
- ⛔ True multi-instance concurrency (two app instances against
  real PostgreSQL + Redis) is proven only by design + the
  service-level parallel test here, not by a live two-instance
  run — that run belongs to M12.
- ✅ Pushed to GitHub (commit d19d1756, "Milestone 7: Take payment
  (POST /students/{id}/payments, receipts, concurrency)"); remote
  verified with `list_commits` (head is d19d1756, on top of M6's
  942561d) and `get_file_contents` of the endpoint file (contains
  `TakePaymentAsync`, `UnprocessableEntity`, the `/payments` route)
  and the frontend (contains the "টাকা নাও" form, `takePayment`
  and the receipt-number success message).

## What AI (Muse) did in Milestone 8

- Added the reversal domain: `Reversal` (snapshots the payment's
  branch, receipt number and amount; reason required, trimmed, max
  500 characters), the reversal DTOs/exceptions
  (`ReversePaymentRequest`, `ReversalResponse`,
  `PaymentNotFoundException` → 404,
  `PaymentAlreadyReversedException` → 409) and the
  `IStudentRepository` additions (`GetPaymentAsync`,
  `ReversePaymentAsync`, `ListReversalsAsync`).
- Added the `AddReversals` migration (hand-written, same as M4/M7:
  `reversals` table, unique index on `PaymentId`, (BranchId,
  ReversedAtUtc) index for the M9 report) and updated the model
  snapshot; added the serializable `ReversePaymentAsync`
  repository method (already-reversed check + insert in one
  transaction; `DbUpdateException` re-checks for the winner's row
  to tell "already reversed" from "in progress") and made total
  paid exclude reversed amounts in `TakePaymentAsync`,
  `ListAsync` and the details response.
- Added the `ReversePaymentAsync` service method (reason
  validation, payment lookup for the 404 and the per-student
  lock, Busy → 409, StoreUnavailable → database-only
  serialization) and wired the details query to the reversals
  list.
- Added `POST /payments/{paymentId}/reversal` (201 with the
  reversal and the totals after it; 400 missing/blank/too-long
  reason, 404 unknown payment, 409 already reversed or in
  progress) in a new `PaymentEndpoints` group, registered in
  `Program.cs`.
- Added 31 tests: 7 reversal domain, 15 reversal service
  (including the two-way parallel-reversal test — exactly one
  succeeds — plus lock Busy → 409, lock StoreUnavailable →
  reversal still succeeds, and receipt-never-reused), 8 reversal
  API (WebApplicationFactory + SQLite in-memory, including the
  details and list showing the restored due), and 1 migration
  test (history count 4 → 5).
- Built the "ফেরত দিন" action on the details screen (Bangla UI):
  a Reverse button on each payment row (replaced by "ফেরত দেওয়া
  হয়েছে" once reversed), an inline reason form with a confirm
  step and double-submit guard, 409/400 mapped to Bangla, success
  shows the receipt number and the new due, the reversal joins
  the list and the totals move without another round trip, and
  the student list reloads. The reversals section heading is now
  "ফেরত দেওয়া পেমেন্ট" (was the English "Reverse").
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- The first draft of the LockBusy service test took the payment
  with the same Busy-lock service that the reversal was supposed
  to fail against — so the payment itself would have failed
  before the reversal was ever attempted. Caught by re-reading
  the test before running it; fixed by taking the payment with a
  working-lock service and only running the reversal through a
  second, Busy-lock service instance sharing the same fake
  repository.
- The frontend reversal error string was first typed with Latin
  letters inside the Bangla word ("ইতিমdh্যে"). Caught by
  re-reading the edit; fixed to "ইতিমধ্যে" before building.
- `/tmp` was wiped between milestones again, so the M6/M7
  throwaway test runner was gone; it was recreated from scratch
  for M8 (`/tmp/m8-test-runner`) with the earlier lessons built
  in (Theory checked before Fact, InlineData argument
  conversion, null-row handling). The runner is a throwaway in
  `/tmp`, never part of the repo.

## Verification status (Milestone 8, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **286 passed, 0 failed** — 255 from M1–M7
  (regression) plus 31 new: 7 reversal domain, 15 reversal
  service (including the parallel-reversal test — exactly one of
  two simultaneous reversals succeeds — and receipt-never-reused),
  8 reversal API, 1 migration test (history count 5; reversals
  table usable). Verified by executing the test methods directly
  in a throwaway console runner in `/tmp/m8-test-runner`
  (recreated for M8, rebuilt before the run, per the M5 lesson);
  `dotnet test` itself still fails in this sandbox (vstest cannot
  connect to the testhost process — proxy limitation, same as
  M1–M7).
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API process (started, checked, stopped; port 8080
  confirmed closed afterwards). A `POST
  /payments/{unknown-id}/reversal` against the same process
  returned 500 only because no PostgreSQL server runs in this
  sandbox (connection refused to 127.0.0.1:5432) — the stack
  trace confirms the request reached the new endpoint, service
  and repository; the 404/400/409 paths are proven by the API
  tests against SQLite instead.
- ✅ Secret grep: clean (no values, no `.env` file, only
  `.env.example` files with dev placeholders).
- ⛔ No real PostgreSQL run yet: same as M2–M7 — API tests use
  SQLite in-memory as the test double; Npgsql wiring and the
  Redis lock against a real Redis are unproven against real
  servers, verified in M12 via `docker compose up`.
- ⛔ True multi-instance concurrency (two app instances against
  real PostgreSQL + Redis) is proven only by design + the
  service-level parallel test here, not by a live two-instance
  run — that run belongs to M12.
- ✅ Pushed to GitHub (commit d85322f2, "Milestone 8: Reversal
  (POST /payments/{id}/reversal, one reversal per payment,
  due restored)"); remote verified with `list_commits` (head is
  d85322f2, on top of M7's b4a7a30) and `get_file_contents` of
  the new migration file (contains the `AddReversals` migration).

## What AI (Muse) did in Milestone 9

- Added the daily collection report: `GetDailyCollectionsAsync`
  service method (date required, `DateOnly.TryParseExact`
  `yyyy-MM-dd`, 400 on missing/malformed date, 404 on unknown
  branch; midnight-to-midnight Asia/Dhaka window converted to
  UTC instants; payments by `receivedAt` day, reversals by
  reversal day in the original payment's branch) and the
  `DailyCollectionReportResponse` DTOs (branch, date,
  total collected / total reversed / net collected, plus the
  per-payment and per-reversal breakdowns).
- Added the repository read (`GetDailyCollectionsAsync` on
  `IStudentRepository` / `StudentRepository`): branch-scoped
  reads with the day window and ordering applied in memory
  (see below), and registered the report `TimeZoneInfo` in the
  Infrastructure composition root from `App:TimeZone`
  (default Asia/Dhaka).
- Added `GET /branches/{branchId}/collections?date=YYYY-MM-DD`
  (assignment API #11 of 11 — the last one) in
  `BranchEndpoints`, with the 400/404 mapping.
- Added 27 tests: 14 collection-report service tests and 13
  collection-report API tests (WebApplicationFactory + SQLite
  in-memory, including day-boundary following the Dhaka day,
  later reversal not changing an earlier day's report, reversal
  counted in the original payment's branch, empty day, unknown
  branch 404, invalid/missing date 400).
- Built the "দৈনিক collection" screen (Bangla UI): branch
  picker, date picker defaulting to today, the three totals and
  the payment/reversal tables, with Bangla empty states and
  error messages.
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- The first repository draft filtered the day window in the
  EF Core query (`ReceivedAtUtc >= dayStartUtc &&
  ReceivedAtUtc < dayEndUtc`). Six API tests failed with 500s:
  EF Core's SQLite provider cannot translate `DateTimeOffset`
  comparisons at all — a new member of the same family as the
  M3/M5/M7 `ORDER BY` limitation. Caught by the test run;
  fixed by reading one branch's rows (the branch filter does
  translate) and applying the window and ordering in memory
  (commit b4f3b21). The production alternative (a persisted
  Dhaka-day column) is recorded in `DECISIONS.md`.
- One service test expected the wrong receipt number in the
  totals (`0100000003` instead of `0100000004` — the test's own
  setup had taken an extra payment first). Caught by the test
  run; fixed in the test expectation, not in the product code.
- M9 verification was interrupted: the confirming full test
  run never finished because an approval timed out, and the
  secret grep and `/health` smoke test had not been re-run for
  M9. A follow-up agent re-ran the full verification from
  scratch (fresh build, rebuilt runner, full 313-test run,
  frontend build, secret grep, `/health` smoke test) before
  the push — nothing was pushed on the interrupted run's word.

## Verification status (Milestone 9, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **313 passed, 0 failed** — 286 from M1–M8
  (regression) plus 27 new: 14 collection-report service and
  13 collection-report API. Verified by executing the test
  methods directly in a throwaway console runner in
  `/tmp/m9-test-runner` (rebuilt before the run, per the M5
  lesson); `dotnet test` itself still fails in this sandbox
  (vstest cannot connect to the testhost process — proxy
  limitation, same as M1–M8).
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API process (started, checked, stopped; port 8080
  confirmed closed afterwards).
- ✅ Secret grep: clean (no values, no `.env` file, only
  `.env.example` files with dev placeholders).
- ⛔ No real PostgreSQL run yet: same as M2–M8 — API tests use
  SQLite in-memory as the test double; Npgsql wiring is
  unproven against a real server, verified in M12 via
  `docker compose up`. This matters more than usual for M9:
  the in-memory day window is the one place where the test
  double and PostgreSQL take different paths, so M12 must
  exercise this endpoint against real PostgreSQL.
- ✅ Pushed to GitHub (commit
  2d987d0098490e2ac7a5a18c1e6ce532d9a0fb2c, "Milestone 9: Daily
  collection report (GET /branches/{id}/collections, Dhaka day
  window, payments by receivedAt day, reversals by reversal
  day)"); remote verified with `list_commits` (head is
  2d987d00, on top of M8's 9e61071e) and `get_file_contents`
  (the new `CollectionReportDtos.cs` exists on the remote, and
  `StudentRepository.cs` contains `GetDailyCollectionsAsync`).

## What AI (Muse) did in Milestone 10

- Added the branch due report (bonus, brief §1.6):
  `GetBranchDueReportAsync` service method (unknown branch →
  404) and the `BranchDueReportResponse` DTOs (branch, student
  count, total payable / total paid / total due, plus the
  per-program rows with the same totals). The grand totals are
  computed from the program rows, so the response and its
  breakdown can never disagree.
- Added the repository read (`GetBranchDueReportAsync` on
  `IStudentRepository` / `StudentRepository`): the branch's
  enrolled students, grouped by program in memory (ordered
  alphabetically by program name), with the grouped payment
  and reversal sums per student — the same two grouped queries
  as the student list (M5) — so due is total payable minus
  non-reversed payments, the same rule as the list and the
  details.
- Added `GET /branches/{branchId}/due` in `BranchEndpoints`,
  with the 404 mapping. The API design is the candidate's
  choice, per the brief: the scope is the students enrolled at
  the branch (not the branch's payment counters), so a payment
  taken at another branch still counts towards the student's
  due here.
- Added 8 tests: 4 due-report service tests (grouping by
  program with totals, payment at another branch still
  counting, empty branch, unknown branch 404) and 4 due-report
  API tests (WebApplicationFactory + SQLite in-memory,
  including a reversed payment freeing the due, branch
  isolation, empty branch, unknown branch 404). The fake
  repository mirrors the real grouping in memory.
- Built the "ব্রাঞ্চের বাকি" screen (Bangla UI): branch picker
  defaulting to the cashier's branch, grand totals and the
  program-grouped table, with Bangla empty states and error
  messages.
- Updated `README.md` and `DECISIONS.md`.

## Where AI was wrong, and how it was caught

- Nothing was caught by the tests in M10: the first full run
  was green (321/321), including the grouping, totals and
  branch-isolation cases. The one design question — whether a
  payment taken at another branch counts in the enrolment
  branch's due report — was decided from the brief's wording
  ("একটা branch-এ ভর্তি হওয়া সব student") and locked in by
  a service test and an API test, so the rule is proven
  rather than assumed.

## Verification status (Milestone 10, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched).
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **321 passed, 0 failed** — 313 from M1–M9
  (regression) plus 8 new: 4 due-report service and 4
  due-report API. Verified by executing the test methods
  directly in a throwaway console runner in
  `/tmp/m9-test-runner` (rebuilt before the run, per the M5
  lesson); `dotnet test` itself still fails in this sandbox
  (vstest cannot connect to the testhost process — proxy
  limitation, same as M1–M9).
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API process (started, checked, stopped; port 8080
  confirmed closed afterwards).
- ✅ Secret grep: clean (no values, no `.env` file, only the
  commented-out `<redacted>` placeholder example in
  `appsettings.json` and `.env.example` files with dev
  placeholders).
- ⛔ No real PostgreSQL run yet: same as M2–M9 — API tests use
  SQLite in-memory as the test double; Npgsql wiring is
  unproven against a real server, verified in M12 via
  `docker compose up`. The due report's in-memory grouping is
  a second place where the test double and PostgreSQL take
  different paths (a GroupBy over joins would translate
  differently), so M12 must exercise this endpoint against
  real PostgreSQL too.
- ✅ Pushed to GitHub (commit
  4d7a3b3f9b99d808bb52adcd6f9570555cdbd389, "Milestone 10: Branch
  due report (GET /branches/{id}/due, per-program totals)");
  remote verified with `list_commits` (head is 4d7a3b3f, on top
  of M9's e1b4a7c7) and `get_file_contents` (the new
  `DueReportDtos.cs` exists on the remote).

## What AI (Muse) did in Milestone 11

- Built the deterministic load-test driver (bonus, brief §1.6)
  under `load-test/`: a .NET console app
  (`StudentFeeLedger.LoadTest`, run with `./load-test/run.sh`)
  that boots the real API in-process through
  `WebApplicationFactory` — the same pattern as the API tests —
  against a file-based SQLite database (fresh temp file per
  run, WAL mode, 30-second busy timeout via a
  `DbConnectionInterceptor`), seeds one branch and one program
  (two courses, 6000 + 4000 = 10000 taka), and runs three
  scenarios with concurrent HTTP requests: 50 concurrent
  enrolments, 20 concurrent payments of 1000 taka on one
  student with due 10000, and 200 mixed reads
  (`GET /students`, daily collection report, branch due
  report), 10 workers by default. Counts are arguments
  (`--workers`, `--enrolments`, `--payments`, `--reads`); no
  randomness anywhere. The driver measures per-request latency
  (mean/min/p50/p95/p99/max, throughput), checks the
  correctness rules under load — exactly 10 payments succeed
  and 10 are rejected with 422, receipts exactly
  0100000001–0100000010 with no gaps or duplicates, final
  account totalPaid 10000 and due 0 — writes the full numbers
  to `load-test/results.json`, and exits 0 only when every
  check passes.
- Recorded the real measured results in `README.md` (load-test
  section) with the exact setup: Linux VM, Ubuntu 24.04.5 LTS,
  4 vCPU, ~8 GB RAM, .NET 8.0.428, 10 workers, SQLite file
  (WAL, busy_timeout 30s), in-process TestServer transport, no
  PostgreSQL/Redis. No number was invented — every figure in
  the README comes from the recorded run.
- Updated `README.md` (layout, milestone list, load-test
  section) and `DECISIONS.md` (M11 design section: why a
  driver instead of k6, why file-based SQLite, the scenarios,
  how to read the numbers and their honest limits).
- M11 adds no xUnit tests: the driver is a separate tool, not
  part of the test suite, so the test count stays 321.

## Where AI was wrong, and how it was caught

- Top-level statements in the driver generated a `Program`
  class that conflicts with the Api's entry point (also a
  global `Program`) — the build warned CS0436 and
  `WebApplicationFactory<Program>` would have resolved to the
  driver's own class. Caught by the build warning; fixed by
  converting the driver to an explicit `Main` in
  `LoadTestProgram`.
- `ScenarioStats.Failures` was marked `required` but the
  `From()` factory never set it — build error CS9035. Fixed
  by giving it a default of 0.
- The first attempt to silence EF Core's per-statement
  Information logging (`ConfigureLogging` in the factory)
  did not take effect against the app's appsettings logging
  config, and the report was drowned in SQL text. Fixed by
  setting the logging levels through environment variables in
  `run.sh` — which itself failed twice first: `export` with
  dots in the name is not a valid bash identifier, so the
  variables are passed with `env` on the command line instead.
- The measured numbers move between runs on a shared VM (an
  earlier run gave enrolments 77.7 req/s and reads 254.9
  req/s, the recorded run 49.3 and 356.7). Not a bug — recorded
  honestly in the README as run-to-run variance, with the
  final run's numbers as the reported ones.

## Verification status (Milestone 11, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched).
- ✅ Load-test driver build: 0 errors, 0 warnings.
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **321 passed, 0 failed** — M11 adds no tests, so the
  count is unchanged from M10. Verified by executing the test
  methods directly in a throwaway console runner in
  `/tmp/m9-test-runner` (rebuilt before the run, per the M5
  lesson); `dotnet test` itself still fails in this sandbox
  (vstest cannot connect to the testhost process — proxy
  limitation, same as M1–M10).
- ✅ Load test: **PASSED** — `./load-test/run.sh` exit 0.
  Enrolments 50/50 (49.3 req/s, p50 17.8 ms, p95 516.4 ms);
  payments 10 succeeded + 10 rejected with 422, receipts
  exactly 0100000001–0100000010, final totalPaid 10000, due 0
  (5.4 req/s, p50 69.1 ms, p95 3516.1 ms — same-student
  payments serialize by design, M7); reads 200/200
  (356.7 req/s, p50 13.5 ms, p95 75.7 ms). Full numbers in
  `load-test/results.json` and the README.
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API process (started, checked, stopped; port 8080
  confirmed closed afterwards).
- ✅ Secret grep: clean (no values, no `.env` file, only the
  commented-out `<redacted>` placeholder example in
  `appsettings.json` and `.env.example` files with dev
  placeholders).
- ⛔ No real PostgreSQL/Redis run yet: same as M2–M10 — the
  load test also ran against the SQLite test double, so its
  numbers are test-double numbers, not production numbers.
  M12 must re-run the driver against `docker compose up`
  (real PostgreSQL + Redis) and record those numbers too.
- ✅ Pushed to GitHub (commit
  42e1608e959adab8bd309e49968dc7ce3744744a, "Milestone 11: Load
  test (deterministic driver, concurrent enrolments/payments/
  reads, results)"); remote verified with `list_commits` (head
  is 42e1608e, on top of M10's 5188cafd) and `get_file_contents`
  (the new `load-test/StudentFeeLedger.LoadTest/Program.cs`
  exists on the remote).

## What AI (Muse) did in Milestone 12

- Ran the final audit: dependency audit (every `.csproj` and
  `package.json`), security review (secret grep over the repo and
  the full git history, raw-SQL grep, CORS check), requirements
  re-check against the brief, and real-stack verification.
- Found and fixed the one real gap the audit turned up: **no CORS
  configuration** — the frontend (Vite dev server on
  `http://localhost:5173`) calls the API directly, and without an
  `Access-Control-Allow-Origin` header the browser blocks every
  request, so no screen could work. Added the `Frontend` CORS
  policy in `Program.cs` (origins from `App:FrontendOrigins`,
  default `http://localhost:5173,http://localhost:4173`) and the
  setting in `appsettings.json`.
- Consolidated the duplicated `ValidationException` (M2
  `Application.Branches` vs M3 `Application.Common`) into the
  single shared type; updated `BranchService`,
  `BranchEndpoints` and `BranchServiceTests`.
- Installed PostgreSQL 16 + Redis 7 with apt (no Docker in this
  sandbox), started both, created the `ledger` role/database,
  applied all 5 migrations to real PostgreSQL with a throwaway
  runner in `/tmp`, and ran the API against the real stack.
- Added a `--base-url` mode to the load-test driver so the same
  scenarios run against an already-running API over real HTTP,
  and re-ran it against the live API (results in
  `load-test/results-real-stack.json`).
- Updated `README.md` (M12 status, real-stack load-test results,
  real-stack verification note), `DECISIONS.md` (M12 audit
  section) and this file.

## Where AI was wrong, and how it was caught

- The first `apt-get update` run stalled on an approval for the
  nodesource.com domain; the command was killed and retried
  after the approval was granted, and the install then
  succeeded. (A process mistake, not a code mistake.)
- The second API instance failed to start with "address already
  in use" on port 8080 even though `ASPNETCORE_URLS` said 8081:
  `dotnet run` applies `launchSettings.json`, whose
  `applicationUrl` overrides the environment variable. Caught
  from the startup log; fixed by running the built DLL directly
  (`dotnet StudentFeeLedger.Api.dll`), which honours
  `ASPNETCORE_URLS`.
- The real-stack load-test script computed throughput as
  requests ÷ sum(latencies) instead of requests ÷ wall time,
  giving 18.7 req/s for enrolments whose mean latency was only
  53 ms. Caught by the inconsistency itself; fixed to divide by
  the measured wall time (186.8 req/s). The correctness results
  were unaffected.
- The functional-check script crashed on the search URL because
  a space in `?search=0171 234` was not URL-encoded. Caught by
  the traceback; fixed with `urllib.parse.quote` (and the
  remaining checks re-run separately). The API was never at
  fault — 28 checks had already passed before the crash.
- The load-test driver's `--base-url` header comment first
  contained a leftover placeholder line ("the rest of the
  header is unchanged"). Caught while re-reading the edit;
  replaced with the proper explanation before committing.

## Verification status (Milestone 12, honest record)

- ✅ `dotnet build StudentFeeLedger.sln -c Release`: 0 errors (1
  pre-existing warning, the xUnit2013 style warning in M3's
  `ProgramServiceTests.cs` line 183, left untouched). The M12
  code changes (CORS, ValidationException consolidation,
  load-test `--base-url` mode) build clean.
- ✅ Load-test driver build: 0 errors, 0 warnings.
- ✅ Frontend `npm run build` (tsc + vite): passes.
- ✅ Tests: **321 passed, 0 failed** — verified by executing the
  test methods directly in a throwaway console runner in
  `/tmp/m9-test-runner` (rebuilt before the run, per the M5
  lesson); `dotnet test` itself still fails in this sandbox
  (vstest cannot connect to the testhost process — proxy
  limitation, same as M1–M11).
- ✅ Real-stack verification (new in M12): PostgreSQL 16.16 +
  Redis 7, API on :8080 (and a second instance on :8081 for
  the concurrency proof). All 5 migrations applied cleanly.
  36 functional checks passed against the live API (CORS,
  discount 87.5 → 88, fee snapshot, receipt sequence,
  422/409/400/404 paths, collection + due report arithmetic,
  search). Two-instance concurrency proof: 20 parallel
  payments across both instances — exactly 10 succeeded, 10
  rejected with 422, receipts `0100000003`–`0100000012` (no
  gaps, no duplicates), final due 0; parallel double-reversal:
  exactly one 201, one 409.
- ✅ Load test on the real stack: **PASSED** — the driver's
  `--base-url` mode against the live API (exit 0). Enrolments
  50/50 (471.9 req/s, p50 10.0 ms); payments 10 succeeded +
  10 rejected with 422, receipts exactly `0300000001`–
  `0300000010`, final totalPaid 10000, due 0 (28.9 req/s,
  p50 43.8 ms — same-student payments serialize by design,
  M7); reads 200/200 (202.4 req/s, p50 30.2 ms). Full numbers
  in `load-test/results-real-stack.json` and the README. The
  in-process SQLite driver was re-run after the change and
  still passes.
- ✅ API smoke test: `GET /health` → 200
  `{"status":"ok","service":"student-fee-due-ledger"}` against
  the real API processes (started, checked, stopped; ports
  8080/8081 confirmed closed afterwards; PostgreSQL and Redis
  stopped afterwards).
- ✅ Secret grep: clean over the repo and over the full git
  history (no values, no `.env` file tracked, only the
  commented-out `<redacted>` placeholder in `appsettings.json`
  and `.env.example` dev placeholders).
- ⛔ `docker compose up` itself was **not** run: no Docker
  exists in this sandbox. The compose file is unchanged and
  uses the same images verified locally (postgres:16-alpine,
  redis:7-alpine), but a reviewer should still run it once on
  their own machine. The PostgreSQL/Redis verification above
  used locally installed servers of the same versions.
- ✅ Dependency audit: full package list in `DECISIONS.md`
  (M12). Zero AI runtime dependency — keyword sweep found
  only the false positive "enrollment" (contains "llm").
  No background workers, no outbound HTTP calls from the
  product.
- ✅ Pushed to GitHub (commit
  338db4a42324a08d20e6b4d681bb6689a9d60aca, "Milestone 12: Final
  audit (CORS fix, ValidationException consolidation, real-stack
  verification, --base-url load test)"); remote verified with
  `list_commits` (head is 338db4a4, on top of M11's 91913f21) and
  `get_file_contents` (the new
  `load-test/results-real-stack.json` exists on the remote with
  the real-stack numbers).
