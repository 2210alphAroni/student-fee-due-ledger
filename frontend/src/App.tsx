import './App.css'

/**
 * Placeholder shell for Milestone 1 (skeleton only).
 *
 * The real screens (Setup, Enrollment, Student list, Student details,
 * Daily collection) are built milestone by milestone. This page only
 * proves the React app builds, runs and can reach the backend.
 */
function App() {
  const apiUrl = import.meta.env.VITE_API_URL as string | undefined

  return (
    <main className="shell">
      <h1>Student Fee ও Due Ledger</h1>
      <p>
        Fee and due ledger for an IT training institute. Cashiers and admins
        do every task from this UI — no Postman or direct database access.
      </p>
      <p>
        Backend API: <code>{apiUrl ?? 'not configured'}</code>
      </p>
      <p className="note">
        Milestone 1 — project skeleton. Feature screens arrive in the next
        milestones.
      </p>
    </main>
  )
}

export default App
