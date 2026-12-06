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
