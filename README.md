# Student Fee ও Due Ledger

Take-home assignment for the **Software Engineer (ASP.NET)** recruitment at
OnnoRokom Projukti Limited. A fee and due ledger for an IT training
institute with branches across the country.

- Students enrol in a program at a branch, choosing one or more courses,
  with an optional discount.
- Cashiers take payments in one or more instalments, one receipt per
  payment. A wrong payment is never deleted — it is reversed.
- Every branch reconciles its cash at the end of the day with a daily
  collection report.
- All rules are deterministic: fixed formulas, explicit state transitions,
  no AI anywhere in the product. See `DECISIONS.md` and `AI_USAGE.md`.

## Stack

| Layer | Technology |
|---|---|
| Backend | C# / .NET 8, ASP.NET Core (Clean Architecture) |
| Database | PostgreSQL 16 |
| Cache / coordination | Redis 7 |
| Frontend | React 18 + TypeScript + Vite |
| Tests | xUnit |

Backend runs on **http://localhost:8080** (per the assignment brief).
Connection strings come from environment variables — no credential is ever
committed. See `.env.example`.

## Repository layout

```text
backend/
  StudentFeeLedger.sln
  src/
    StudentFeeLedger.Api/           # Composition root, HTTP endpoints
    StudentFeeLedger.Application/   # Use cases, validation, business rules
    StudentFeeLedger.Domain/        # Entities, value objects, domain rules
    StudentFeeLedger.Infrastructure/# Database, Redis, external concerns
  tests/
    StudentFeeLedger.Tests/         # xUnit tests
  Dockerfile
frontend/                            # React 18 + TypeScript (Vite)
docker-compose.yml                   # PostgreSQL + Redis + API (dev)
README.md  DECISIONS.md  AI_USAGE.md
```

## Run with Docker Compose (recommended)

```bash
cp .env.example .env        # dev-only values; change the password if you like
docker compose up --build
# API:    http://localhost:8080/health
# Frontend (separate): cd frontend && npm install && npm run dev
```

## Run locally (without Docker)

```bash
# Backend (needs PostgreSQL + Redis running, see docker-compose.yml for ports)
cd backend
dotnet run --project src/StudentFeeLedger.Api   # http://localhost:8080

# Frontend
cd frontend
cp .env.example .env   # VITE_API_URL=http://localhost:8080
npm install
npm run dev            # http://localhost:5173
```

## Tests

```bash
cd backend
dotnet test
```

M2 adds API tests (WebApplicationFactory + SQLite in-memory) and a
migration test. M3 adds program domain, service and API tests (59 new
tests, 92 in total). M4 adds enrolment domain, service and API tests
(81 new tests, 173 in total). M5 adds student-list service and API
tests (21 new tests, 194 in total). M6 adds student-details service
and API tests (5 new tests, 199 in total). M7 adds payment domain,
service and API tests (56 new tests, 255 in total). M8 adds reversal
domain, service and API tests (31 new tests, 286 in total). M9 adds
daily-collection-report service and API tests (27 new tests, 313 in
total). M10 adds branch-due-report service and API tests (8 new
tests, 321 in total). No
PostgreSQL server is needed to run the tests:
the API tests swap the Npgsql `DbContext` for SQLite in-memory, and
the migration test applies the migration to SQLite. The repository SQL
is provider-agnostic (no raw SQL), so the same code runs against
PostgreSQL in production. The one thing the tests cannot prove here
is the PostgreSQL-specific SQL itself — run `docker compose up` and
exercise the API once against the real database before submitting.

Note: `dotnet test` via vstest fails in this sandbox (the testhost's
TCP channel is intercepted by the sandbox egress proxy — see
`DECISIONS.md`). Tests are verified by running the test methods
directly in a throwaway console runner (in `/tmp`, not part of the
repo). On a normal machine `dotnet test` is the command to use.

## API (implemented: 11 of 11)

| # | Method & path | Purpose | Status |
|---|---|---|---|
| 1 | `POST /branches` | Create a branch | ✅ M2 |
| 2 | `GET /branches` | List all branches | ✅ M2 |
| 3 | `POST /programs` | Create a program with courses | ✅ M3 |
| 4 | `GET /programs` | List programs with courses and current fees | ✅ M3 |
| 5 | `PATCH /courses/{courseId}` | Change a course fee | ✅ M3 |
| 6 | `POST /students` | Enrol a student | ✅ M4 |
| 7 | `GET /students` | List students with due | ✅ M5 |
| 8 | `GET /students/{studentId}` | Full student account | ✅ M6 |
| 9 | `POST /students/{studentId}/payments` | Take a payment | ✅ M7 |
| 10 | `POST /payments/{paymentId}/reversal` | Reverse a payment | ✅ M8 |
| 11 | `GET /branches/{branchId}/collections?date=YYYY-MM-DD` | Daily collection report | ✅ M9 |
| B1 | `GET /branches/{branchId}/due` | Branch due report, grouped by program (bonus) | ✅ M10 |

