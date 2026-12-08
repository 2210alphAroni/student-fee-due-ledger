# Decisions

Decisions made so far, and why. The brief says where it is silent, make a
reasonable decision and record the reason here. Decisions are updated with
each milestone.

## M1 — Skeleton

### Clean Architecture, four layers

`Api → Application → Domain`, `Infrastructure → Application/Domain`.
The Api layer is only a composition root and HTTP adapter: it never
contains business rules. Business rules live in Domain (invariants) and
Application (use cases). Infrastructure holds everything that talks to the
outside world (PostgreSQL, Redis). Reason: the receipt, due and reversal
rules must be testable without a database or HTTP, and the database or
cache must be replaceable without touching the rules.

### .NET 8 / C#

The brief requires .NET 8 or newer. Target `net8.0`, nullable and implicit
usings enabled. No third-party package is added before the milestone that
needs it, so the dependency list stays auditable (see §8 of the build
prompt).

### ORM: EF Core + Npgsql (planned, M2)

Chosen for M2 (not implemented in M1). Reasons: migrations are part of the
brief's database requirements; LINQ keeps queries readable; EF Core
transactions map directly onto the payment/reversal atomicity rules.
Alternative considered: Dapper (closer to SQL, less magic) — rejected
because migrations and change tracking reduce hand-written plumbing for
this data model. The choice is recorded here before it is used, so M2 can
be reviewed against it.

### Redis role (planned, M7)

Redis is the coordination mechanism, never the source of truth.
PostgreSQL is the only source of truth for money. Redis will hold a
per-student distributed lock (payment and reversal on the same student
serialize across app instances) and will back the receipt-sequence
coordination. Reason: the brief states the app runs as multiple instances
in production, so an in-process lock is not enough. If Redis is down, the
API must fail a payment safely (never take money it cannot account for) —
exact behaviour is decided in M7.

### Receipt numbers (design deferred to M7)

The brief requires 10-digit, branch-identifiable, sequential numbers with
no gaps and no duplicates, even under concurrency or failures. The design
(per-branch sequence with a gapless allocation strategy) is decided in M7
together with the payment implementation, because it is the hardest rule
in the brief and must be designed with its tests, not before them.

### Money: whole taka, integer arithmetic

All money is stored and computed in whole taka (`int`/`long`), never
`decimal`/`float`, except the single discount-percentage input
(`discountPercent` 0–100, max 2 decimals). Discount is computed as
`totalFee × discountPercent ÷ 100` and rounded to whole taka, .5 rounds
up (87.5 → 88). Reason: integer money cannot accumulate floating-point
error, and the brief's rounding rule is only definable on exact values.

### "Day" = Asia/Dhaka calendar day

All reporting uses the `App:TimeZone` setting (`Asia/Dhaka`). A payment
counts on its `receivedAt` day, a reversal on its reversal day, in the
original payment's branch — so a later reversal never changes a past
day's report. Reason: the brief defines "day" this way explicitly.

### No login / no auth in the product (per the brief)

