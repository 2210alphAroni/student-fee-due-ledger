import { useCallback, useEffect, useState } from 'react'
import './App.css'

/**
 * Milestone 1 shell + Milestone 2 Setup screen (branches).
 *
 * The brief's UI is in Bangla, so this screen is in Bangla. The branch
 * dropdown at the top of the page (cashier picks their branch) comes
 * with the later screens that need it (enrollment, payments); this
 * milestone only creates and lists branches.
 *
 * No UI library: native form controls are enough for an admin setup
 * screen, and they keep the dependency list auditable.
 */

type Branch = {
  id: string
  code: number
  name: string
  createdAtUtc: string
}

type ApiError = {
  error?: string
  errors?: Record<string, string[]>
}

function apiErrorMessage(data: ApiError | null): string {
  if (data?.errors) {
    const first = Object.values(data.errors).flat()[0]
    if (first) return first
  }
  if (data?.error) return data.error
  return 'কিছু একটা ভুল হয়েছে। আবার চেষ্টা করুন।'
}

function App() {
  const apiUrl = import.meta.env.VITE_API_URL as string | undefined

  const [branches, setBranches] = useState<Branch[]>([])
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [name, setName] = useState('')
  const [saving, setSaving] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)
  const [savedMessage, setSavedMessage] = useState<string | null>(null)

  const loadBranches = useCallback(async () => {
    if (!apiUrl) {
      setLoadError('Backend-এর ঠিকানা (VITE_API_URL) দেওয়া হয়নি।')
      setLoading(false)
      return
    }
    setLoading(true)
    setLoadError(null)
    try {
      const res = await fetch(`${apiUrl}/branches`)
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      const data = (await res.json()) as Branch[]
      setBranches(data)
    } catch {
      setLoadError('ব্রাঞ্চের তালিকা আনতে পারিনি। সার্ভার চলছে কি না দেখুন।')
    } finally {
      setLoading(false)
    }
  }, [apiUrl])

  useEffect(() => {
    void loadBranches()
  }, [loadBranches])

  async function createBranch() {
    if (!apiUrl || saving) return
    const trimmed = name.trim()
    if (!trimmed) {
      setFormError('ব্রাঞ্চের নাম লিখুন।')
      return
    }
    setSaving(true)
    setFormError(null)
    setSavedMessage(null)
    try {
      const res = await fetch(`${apiUrl}/branches`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ name: trimmed }),
      })
      if (!res.ok) {
        const data = (await res.json().catch(() => null)) as ApiError | null
        setFormError(apiErrorMessage(data))
        return
      }
      const created = (await res.json()) as Branch
      setBranches((prev) => [...prev, created].sort((a, b) => a.code - b.code))
      setName('')
      setSavedMessage(`"${created.name}" ব্রাঞ্চ তৈরি হয়েছে (কোড ${created.code})।`)
    } catch {
      setFormError('সার্ভারের সাথে যোগাযোগ করা যাচ্ছে না।')
    } finally {
      setSaving(false)
    }
  }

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

      <section className="setup" aria-label="ব্রাঞ্চ সেটআপ">
        <h2>সেটআপ — ব্রাঞ্চ</h2>

        <form
          className="branch-form"
          onSubmit={(e) => {
            e.preventDefault()
            void createBranch()
          }}
        >
          <label htmlFor="branch-name">ব্রাঞ্চের নাম</label>
          <input
            id="branch-name"
            type="text"
            value={name}
            maxLength={100}
            placeholder="যেমন: ধানমন্ডি"
            onChange={(e) => setName(e.target.value)}
            disabled={saving}
          />
          <button type="submit" disabled={saving || name.trim() === ''}>
            {saving ? 'তৈরি হচ্ছে…' : 'ব্রাঞ্চ তৈরি করুন'}
          </button>
        </form>
        {formError && <p className="error" role="alert">{formError}</p>}
        {savedMessage && <p className="success" role="status">{savedMessage}</p>}

        <h3>সব ব্রাঞ্চ</h3>
        {loading && <p>তালিকা আনা হচ্ছে…</p>}
        {loadError && (
          <p className="error" role="alert">
            {loadError}{' '}
            <button type="button" onClick={() => void loadBranches()}>
              আবার চেষ্টা করুন
            </button>
          </p>
        )}
        {!loading && !loadError && branches.length === 0 && (
          <p className="note">এখনো কোনো ব্রাঞ্চ তৈরি হয়নি।</p>
        )}
        {!loading && !loadError && branches.length > 0 && (
          <ul className="branch-list">
            {branches.map((b) => (
              <li key={b.id}>
                <span className="branch-code">{b.code}</span>
                <span>{b.name}</span>
              </li>
            ))}
          </ul>
        )}
      </section>

      <p className="note">
        Milestone 2 — branch management. More screens arrive in the next
        milestones.
      </p>
    </main>
  )
}

export default App