## Milestones

Work is built milestone by milestone, pushed after every milestone, one
feature at a time (never the whole project at once).

- **M1 — Project skeleton** (done): solution layout, placeholder API with
  `/health`, React shell, docker-compose, docs.
- **M2 — Branch management** (done): EF Core + Npgsql, `Branch` entity
  + migration, `POST/GET /branches`, Setup screen (create + list).
- **M3 — Program & course management** (done): `POST/GET /programs`,
  `PATCH /courses/{id}` + Setup screen. Programs are listed
  alphabetically by name; courses keep their creation order
  (`Position`). A fee change touches only the course's current fee —
  enrolment snapshots fees in M4, so enrolled students are unaffected.
- **M4 — Enrollment** (done): `POST /students` + Enrollment screen.
  Course fees are snapshotted at enrolment; discount is split across
  courses by largest remainder; the cashier's branch dropdown sits at
  the top of the page and enrolment happens at that branch.
- **M5 — Student list & search** (done): `GET /students` +
  list screen. One optional `?search=` parameter matches
  case-insensitively against the name (partial) or the mobile
  (partial, spaces and hyphens ignored). The list shows program
  and branch names, total payable, total paid and due, ordered by
  name.
- **M6 — Student details** (done): `GET /students/{id}` +
  details screen. Course-wise fee/discount/payable from the
  enrolment snapshot, totals, total paid and due, and the payments
  and reversals lists (empty until M7/M8). The details screen opens
  from a "হিসাব দেখুন" button on each list row.
- **M7 — Take payment** (done): `POST /students/{id}/payments` +
  "টাকা নাও" form on the details screen. Receipt numbers are 10
  digits (first two = branch code, last eight = per-branch sequence
  with no gaps and no duplicates, allocated from a counter row in
  the same transaction as the payment). Amount above due → 422
  (with the remaining due in the body); unknown student/branch →
  404; another operation for the same student in progress → 409.
  Concurrent operations on the same student are serialized by a
  Redis distributed lock, with the serializable database
  transaction as the source of truth — so the payment still works
  when Redis is down. `receivedAt` is optional (defaults to now),
  never in the future (60 seconds of clock-skew tolerance), and
  stored with timezone; all times are shown in Asia/Dhaka.
- **M8 — Reversal** (done): `POST /payments/{id}/reversal` +
  "ফেরত দিন" action on each payment row of the details screen.
  A payment is reversed at most once (second reversal → 409);
  the reason is required (max 500 characters); the reversed
  amount stops counting towards total paid, so the due goes back
  up; the reversed receipt number is never reused — the next
  payment simply takes the next sequence number. The reversal
  records the original payment's branch, receipt number and
  amount, with the reversal time, so the daily collection report
  (M9) counts it on its reversal day in the original payment's
  branch. Concurrent reversals of the same payment are serialized
  by the same per-student lock as payments, with the serializable
  database transaction as the source of truth.
- **M9 — Daily collection report** (done):
  `GET /branches/{id}/collections?date=YYYY-MM-DD` + "দৈনিক
  collection" screen (branch + date picker, totals and the
  payment/reversal breakdown). A payment counts on its
  `receivedAt` day and a reversal on its reversal day, in the
  original payment's branch; "day" is the Asia/Dhaka calendar
  day, so a later reversal never changes an earlier day's report.
  Unknown branch → 404; missing or malformed date → 400.
- **M10 — Branch due report** (bonus, done):
  `GET /branches/{id}/due` + "ব্রাঞ্চের বাকি" screen (branch
  picker, grand totals and the program-grouped table). All
  students enrolled at the branch, grouped by program — per
  program the student count, total payable, total paid and
  total due. A payment taken at another branch still counts
  towards the student's due here, because the due belongs to
  the enrolment; a reversed payment frees the due again.
  Unknown branch → 404.
- **M11 — Load test** (bonus): load-test script + results.
- **M12 — Final audit**: dependency audit, security review, docs, submission.

## Key business rules (from the brief)

- All money in whole taka. `discountPercent` 0–100, max 2 decimals.
  Total discount = total fee × discountPercent ÷ 100, rounded to whole
  taka, .5 rounds up (87.5 → 88).
- A course fee change never changes already-enrolled students.
- `due = totalPayable − sum of non-reversed payments`. Payment above due
  is rejected (422), even when many cashiers pay at the same time.
- Receipt numbers are 10 digits, identify the branch, sequential, no gaps,
  no duplicates — even under concurrency or failures.
- A payment is reversed at most once (second reversal → 409). A reversed
  payment's receipt number is never reused.
- Collection report counts a payment on its `receivedAt` day and a reversal
  on its reversal day, in the original payment's branch. "Day" means a
  Bangladesh (Asia/Dhaka, UTC+6) calendar day.
- Double-clicking Take payment / Reverse must not create duplicates.
