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

type Course = {
  id: string
  name: string
  fee: number
}

type Program = {
  id: string
  name: string
  courses: Course[]
  createdAtUtc: string
}

type CourseRow = {
  name: string
  fee: string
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

  const [programs, setPrograms] = useState<Program[]>([])
  const [programsLoading, setProgramsLoading] = useState(true)
  const [programsError, setProgramsError] = useState<string | null>(null)
  const [programName, setProgramName] = useState('')
  const [courseRows, setCourseRows] = useState<CourseRow[]>([{ name: '', fee: '' }])
  const [savingProgram, setSavingProgram] = useState(false)
  const [programFormError, setProgramFormError] = useState<string | null>(null)
  const [programSavedMessage, setProgramSavedMessage] = useState<string | null>(null)
  const [feeDrafts, setFeeDrafts] = useState<Record<string, string>>({})
  const [feeSaving, setFeeSaving] = useState<Record<string, boolean>>({})
  const [feeError, setFeeError] = useState<string | null>(null)
  const [feeMessage, setFeeMessage] = useState<string | null>(null)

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

  const loadPrograms = useCallback(async () => {
    if (!apiUrl) {
      setProgramsError('Backend-এর ঠিকানা (VITE_API_URL) দেওয়া হয়নি।')
      setProgramsLoading(false)
      return
    }
    setProgramsLoading(true)
    setProgramsError(null)
    try {
      const res = await fetch(`${apiUrl}/programs`)
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      const data = (await res.json()) as Program[]
      setPrograms(data)
      const drafts: Record<string, string> = {}
      for (const p of data) {
        for (const c of p.courses) drafts[c.id] = String(c.fee)
      }
      setFeeDrafts(drafts)
    } catch {
      setProgramsError('প্রোগ্রামের তালিকা আনতে পারিনি। সার্ভার চলছে কি না দেখুন।')
    } finally {
      setProgramsLoading(false)
    }
  }, [apiUrl])

  useEffect(() => {
    void loadPrograms()
  }, [loadPrograms])

  async function createProgram() {
    if (!apiUrl || savingProgram) return
    const trimmedName = programName.trim()
    const courses = courseRows
      .map((r) => ({ name: r.name.trim(), fee: r.fee.trim() }))
      .filter((r) => r.name !== '' || r.fee !== '')
    if (!trimmedName) {
      setProgramFormError('প্রোগ্রামের নাম লিখুন।')
      return
    }
    if (courses.length === 0) {
      setProgramFormError('অন্তত একটা কোর্স যোগ করুন।')
      return
    }
    const parsed: { name: string; fee: number }[] = []
    for (const c of courses) {
      if (!c.name) {
        setProgramFormError('সব কোর্সের নাম লিখুন।')
        return
      }
      const fee = Number(c.fee)
      if (c.fee === '' || !Number.isInteger(fee) || fee < 0) {
        setProgramFormError(`"${c.name}" কোর্সের ফি পূর্ণ টাকায় লিখুন (০ বা তার বেশি)।`)
        return
      }
      parsed.push({ name: c.name, fee })
    }
    setSavingProgram(true)
    setProgramFormError(null)
    setProgramSavedMessage(null)
    try {
      const res = await fetch(`${apiUrl}/programs`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ name: trimmedName, courses: parsed }),
      })
      if (!res.ok) {
        const data = (await res.json().catch(() => null)) as ApiError | null
        setProgramFormError(apiErrorMessage(data))
        return
      }
      const created = (await res.json()) as Program
      setProgramName('')
      setCourseRows([{ name: '', fee: '' }])
      setProgramSavedMessage(`"${created.name}" প্রোগ্রাম তৈরি হয়েছে (${created.courses.length}টি কোর্স)।`)
      // Refresh from the server so the list order is the server's order.
      await loadPrograms()
    } catch {
      setProgramFormError('সার্ভারের সাথে যোগাযোগ করা যাচ্ছে না।')
    } finally {
      setSavingProgram(false)
    }
  }

  async function changeCourseFee(courseId: string, courseName: string) {
    if (!apiUrl || feeSaving[courseId]) return
    const raw = (feeDrafts[courseId] ?? '').trim()
    const fee = Number(raw)
    if (raw === '' || !Number.isInteger(fee) || fee < 0) {
      setFeeError(`"${courseName}" কোর্সের ফি পূর্ণ টাকায় লিখুন (০ বা তার বেশি)।`)
      return
    }
    setFeeSaving((prev) => ({ ...prev, [courseId]: true }))
    setFeeError(null)
    setFeeMessage(null)
    try {
      const res = await fetch(`${apiUrl}/courses/${courseId}`, {
        method: 'PATCH',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ fee }),
      })
      if (!res.ok) {
        const data = (await res.json().catch(() => null)) as ApiError | null
        setFeeError(apiErrorMessage(data))
        return
      }
      const updated = (await res.json()) as Course
      setPrograms((prev) =>
        prev.map((p) => ({
          ...p,
          courses: p.courses.map((c) => (c.id === courseId ? updated : c)),
        })),
      )
      setFeeMessage(`"${updated.name}" কোর্সের ফি এখন ${updated.fee} টাকা।`)
    } catch {
      setFeeError('সার্ভারের সাথে যোগাযোগ করা যাচ্ছে না।')
    } finally {
      setFeeSaving((prev) => ({ ...prev, [courseId]: false }))
    }
  }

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

      <section className="setup" aria-label="প্রোগ্রাম সেটআপ">
        <h2>সেটআপ — প্রোগ্রাম ও কোর্স</h2>

        <form
          className="program-form"
          onSubmit={(e) => {
            e.preventDefault()
            void createProgram()
          }}
        >
          <label htmlFor="program-name">প্রোগ্রামের নাম</label>
          <input
            id="program-name"
            type="text"
            value={programName}
            maxLength={100}
            placeholder="যেমন: Web Development — Spring 2027"
            onChange={(e) => setProgramName(e.target.value)}
            disabled={savingProgram}
          />
          <h3>কোর্স</h3>
          {courseRows.map((row, i) => (
            <div className="course-row" key={i}>
              <input
                type="text"
                value={row.name}
                maxLength={100}
                placeholder="কোর্সের নাম"
                aria-label={`কোর্স ${i + 1}-এর নাম`}
                onChange={(e) =>
                  setCourseRows((prev) =>
                    prev.map((r, j) => (j === i ? { ...r, name: e.target.value } : r)),
                  )
                }
                disabled={savingProgram}
              />
              <input
                type="number"
                value={row.fee}
                min={0}
                step={1}
                placeholder="ফি (টাকা)"
                aria-label={`কোর্স ${i + 1}-এর ফি`}
                onChange={(e) =>
                  setCourseRows((prev) =>
                    prev.map((r, j) => (j === i ? { ...r, fee: e.target.value } : r)),
                  )
                }
                disabled={savingProgram}
              />
              {courseRows.length > 1 && (
                <button
                  type="button"
                  className="remove-button"
                  onClick={() =>
                    setCourseRows((prev) => prev.filter((_, j) => j !== i))
                  }
                  disabled={savingProgram}
                >
                  বাদ দিন
                </button>
              )}
            </div>
          ))}
          <button
            type="button"
            className="secondary-button"
            onClick={() => setCourseRows((prev) => [...prev, { name: '', fee: '' }])}
            disabled={savingProgram}
          >
            আরেকটা কোর্স যোগ করুন
          </button>
          <button type="submit" disabled={savingProgram || programName.trim() === ''}>
            {savingProgram ? 'তৈরি হচ্ছে…' : 'প্রোগ্রাম তৈরি করুন'}
          </button>
        </form>
        {programFormError && <p className="error" role="alert">{programFormError}</p>}
        {programSavedMessage && <p className="success" role="status">{programSavedMessage}</p>}

        <h3>সব প্রোগ্রাম</h3>
        {programsLoading && <p>তালিকা আনা হচ্ছে…</p>}
        {programsError && (
          <p className="error" role="alert">
            {programsError}{' '}
            <button type="button" onClick={() => void loadPrograms()}>
              আবার চেষ্টা করুন
            </button>
          </p>
        )}
        {!programsLoading && !programsError && programs.length === 0 && (
          <p className="note">এখনো কোনো প্রোগ্রাম তৈরি হয়নি।</p>
        )}
        {!programsLoading &&
          !programsError &&
          programs.map((p) => (
            <div className="program-card" key={p.id}>
              <h4>{p.name}</h4>
              <ul className="course-list">
                {p.courses.map((c) => (
                  <li key={c.id}>
                    <span>{c.name}</span>
                    <span className="course-fee">
                      <input
                        type="number"
                        value={feeDrafts[c.id] ?? String(c.fee)}
                        min={0}
                        step={1}
                        aria-label={`${c.name} কোর্সের ফি`}
                        onChange={(e) =>
                          setFeeDrafts((prev) => ({ ...prev, [c.id]: e.target.value }))
                        }
                        disabled={feeSaving[c.id] === true}
                      />{' '}
                      টাকা
                    </span>
                    <button
                      type="button"
                      disabled={
                        feeSaving[c.id] === true ||
                        (feeDrafts[c.id] ?? String(c.fee)) === String(c.fee)
                      }
                      onClick={() => void changeCourseFee(c.id, c.name)}
                    >
                      {feeSaving[c.id] === true ? 'বদলানো হচ্ছে…' : 'ফি বদলান'}
                    </button>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        {feeError && <p className="error" role="alert">{feeError}</p>}
        {feeMessage && <p className="success" role="status">{feeMessage}</p>}
        <p className="note">
          ফি বদলালে শুধু নতুন ভর্তির ফি বদলাবে — আগে ভর্তি হওয়া
          স্টুডেন্টদের ফি, ডিসকাউন্ট বা বাকি বদলাবে না।
        </p>
      </section>

      <p className="note">
        Milestone 3 — program &amp; course management. More screens arrive
        in the next milestones.
      </p>
    </main>
  )
}

export default App
