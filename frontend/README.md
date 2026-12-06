# Frontend — Student Fee ও Due Ledger

React 18 + TypeScript + Vite.

See the repository root `README.md` for the full project overview, how to
run the app, and the milestone plan.

## Run locally

```bash
cp .env.example .env   # VITE_API_URL points at the backend (default http://localhost:8080)
npm install
npm run dev            # http://localhost:5173
npm run build          # production build (runs tsc + vite build)
```

## Structure

- `src/App.tsx` — application shell (feature screens are added milestone by milestone)
- `src/main.tsx` — entry point