The brief states no login is needed: the cashier picks a branch from a
dropdown. No authentication or RBAC is built. (Auth/RBAC in the general
build prompt does not apply here — the assignment brief overrides it, and
adding login would contradict the brief's UI requirements.)

### API style: minimal APIs

Endpoints are minimal APIs in the Api layer (the `/health` endpoint in M1
shows the pattern). Reason: 11 small endpoints, no need for controller
ceremony; each endpoint maps one use case.

### Frontend: React 18 + TypeScript + Vite, no UI library yet

React pinned to 18.3.1 (brief: React 18+). No UI library and no state
library are added in M1; they are chosen when the first real screen is
built (M2), because the choice should follow the screens' needs, not
precede them. Backend URL comes from `VITE_API_URL`.

### Testing: xUnit, unit first

Unit tests live in `StudentFeeLedger.Tests` and run with `dotnet test`.
Integration/API tests are added with the features they cover (M2+).
Note on this machine: `dotnet test` via vstest fails in this sandbox —
the testhost's TCP channel to vstest is intercepted by the sandbox egress
proxy (the testhost connects to 127.0.0.1 but lands on the proxy, which
returns non-JSON bytes). This is an environment limitation, not a code
failure: the solution builds cleanly, and the tests were verified by
running the test methods directly (see `AI_USAGE.md`). On a normal
machine `dotnet test` is the command to use.

### Secrets: environment variables only

Connection strings are read from environment variables
(`ConnectionStrings__DefaultConnection`, `ConnectionStrings__Redis`).
`appsettings.json` carries localhost dev defaults with no password.
`.env` files are git-ignored; only `.env.example` (placeholder values) is
committed.

## M2 — Branch management

### Branch entity: name + system-assigned code

The brief says a branch is created in Setup but does not specify its
fields. A branch has only a name (required, max 100 characters,
trimmed) plus a system-assigned code (1–99, unique, never reused).
The code exists for M7: a 10-digit receipt number must identify its
branch, so the first two digits will be the branch code and the
remaining eight the per-branch sequence. Keeping the code on the
branch now means M7 does not have to change the branch model.

### Duplicate names → 409, case-insensitive

Branch names must be unique ignoring case and surrounding spaces
("Dhanmondi" and "  dhanmondi " are the same branch). Reason: the
name is how cashiers pick a branch in the dropdown, so two branches
with the same visible name would be indistinguishable. Enforced twice:
the application checks before inserting, and a unique index on the
normalized (upper-case, trimmed) name is the backstop. A duplicate
returns 409 Conflict with a plain message.

### Code allocation: MAX + 1 in a serializable transaction

Codes are assigned in creation order (first branch 1, second 2, …).
The duplicate check, the code allocation and the insert run in one
serializable transaction, with a unique index on `Code` as the
backstop; if a concurrent insert still collides, the attempt is
retried once. A database sequence was considered and rejected: a
sequence can leave gaps when a transaction rolls back (harmless for
codes, but the transaction approach keeps allocation and insert in
one place and works on every provider). When all codes 1–99 are
taken, creation fails with 409 — practically unreachable, but the
rule is explicit rather than silently overflowing the receipt scheme.

### Migrations: hand-written in M2

The `AddBranches` migration was written by hand instead of generated
by `dotnet ef`: the `dotnet-ef` tool download was not available in the
sandbox (and the package restore needed a user approval that was
still pending). The migration is exactly what the tool generates for
this model, and it was verified by applying it to a scratch database
(see `AI_USAGE.md`). The `Microsoft.EntityFrameworkCore.Design`
package is referenced so later milestones can use `dotnet ef`
normally.

### API tests use SQLite in-memory, not PostgreSQL

No PostgreSQL server exists in this sandbox (no Docker, no local
server). The API tests therefore boot the real API through
`WebApplicationFactory` and swap the Npgsql `DbContext` for SQLite
in-memory. This exercises the HTTP layer, the service and the
repository for real. It cannot prove PostgreSQL-specific SQL — the
repository uses no raw SQL, so the same LINQ runs on both providers,
but the final audit (M12) must still exercise the API once against
real PostgreSQL via `docker compose up`.

### No UI library for the Setup screen

Native form controls and a small amount of plain CSS are enough for
the branch create/list screen. No UI library is added; the choice
follows the screens' needs, and this screen needs nothing a library
would add. The screen is in Bangla, matching the brief's UI language.
The branch dropdown at the top of the page comes with the screens
that need it (enrollment, payments), not here.

## M3 — Program & course management

### Program and Course entities

A program has a name (required, max 100 characters, trimmed) and one
or more courses. A course has a name (required, max 100 characters,
trimmed) and a fee — a whole-taka integer, never negative, stored as
`int`. No upper bound is set on a fee: a fee above the `int` range is
rejected by JSON model binding (400) before it reaches the service.
Courses are fixed at creation time; only their fees change
afterwards, through `Course.ChangeFee`.

### Program names unique, case-insensitive

Like branches, program names must be unique ignoring case and
surrounding spaces, enforced by the service and by a unique index on
the normalized name. A duplicate returns 409. Reason: the name is how
admins and cashiers pick a program, so two programs with the same
visible name would be indistinguishable.

### Course names unique inside their program

Course names must be unique within a program, ignoring case and
surrounding spaces ("Frontend" and "  FRONTEND " are the same course
in one program, but may both exist in different programs). Reason:
the name is how cashiers pick courses on the enrolment screen. The
service validates this before saving, and a unique index on
(ProgramId, NormalizedName) is the backstop (409).

### Course order is explicit: Position

A program's courses are returned in creation order. That order is
stored as an explicit `Position` column (0, 1, 2, …), not derived
from the creation timestamp — two courses share one timestamp, so a
timestamp cannot order them, and alphabetical order would silently
reorder the admin's list. The `Position` is set at creation and
never changes.

### Programs are listed alphabetically by name

`GET /programs` orders by name. Ordering by `CreatedAtUtc` was tried
first and had to go: SQLite (the test double) cannot translate
`ORDER BY` on `DateTimeOffset` — the query failed with
`NotSupportedException` — and a timestamp is a poor ordering key
anyway (two programs can share one). Branches keep creation order
through their explicit code sequence; programs have no sequence
number, so alphabetical is the deterministic order.

### Fee change touches only the current fee

`PATCH /courses/{courseId}` changes the course's current fee and
nothing else. Already-enrolled students are unaffected because M4
enrolment snapshots the course fees in force at enrolment time
(instead of reading the live course rows). This was decided in M3 so
M4 needs no redesign: the snapshot design follows directly from this
rule. A fee change returns the updated course (200); an unknown
course id returns 404; a missing or negative fee returns 400.

### Shared ValidationException, Branch's kept for now

M3 introduces a shared `ValidationException` in
`Application.Common` for features from M3 onwards. The Branch
feature (M2) has its own identical type under
`Application.Branches`, which stays untouched — M2's verified code
is not refactored for this. The two are consolidated in the M12
final audit.

### Migrations: hand-written in M3

The `AddPrograms` migration was written by hand, same as M2 (no
`dotnet-ef` tool download in the sandbox). It was verified by
applying it to a scratch database in the verification run.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2: no PostgreSQL server exists in this sandbox, so the API
tests boot the real API through `WebApplicationFactory` and swap the
Npgsql `DbContext` for SQLite in-memory. The final audit (M12) must
still exercise the API once against real PostgreSQL via
`docker compose up`.

## M4 — Enrollment

### One Student row is one enrolment

A student enrolling in a program at a branch creates one
`Student` record. The same person enrolling in another program (or
at another branch) is a separate row — the brief's student list
shows each enrolment with its own program, payable, paid and due.
The mobile number is therefore not unique; it is indexed because
the M5 list searches by mobile.

### Snapshot rows, CourseId without a foreign key

Each chosen course contributes a `StudentCourse` row with the
course's name and fee at enrolment time, its discount share and its
payable. The `CourseId` is stored for traceability only and has no
foreign key: the snapshot is the source of truth for the student's
money, never the live course row, so a later fee change cannot reach
it. The branch and program foreign keys are delete-restricted —
ledger data must never cascade away (no delete endpoint exists, but
the database is the backstop).

### Discount split: largest remainder

The brief defines only the total discount
(`totalFee × discountPercent ÷ 100`, rounded half-up), but the
enrolment screen must show a discount per course. The total is
split by the largest-remainder method: each course's exact share is
floored, and the remaining whole taka go one at a time to the
largest fractional remainders, ties broken by course order. That
guarantees the per-course discounts always sum to exactly the
defined total, and no per-course payable ever goes negative (a
course's discount never exceeds its fee). The split is a pure
function (`EnrollmentPricing`), unit-tested directly.

### Mobile numbers are normalized

A mobile is stored with spaces and hyphens removed and an optional
leading '+' kept, and must be 10–15 digits. Reason: a number typed
with spaces must still match when searched (M5). Validation
rejects anything else with a 400.

### Discount percent: decimal, 0–100, max 2 decimals

Stored as `numeric(5,2)`. Missing means no discount (0). More than
2 decimals, below 0 or above 100 is a 400. The response echoes the
percentage, the totals, `totalPaid` 0 and `due` equal to the total
payable — payments arrive in M7, so nothing has been paid yet.

### A course outside the program is a 400, not a 404

The enrolment is about one program's courses, so a requested course
id that is not part of the chosen program is a validation error
(400). Only an unknown branch or program id is a 404.

### The branch dropdown sits at the top of the page

The brief's cashier branch picker (top of the page) is added with
this screen, because enrolment is the first screen that needs it:
the cashier picks their branch once, and the enrolment happens at
that branch. Payments (M7) reuse the same picker. The enrolment
button stays disabled until a branch is picked.

### Migrations: hand-written in M4

The `AddStudents` migration was written by hand, same as M2/M3 (no
`dotnet-ef` tool download in the sandbox). It was verified by
applying it to a scratch database in the verification run.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2/M3: no PostgreSQL server exists in this sandbox, so the
API tests boot the real API through `WebApplicationFactory` and
swap the Npgsql `DbContext` for SQLite in-memory. The final audit
(M12) must still exercise the API once against real PostgreSQL via
`docker compose up`.

## M5 — Student list & search

### One `?search=` parameter, name or mobile

The brief says the list is "searchable by name or mobile" but does
not specify how. One optional query parameter, `GET
/students?search=...`, matches against both fields at once:
case-insensitive partial match on the name, or partial match on the
mobile with spaces and hyphens ignored (stored mobiles are
normalized that way, so a search typed "0171 234" still finds
"01712345678"). A missing or whitespace-only search lists
everyone. Separate `?name=` / `?mobile=` parameters were
considered and rejected: one box in the UI means one parameter,
and a cashier should not have to decide which field a fragment
belongs to.

### Ordering: by name, then id

The list is ordered by student name, then id — deterministic on
every provider. Ordering by enrolment time was considered and
rejected: SQLite (the test double) cannot translate `ORDER BY` on
`DateTimeOffset` (the same limitation found in M3).

### Names come from joins, not extra lookups

Each list row carries the program and branch names, fetched by
joins in the repository query — one round trip, no N+1. Inner
joins are safe: the branch and program foreign keys are
delete-restricted, so every enrolment has both. The row is a
read-model record (`StudentListRow`); the repository returns it
directly and the service maps it to the response DTO.

### Totals come from the snapshot; nothing paid yet

`totalPaid` is 0 and `due` equals `totalPayable` for every row
until payments arrive in M7 — the same rule as the enrolment
response. No new entities and no migration in this milestone; the
list reads the M4 snapshot data.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2–M4: no PostgreSQL server exists in this sandbox, so the
API tests boot the real API through `WebApplicationFactory` and
swap the Npgsql `DbContext` for SQLite in-memory. The final audit
(M12) must still exercise the API once against real PostgreSQL via
`docker compose up`.

## M6 — Student details

### Details read the snapshot, never the live courses

`GET /students/{studentId}` returns the enrolment snapshot:
course-wise fee, discount and payable from the `StudentCourse`
rows, plus totals, total paid and due. The branch and program
names come from the repository lookups enrolment already uses
(`GetBranchAsync`, `GetProgramAsync`) — no new repository method
and no migration. The names are fetched because the details
screen shows them; the foreign keys are delete-restricted, so
both always exist for an enrolment (a missing name falls back to
an empty string, which is unreachable in practice).

### Payments and reversals are empty lists, with their shape fixed now

The response carries `payments` and `reversals` arrays, both
empty until M7/M8. Their item shapes are defined now
(`StudentPaymentResponse`: id, receipt number, amount,
receivedAt; `StudentReversalResponse`: id, payment id, receipt
number, amount, reason, reversedAt) so M7/M8 fill existing
fields instead of changing the details contract — and so the
details screen can already render the sections with honest empty
states. Total paid is 0 and due equals total payable until
payments arrive in M7.

### Unknown student is a 404

A `StudentNotFoundException` (Application) maps to 404 with a
plain message, the same pattern as unknown branch/program in
enrolment. No validation applies to a bare id lookup.

### The details screen opens from the list

Each list row has a "হিসাব দেখুন" button that loads the details
below the list. The details section shows the course table with
totals, total paid and due, and the payments and reversals
sections (empty states for now, ready for M7/M8). A "হিসাব বন্ধ
করুন" button closes it. Dates in the payment/reversal tables
are shown in Asia/Dhaka, per the brief's display rule.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2–M5: no PostgreSQL server exists in this sandbox, so
the API tests boot the real API through `WebApplicationFactory`
and swap the Npgsql `DbContext` for SQLite in-memory. The final
audit (M12) must still exercise the API once against real
PostgreSQL via `docker compose up`.

## M7 — Take payment

### Receipt numbers: 10 digits, branch-identifiable, sequential, no gaps

A receipt number is exactly 10 digits: the first two are the
branch code (01–99, from M2) and the remaining eight are a
per-branch sequence starting at 1 (`ReceiptNumber.Format`,
`ReceiptNumber.MaxSequence` 99,999,999). The sequence comes from a
`receipt_counters` row — one row per branch, holding the last
sequence handed out — read and updated inside the same database
transaction as the payment insert (`StudentRepository.
TakePaymentAsync`). The counter row is created the first time a
branch ever takes a payment. Because the counter and the payment
commit or roll back together, a failed payment never consumes a
number: no gaps. A unique index on `payments.receipt_number` is
the last line of defence: if two transactions somehow produced
the same number, the second insert fails and rolls back instead
of writing a duplicate. The counter is a plain row, not a
PostgreSQL sequence object: a database sequence hands out numbers
outside the transaction, so a rolled-back payment would leave a
gap — exactly what the brief forbids.

### Due is checked inside the transaction, against live data

The service validates the request shape (amount present and
greater than zero, branch present, `receivedAt` not in the
future) and returns 400s; the repository then re-reads the
student and sums the payments inside the serializable
transaction, and rejects the payment with a 422
(`PaymentExceedsDueException`, carrying the amount and the live
due) when the amount is above the remaining due. The check must
live in the transaction, not in the service: between a service
check and the insert, another payment could land and the total
would exceed the due. Total paid is the sum of the student's
payments — all of them count until reversals arrive in M8, when
the sum must exclude reversed ones.

### Concurrency: Redis lock coordinates, the database decides

Concurrent operations on the same student must be serialized,
and production runs multiple app instances, so an in-process lock
is not enough. The design has two layers:

1. **Redis distributed lock** (`RedisStudentOperationLock`):
   key `student-operation-lock:{studentId}`, value a random token,
   `SET NX PX 10000` (10-second expiry so a crashed holder can
   never block a student forever). The holder releases it with a
   Lua script that deletes the key only when its value is still
   the holder's token — a lock that expired and was taken by
   someone else is never deleted by mistake. A caller waits up to
   2 seconds for a held lock (polling every 50 ms) and then gets
   Busy → 409 ("another payment is in progress, try again").
2. **The database transaction is the source of truth.** The
   payment runs in a serializable transaction with the due check,
   the counter update and the insert atomic, plus the unique
   receipt index. If the lock store is unreachable, the service
   proceeds anyway (`StoreUnavailable` → database-only
   serialization) and the payment still succeeds — a payment is
   never refused just because the cache is down. If two
   transactions race past a missing lock, the loser fails to
   commit and the repository maps the `DbUpdateException` to a
   409, never to an overpayment or a duplicate receipt.

The lock connects lazily (`ConnectionStrings:Redis`,
`localhost:6379` in dev): the app starts and payments work with
no Redis running at all. A failed connection attempt is not
retried for 5 seconds, so a down Redis costs at most one
1-second connect timeout per 5-second window instead of one per
payment, and the lock recovers when Redis comes back
(`AbortOnConnectFail=false`, 1-second timeouts). Release
failures are swallowed — the 10-second expiry cleans up, and a
payment must never fail because its lock could not be released.

Honest limit: the parallel-payment property (total never exceeds
due, receipts unique) is proven by the service-level concurrency
test against the test double and by the serializable-transaction
design, but true multi-instance concurrency — two app instances
against real PostgreSQL + Redis — can only be proven in M12
(`docker compose up`). The SQLite test double cannot run two
write transactions on one shared in-memory connection, so no
repository-level race test is attempted there.

### The payment branch is the cashier's branch, not the enrolment branch

The brief says a student pays at any branch counter, and the
receipt number and the daily collection report both follow the
payment's branch. So the request carries a `branchId` — the
branch picked in the dropdown at the top of the page — which
need not be the branch the student enrolled at. Unknown branch
is a 404 (its code forms the first two digits of the receipt
number). The response carries the branch name and the totals
after the payment, so the UI updates without another round trip.

### `receivedAt`: optional, never in the future, 60 seconds of tolerance

Missing `receivedAt` means "now" (server time). A given value
must not be in the future — with 60 seconds of tolerance for
clock skew between the cashier's computer and the server, so a
payment stamped "now" is not rejected for being seconds ahead.
The value is stored with timezone (`timestamp with time zone`)
and every date/time is shown in Asia/Dhaka, per the brief. The
collection report (M9) counts the payment on its `receivedAt`
day, which is why the field exists at all.

### Error mapping: 422 carries the numbers, 409 means retry

`PaymentExceedsDueException` maps to 422 with `{ error, amount,
due }` in the body, so the UI can say in Bangla how much is
still due without parsing text. `StudentOperationInProgress-
Exception` (lock busy, or a transaction that could not commit)
and `ReceiptSequenceExhaustedException` (99,999,999 payments at
one branch — practically unreachable, but explicit rather than
silently overflowing) map to 409. Validation failures are 400s
through the existing `ValidationProblem` shape; unknown student
or branch is a 404.

### The frontend guards double-submit; the server guards double-payment

The "টাকা নাও" button disables while the request is in flight,
so double-clicking cannot send two requests. If two requests
somehow reach the server anyway, the per-student lock serializes
them and the second one re-checks the due after the first
commits — it gets a 422 (or a 409), never a second payment for
the same money. The form pre-checks the amount against the due
client-side with a Bangla message, but the server is the
authority: the form's check is convenience, not correctness.
When the due reaches zero the form is replaced by a "no due
left" note. On success the receipt number and the new due are
shown, the payment joins the list, and the student list below
reloads so its totals move too.

### Two small fixes found while building M7

- `Payment.Create` referenced `ReceiptNumber.IsValid(...)`, but
  inside the `Payment` class the name `ReceiptNumber` resolves
  to the instance property, not the static rules class — the
  build failed with CS0120. Fixed by fully qualifying the call.
  (A naming trap worth remembering: a property and a sibling
  type with the same name shadow each other.)
- `StudentRepository.ListPaymentsAsync` ordered by
  `ReceivedAtUtc` in the query, which SQLite cannot translate
  (ORDER BY on DateTimeOffset — the same reason the M5 student
  list orders by name, not enrolment time). The details endpoint
  returned 500 in the API tests until the ordering moved into
  memory after a plain read; one student's payments are few, so
  the in-memory sort is cheap and behaves identically on
  PostgreSQL.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2–M6. No Redis runs in this sandbox, so the API tests
also prove the lock fallback end to end: the Redis lock reports
StoreUnavailable and every payment still goes through on the
database transaction alone.

## M8 — Reversal

### The reversal snapshots the payment, and the payment row never changes

A `Reversal` records the original payment's branch, receipt
number and amount, the cashier's reason and the reversal time
(`Reversal.Create` takes the payment and copies those fields).
The payment row itself is never edited or deleted — the brief
forbids both — so a reversed payment still appears in the
student's payment history, but its amount no longer counts
towards the total paid. Reversal is always in full, never in
part: the brief has no partial-reversal rule, and a partial
reversal would make the receipt-number and due rules ambiguous.

### One reversal per payment: checked in the transaction, unique index as backstop

`ReversePaymentAsync` runs in one serializable transaction: it
re-reads the payment, checks for an existing reversal row for
that payment (409 when one exists), inserts the reversal, and
commits. A unique index on `reversals.payment_id` is the backstop:
if two transactions somehow both passed the check, the second
insert fails and rolls back instead of writing a second
reversal. The `DbUpdateException` handler re-checks after the
rollback — a reversal row now visible means the other reversal
won (409 "already reversed"), otherwise the cashier retries
(409 "in progress"). The receipt counter is never touched by a
reversal: the reversed receipt number is never reused because
receipt numbers only ever come from the counter, and the next
payment simply takes the next sequence number (proven by test:
pay → 0100000001, reverse, pay again → 0100000002).

### The reason is required, at most 500 characters

The brief says the cashier must write a reason for the Reverse
button. The service validates it (400 when missing, blank or
over 500 characters) and trims it; the domain enforces the same
rule in `Reversal.Create`. 500 characters is a reasonable bound
for a short explanation, recorded here because the brief does not
specify one. The reversal time is always "now" (server time):
the brief gives no client-supplied time for a reversal, unlike
`receivedAt` for payments.

### Totals exclude reversed amounts, everywhere

Total paid is the sum of a student's payments minus the amounts
of its reversed payments, and due is total payable minus that.
The rule is applied in all three places that compute totals, so
the list, the details and the payment/reversal responses can
never disagree: the repository's `TakePaymentAsync` due check
(so a reversed payment frees the due for a new payment),
`ListAsync` (a second grouped query for reversed amounts per
student), and the details response (payments minus reversals).
The fake repository in the service tests mirrors the same rule
with one `TotalPaidFor` helper.

### Reversal day and branch are fixed at reversal time, for M9

The reversal row stores the original payment's branch and the
reversal timestamp, and the (BranchId, ReversedAtUtc) index
serves the daily collection report. A reversal counts on its
reversal day in the original payment's branch — never in the
cashier's current branch, and never on the payment's day — so a
later reversal never changes an earlier day's report. "Day"
means the Asia/Dhaka calendar day, as decided in M1.

### Concurrency: the same per-student lock as payments

A reversal and a payment on the same student must serialize
(the brief: concurrent operations on the same student). The
service looks the payment up first (404 when unknown), then
acquires the per-student Redis lock for that payment's student
— Busy → 409, StoreUnavailable → proceed with database-only
serialization, exactly like M7's payment flow. The lock is the
coordination layer; the serializable transaction plus the
unique index is the source of truth. Two simultaneous reversals
of the same payment were proven to yield exactly one success at
the service level; true multi-instance concurrency can only be
proven in M12 (`docker compose up`), same honest limit as M7.

### The frontend guards double-submit; the server guards double-reversal

The "ফেরত দিন" button opens an inline reason form with a
confirm step, and the confirm button disables while the request
is in flight, so double-clicking cannot send two requests. If
two requests somehow reach the server anyway, the per-student
lock serializes them and the second one finds the first
reversal already recorded — a 409 ("already reversed"), never a
second reversal. A reversed payment's row shows "ফেরত দেওয়া
হয়েছে" instead of the button, so the cashier cannot even try
again from the UI. On success the reversal joins the list and
the totals move in place, and the student list reloads.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2–M7: no PostgreSQL server exists in this sandbox, so
the API tests boot the real API through `WebApplicationFactory`
and swap the Npgsql `DbContext` for SQLite in-memory. The final
audit (M12) must still exercise the API once against real
PostgreSQL via `docker compose up`.

## M9 — Daily collection report

### "Day" means the Asia/Dhaka calendar day, as a UTC window

The service takes the `date` query value as a plain calendar
date (`DateOnly.TryParseExact` with the exact `yyyy-MM-dd`
format — a datetime or any other format is a 400) and turns it
into a midnight-to-midnight window in the report timezone:
`TimeZoneInfo.ConvertTimeToUtc(day 00:00, zone)` for the start,
plus exactly 24 hours for the end. Asia/Dhaka has no daylight
saving, so the window is always exactly 24 hours. The
repository compares instants against that window, never local
times: payments by `ReceivedAtUtc`, reversals by
`ReversedAtUtc`. Every stored timestamp is UTC (payments are
normalized to UTC in the service in M7, reversals are stamped
with `UtcNow` in M8), so the window means the same instant on
the SQLite test double and on PostgreSQL `timestamptz`.

### The timezone comes from configuration, with the brief's default

`TimeZoneInfo` is registered in the Infrastructure composition
root from the `App:TimeZone` setting, defaulting to
`Asia/Dhaka` when the setting is absent. The service takes it
as an optional constructor argument and falls back to
`TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka")` when no
timezone is supplied (the unit tests construct the service
directly, so they get the brief's default without a host).
Making the zone a setting rather than a hard-coded constant
keeps the code honest about where the rule lives, and keeps the
door open for a future deployment in another country — but the
brief's rule is Asia/Dhaka, and that is the default everywhere.

### Payments count on their receivedAt day, reversals on their reversal day

A payment that was later reversed still appears in the
payments list of its `receivedAt` day — it happened that day —
and the reversal is a separate row on the reversal day, in the
original payment's branch (snapshotted in the reversal row in
M8, never the cashier's current branch). So a later reversal
never changes an earlier day's report: the earlier day's
payments list is untouched, and only the reversal day gains a
reversal row. The response carries both lists plus three totals
— total collected, total reversed, net collected — computed
from the same two lists, so the totals and the breakdown can
never disagree. Unknown branch → 404; missing or malformed
date → 400.

### The day window is applied in memory, because SQLite cannot translate DateTimeOffset comparisons

EF Core's SQLite provider cannot translate `DateTimeOffset`
comparisons (`>=`, `<`) at all — the first M9 test run failed
with 6 API 500s on exactly this. The repository therefore
reads one branch's rows (the branch filter does translate and
uses the index, so the read is scoped) and applies the window
and the ordering in memory. The same limitation already forced
in-memory ordering in M3/M5/M7 (SQLite cannot translate
`ORDER BY` on `DateTimeOffset` either). One branch's one day of
rows is small, so the in-memory filter and sort are cheap and
behave identically on PostgreSQL. On PostgreSQL the same
server-side range filter would translate fine against
`timestamptz` — the in-memory step is a test-double workaround,
not a production requirement.

### Production alternative: a persisted Dhaka-day column

If the report ever has to run over a whole institute's history
instead of one branch and one day, the in-memory window stops
being cheap. The honest production alternative is a persisted
column on payments and reversals holding the Asia/Dhaka
calendar day of `receivedAt` / reversal time (a plain `date`,
indexed per branch), so the report becomes one indexed
equality filter per table. That column is deliberately not
added now: it would duplicate a value derivable from the
timestamp, and the brief's report is one branch, one day. M12
should re-check this decision if the report's scope grows.

### The report screen reuses the branch picker

The frontend "দৈনিক collection" section has a branch picker, a
date picker (defaulting to today), the three totals, and the
payment and reversal tables with Bangla empty states and
Bangla error messages (unknown branch, bad date). It reads
from the same `GET /branches/{id}/collections?date=` endpoint,
so the screen and the API can never disagree about a day's
numbers.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2–M8: no PostgreSQL server exists in this sandbox, so
the API tests boot the real API through `WebApplicationFactory`
and swap the Npgsql `DbContext` for SQLite in-memory. The final
audit (M12) must still exercise the API once against real
PostgreSQL via `docker compose up` — including this endpoint,
because the in-memory window is the one place where the test
double and PostgreSQL take different paths.

## M10 — Branch due report (bonus, brief §1.6)

### API design: GET /branches/{branchId}/due, enrolled students grouped by program

The brief leaves the API design to the candidate: "Branch-এর due
report: একটা branch-এ ভর্তি হওয়া সব student-এর মোট due, program
অনুযায়ী ভাগ করে। API আপনি নিজে design করবেন।" The chosen
design is `GET /branches/{branchId}/due`, returning the branch,
the number of enrolled students, total payable / total paid /
total due, and one row per program (program id and name,
student count, total payable, total paid, total due). The
grand totals are computed from the program rows in the response
DTO, so the totals and the breakdown can never disagree.
Unknown branch → 404; there is no date parameter — the due is a
current balance, not a day's activity.

### Scope is the enrolment branch, not the payment branch

The report covers the students enrolled at the branch
(`Student.BranchId`), grouped by program — the brief's wording
is "একটা branch-এ ভর্তি হওয়া সব student". A payment taken at
another branch's counter still counts towards the student's due
here: the due belongs to the enrolment, and the enrolment
belongs to this branch. The daily collection report (M9) is the
opposite — it follows the payment's branch — because it reports
a counter's cash, while this report reports a branch's
outstanding fees. The distinction is locked in by a service
test and an API test, so the rule is proven rather than assumed.

### Due is the same rule as the list and the details

Due is total payable (from the enrolment snapshot) minus
non-reversed payments — the same rule as the student list (M5)
and the details (M6). The repository reuses the list's two
grouped queries (payments per student, reversed amounts per
student) and groups in memory, so the three places that compute
due can never disagree. A reversed payment frees the due again
(M8), which the tests prove.

### Grouping in memory, programs ordered alphabetically

The repository reads one branch's students (plain read), the
grouped payment/reversal sums, and the program names, then
groups by program in memory and orders the programs
alphabetically by name (like `GET /programs`). A `GroupBy` over
joins would translate differently on the SQLite test double
than on PostgreSQL — the same family as the M9 in-memory
window — and one branch's students are few, so the in-memory
grouping is cheap and behaves identically on both providers. A
program with no enrolments at this branch does not appear.
M12 must exercise this endpoint against real PostgreSQL, like
the M9 report.

### API tests use SQLite in-memory, not PostgreSQL

Same as M2–M9: no PostgreSQL server exists in this sandbox, so
the API tests boot the real API through `WebApplicationFactory`
and swap the Npgsql `DbContext` for SQLite in-memory. The final
audit (M12) must still exercise the API once against real
PostgreSQL via `docker compose up` — including this endpoint,
because the in-memory grouping is a second place where the
test double and PostgreSQL take different paths.

## M11 — Load test (bonus, brief §1.6)

### A deterministic driver, not k6

No k6 binary and no Docker exist in this sandbox, so the load
test is a small deterministic .NET console driver under
`load-test/` (`StudentFeeLedger.LoadTest`, `run.sh`), not a k6
script. It boots the real API in-process through
`WebApplicationFactory` — the same pattern as the API tests —
and hammers it with real HTTP requests from `HttpClient`.
The driver takes its counts as arguments
(`--workers`, `--enrolments`, `--payments`, `--reads`) with
fixed defaults (10 / 50 / 20 / 200), uses no randomness, and
exits 0 only when every correctness check passes. A k6 script
would be the better tool on a machine that has k6; the
deterministic driver is the honest substitute here, and it
exercises exactly the code paths the brief cares about
(concurrent enrolments, concurrent payments on one student,
mixed reads).

### File-based SQLite, not :memory:, because writers must be concurrent

The API tests use a single shared `:memory:` SQLite connection,
which is fine for sequential requests but is not thread-safe
for concurrent commands. The load test therefore uses a
**file-based** SQLite database (fresh temp file per run, deleted
at start) with `Cache=Shared`, so each request's `DbContext`
gets its own connection. Two settings make concurrent writers
work instead of failing immediately:

- **WAL mode** (`PRAGMA journal_mode=WAL`), set once at
  startup, so readers do not block the writer.
- **Busy timeout** (`PRAGMA busy_timeout = 30000`), applied to
  every connection through a `DbConnectionInterceptor`, so a
  writer waits up to 30 seconds for the database lock instead
  of failing at once with SQLITE_BUSY.

The driver sets its working directory to its own output
directory before creating the factory, because
`WebApplicationFactory` finds the Api project from the
`MvcTestingAppManifest.json` the SDK generates there. EF Core's
per-statement Information logging is silenced to Warning for
the run (environment variables in `run.sh`), so the report is
readable — the logging change is local to the run, not a
product change.

### The scenarios and what they prove

- **Concurrent enrolments** (50 students, 10 workers): every
  enrolment must return 201 with totalPayable 10000.
- **Concurrent payments on one student** (20 × 1000 taka
  against a due of 10000, 10 workers): exactly 10 must succeed
  and 10 must be rejected with 422; the 10 receipts must be
  exactly the branch sequence 0100000001–0100000010 — no gaps,
  no duplicates; the final account must be totalPaid 10000,
  due 0. This is the brief's hardest rule under load, and the
  load test is its end-to-end proof on top of M7's
  service-level parallel test.
- **Mixed reads** (200 requests across `GET /students`, the
  daily collection report and the branch due report, 10
  workers): all must return 200.

Latency is measured per request with `Stopwatch`; the report
gives count, wall time, throughput and mean/min/p50/p95/p99/
max. Results are written to `load-test/results.json` and
recorded in the README — only numbers actually measured in
the run are reported, never invented ones.

### How to read the numbers (honest limits)

- The numbers are measured against the **SQLite test double,
  in-process** (TestServer transport, no real network), with no
  PostgreSQL and no Redis. They are not production numbers:
  re-run the driver against `docker compose up` for those
  (M12). The Redis lock falls back to database-only
  serialization here, exactly as in the API tests.
- Payments on the **same** student are serialized by design
  (M7), so the same-student throughput is the worst case, not
  the system's general payment throughput — the p50 is one
  uncontended payment, the tail is queueing behind the lock.
  Enrolments and reads show the same shape (fast p50, long
  tail) because SQLite has a single writer.
- Numbers move between runs on a shared VM (an earlier run
  gave enrolments 77.7 req/s and reads 254.9 req/s against
  49.3 and 356.7 in the recorded run). Treat them as an order
  of magnitude, not a benchmark.

### The driver is a tool, not product code

`load-test/` is not part of the backend solution and adds no
xUnit tests (the test count stays 321): it is a throwaway
driver kept in the repo so the measurement is reproducible.
It adds no dependency to the product — the
`Microsoft.AspNetCore.Mvc.Testing` and
`Microsoft.EntityFrameworkCore.Sqlite` packages are
test-only references of the driver project, and the product
itself still has zero AI dependency.

## M12 — Final audit

### Dependency audit: full list, zero AI runtime dependency

Every package the product runs on, inspected in M12 (all
`.csproj` files and `frontend/package.json`):

| Package | Version | Where | Why |
|---|---|---|---|
| Microsoft.EntityFrameworkCore | 8.0.11 | Api, Infrastructure, Tests | ORM, migrations |
| Microsoft.EntityFrameworkCore.Design | 8.0.11 | Infrastructure | `dotnet ef` tooling support |
| Npgsql.EntityFrameworkCore.PostgreSQL | 8.0.11 | Infrastructure | PostgreSQL provider |
| StackExchange.Redis | 2.8.16 | Infrastructure | Redis distributed lock (M7) |
| Microsoft.Extensions.DependencyInjection.Abstractions | 8.0.2 | Application, Infrastructure | DI contracts |
| Microsoft.EntityFrameworkCore.Sqlite | 8.0.11 | Tests, load-test driver only | Test double, never in the product |
| Microsoft.AspNetCore.Mvc.Testing | 8.0.11 | Tests, load-test driver only | WebApplicationFactory |
| Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, coverlet.collector | 17.8.0 / 2.5.3 / 6.0.0 | Tests only | Test runner |
| React, React DOM | 18.3.1 | Frontend | UI (brief: React 18+) |
| TypeScript, Vite, @vitejs/plugin-react, @types/*, oxlint | ~7.0.2 / ^8.4.0 / ^6.3.0 | Frontend dev only | Build/lint tooling |

No OpenAI/ChatGPT/Claude/Gemini API, no LLM integration, no
chatbot, no ML model, no vector database, no embedding model,
no RAG, no AI SDK, no AI cloud service, no AI-powered
third-party API — in the product or in any dependency. A
keyword sweep of all source files (`openai|chatgpt|claude|
gemini|anthropic|llm|embedding|vector|tensorflow|onnx|ml.net`)
found only false positives ("enrollment" contains "llm").
There are no background workers and no outbound HTTP calls
from the product at all — the only `HttpClient` in the repo
is the load-test driver's own, which calls the API under
test. External services at runtime: PostgreSQL 16 (source of
truth) and Redis 7 (coordination only), both from environment
variables, both replaceable without touching business rules.

### Security review (M12)

- **No committed secrets.** Secret grep over the whole repo
  and over the full git history: clean. No `.env` file is
  tracked (git-ignored); only `.env.example` with dev-only
  placeholders is committed. Connection strings come from
  environment variables; `appsettings.json` carries localhost
  dev defaults with no password. The PostgreSQL password used
  for the M12 real-stack run lived only in the shell, never in
  a file or a commit.
- **SQL injection:** the repository uses no raw SQL at all
  (verified by grep for `FromSqlRaw` / `ExecuteSqlRaw` — the
  only `ExecuteSqlRawAsync` in the repo is the load-test
  driver's `PRAGMA journal_mode=WAL`, a fixed string, not
  user input). All queries are EF Core LINQ, parameterized
  by the provider.
- **Input validation:** every endpoint validates its input
  shape (400 with field errors) before touching the
  database; money is integer whole taka; discount 0–100 with
  max 2 decimals; reason required for reversal; `receivedAt`
  never in the future.
- **CORS (fixed in M12 — see below).** No authentication is
  built, per the brief (no login; the cashier picks a branch
  from a dropdown).

### CORS was missing — the one real gap the audit found

`Program.cs` had no CORS configuration at all, and the
frontend calls the API directly from the Vite dev server
(`http://localhost:5173` → `http://localhost:8080`). In a
browser that cross-origin fetch is blocked without an
`Access-Control-Allow-Origin` header — so no screen could
work against a separately running API, which breaks the
brief's "all work must be possible through UI" rule. (The
API tests never caught it: `WebApplicationFactory` runs
in-process, so there is no cross-origin request to block.)
Fixed in M12: a `Frontend` CORS policy in `Program.cs`,
origins from `App:FrontendOrigins` (comma-separated,
default `http://localhost:5173,http://localhost:4173`),
`AllowAnyHeader`/`AllowAnyMethod`, `app.UseCors` before the
endpoints. Verified against the real stack: a preflight from
`http://localhost:5173` returns 204 with
`Access-Control-Allow-Origin: http://localhost:5173`, an
actual GET carries the header, and an unknown origin gets
no header.

### ValidationException consolidated (M12)

The duplicated `ValidationException` (M2 `Application.
Branches` vs M3 `Application.Common`) is now one type:
the Branches copy is deleted, `BranchService`,
`BranchEndpoints` and `BranchServiceTests` use the shared
`Application.Common.ValidationException`. The two types were
byte-identical, so the consolidation is a pure deletion plus
`using` changes — the full suite (321 tests) still passes,
including the branch validation tests. No behaviour changed.

### Real-stack verification (M12) — the deferred item, now done

No Docker exists in this sandbox, so PostgreSQL 16 and
Redis 7 were installed with apt instead (the same versions
`docker-compose.yml` uses). Both servers were started, a
`ledger` role/database created, and the API run against them:

- **Migrations:** all 5 hand-written migrations applied
  cleanly to real PostgreSQL 16 with `Database.Migrate()`
  (throwaway runner in `/tmp`, not part of the repo) — the
  first proof the migrations are valid PostgreSQL, not just
  SQLite.
- **Functional checks:** 36 checks against the live API,
  all passing — CORS preflight/actual/reject, discount
  rounding 87.5 → 88, fee snapshot after a fee change,
  receipt `0100000001` then `0100000002` after a reversal
  (never reused), 422 overpayment, 400 future `receivedAt`,
  reversal once only (second → 409), due restored to 612,
  collection report (collected 300, reversed 200, net 100),
  due report totals, search by name/mobile, 404s, malformed
  and missing date → 400.
- **Multi-instance concurrency (the brief's hardest rule,
  proven for real):** two API instances (`:8080` + `:8081`)
  against the same PostgreSQL + Redis, 20 parallel payments
  of 1000 against one student's due of 10000, split across
  both instances — exactly 10 succeeded, 10 rejected with
  422, receipts `0100000003`–`0100000012` (continuing the
  branch sequence from the earlier checks — no gaps, no
  duplicates), final totalPaid 10000, due 0. Parallel
  double-reversal across the two instances: exactly one
  201, one 409.
- **Load test on the real stack:** the driver gained a
  `--base-url` mode in M12 (same seed, scenarios and
  checks; only the transport/database differ) and was run
  against the live API: enrolments 471.9 req/s, payments
  28.9 req/s (10 succeeded + 10 × 422, receipts
  `0300000001`–`0300000010`, due 0), reads 202.4 req/s.
  Full numbers in `load-test/results-real-stack.json` and
  the README. The in-process SQLite driver was re-run after
  the change and still passes, so the new mode did not
  break the old one.
- **What is still not proven:** the `docker compose up`
  path itself was not run (no Docker in this sandbox) —
  the compose file is unchanged and uses the same images
  verified locally (postgres:16-alpine, redis:7-alpine),
  but a reviewer should still run `docker compose up
  --build` once on their own machine. The numbers above
  are from this VM (4 vCPU, shared), not a benchmark.

### Requirements re-check (M12, against the brief §1.3–§1.6)

All 11 API endpoints implemented and verified live; both
bonuses done. Tricky rules, each proven by test and (in M12)
live: whole-taka money; discount 0–100, max 2 decimals,
87.5 → 88; fee change never touches enrolled students;
due = payable − non-reversed payments; overpayment → 422
even under concurrency; 10-digit branch-identifiable
receipts, sequential, no gaps, no duplicates, even on
failed payments; payment never edited/deleted, reversed
at most once (second → 409), receipt never reused;
payment counts on its `receivedAt` day, reversal on its
reversal day in the original payment's branch, "day" =
Asia/Dhaka; `receivedAt` never in the future; concurrent
operations on the same student serialized (Redis lock +
serializable transaction, two-instance proof in M12);
no login, branch dropdown at the top of the page; all work
through the UI (CORS fixed in M12); double-click guards on
Take payment and Reverse (button disabled while saving,
server serializes anyway); all dates/times shown in
Asia/Dhaka; errors in user-friendly Bangla, no blank pages.
Backend on `http://localhost:8080`; PostgreSQL/Redis and
frontend backend URL via environment variables. Repo has
`backend/` and `frontend/` with incremental commit history,
README (run + test instructions), DECISIONS.md, AI_USAGE.md.
The assignment PDF itself was never published or shared.
