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

type EnrolledCourse = {
  courseId: string
  courseName: string
  fee: number
  discount: number
  payable: number
}

type EnrollmentResult = {
  id: string
  name: string
  mobile: string
  branchId: string
  programId: string
  discountPercent: number
  totalFee: number
  totalDiscount: number
  totalPayable: number
  totalPaid: number
  due: number
  courses: EnrolledCourse[]
  createdAtUtc: string
}

type StudentListItem = {
  id: string
  name: string
  mobile: string
  branchId: string
  branchName: string
  programId: string
  programName: string
  discountPercent: number
  totalFee: number
  totalDiscount: number
  totalPayable: number
  totalPaid: number
  due: number
  createdAtUtc: string
}

// One payment inside a student details response (M6 shape, filled
// in by M7): receipt number, amount, when the cashier took it.
type StudentPayment = {
  id: string
  receiptNumber: string
  amount: number
  receivedAtUtc: string
}

// One reversal inside a student details response (M6 shape, filled
// in by M8): which payment was reversed, how much, why, when.
type StudentReversal = {
  id: string
  paymentId: string
  receiptNumber: string
  amount: number
  reason: string
  reversedAtUtc: string
}

// Full student account (GET /students/{id}, M6): the enrolment
// snapshot with course-wise fee/discount/payable, totals, total
// paid and due, and every payment and reversal (payments filled in
// by M7, reversals empty until M8).
type StudentDetails = {
  id: string
  name: string
  mobile: string
  branchId: string
  branchName: string
  programId: string
  programName: string
  discountPercent: number
  totalFee: number
  totalDiscount: number
  totalPayable: number
  totalPaid: number
  due: number
  courses: EnrolledCourse[]
  payments: StudentPayment[]
  reversals: StudentReversal[]
  createdAtUtc: string
}

type ApiError = {
  error?: string
  errors?: Record<string, string[]>
  // The 422 overpayment body also carries the numbers, so the UI
  // can name the remaining due in Bangla without parsing text.
  amount?: number
  due?: number
}

// Response body for a payment (POST /students/{id}/payments, M7):
// the receipt number and the student's totals after this payment.
type PaymentResult = {
  id: string
  studentId: string
  branchId: string
  branchName: string
  receiptNumber: string
  amount: number
  receivedAtUtc: string
  totalPaid: number
  due: number
  createdAtUtc: string
}

// Response body for a reversal (POST /payments/{id}/reversal,
// M8): the reversed payment's receipt number and the student's
// totals after the reversal — the due goes back up.
type ReversalResult = {
  id: string
  paymentId: string
  studentId: string
  branchId: string
  branchName: string
  receiptNumber: string
  amount: number
  reason: string
  reversedAtUtc: string
  totalPaid: number
  due: number
  createdAtUtc: string
}

// Daily collection report (GET /branches/{id}/collections?date=,
// M9): one branch, one Asia/Dhaka day — payments counted on
// their receivedAt day, reversals on their reversal day.
type CollectionPaymentItem = {
  id: string
  studentId: string
  studentName: string
  receiptNumber: string
  amount: number
  receivedAtUtc: string
}

type CollectionReversalItem = {
  id: string
  paymentId: string
  studentId: string
  studentName: string
  receiptNumber: string
  amount: number
  reason: string
  reversedAtUtc: string
}

type CollectionReport = {
  branchId: string
  branchName: string
  date: string
  totalCollected: number
  totalReversed: number
  netCollected: number
  payments: CollectionPaymentItem[]
  reversals: CollectionReversalItem[]
}

// Branch due report (GET /branches/{id}/due, M10 — bonus,
// brief §1.6): the students enrolled at one branch, grouped by
// program — per program the number of enrolled students, total
// payable, total paid and total due, plus the branch's totals.
type DueReportProgramItem = {
  programId: string
  programName: string
  studentCount: number
  totalPayable: number
  totalPaid: number
  totalDue: number
}

type DueReport = {
  branchId: string
  branchName: string
  studentCount: number
  totalPayable: number
  totalPaid: number
  totalDue: number
  programs: DueReportProgramItem[]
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

  // The cashier's working branch, picked once from the dropdown at
  // the top of the page (brief §1.3). Enrolment — and later payments
  // — happen at this branch.
  const [selectedBranchId, setSelectedBranchId] = useState('')

  const [enrollName, setEnrollName] = useState('')
  const [enrollMobile, setEnrollMobile] = useState('')
  const [enrollProgramId, setEnrollProgramId] = useState('')
  const [enrollCourseIds, setEnrollCourseIds] = useState<string[]>([])
  const [enrollDiscount, setEnrollDiscount] = useState('')
  const [enrolling, setEnrolling] = useState(false)
  const [enrollError, setEnrollError] = useState<string | null>(null)
  const [enrollment, setEnrollment] = useState<EnrollmentResult | null>(null)

  // Student list (M5): name or mobile search, debounced so typing
  // does not fire a request per keystroke.
  const [students, setStudents] = useState<StudentListItem[]>([])
  const [studentsLoading, setStudentsLoading] = useState(true)
  const [studentsError, setStudentsError] = useState<string | null>(null)
  const [searchText, setSearchText] = useState('')

  // Student details (M6): loaded when a row's "হিসাব দেখুন" button
  // is clicked. Payments are filled in by M7, reversals by M8.
  const [detailsId, setDetailsId] = useState<string | null>(null)
  const [details, setDetails] = useState<StudentDetails | null>(null)
  const [detailsLoading, setDetailsLoading] = useState(false)
  const [detailsError, setDetailsError] = useState<string | null>(null)

  // Reverse a payment (M8): reason + confirm step per payment row.
  // The button stays disabled while the request is in flight, so
  // double-clicking "ফেরত দিন" cannot create two reversals; the
  // server also allows only one reversal per payment (409).
  const [reversingPaymentId, setReversingPaymentId] = useState<string | null>(null)
  const [reversalReason, setReversalReason] = useState('')
  const [reversing, setReversing] = useState(false)
  const [reversalError, setReversalError] = useState<string | null>(null)
  const [reversalSuccess, setReversalSuccess] = useState<string | null>(null)

  // Take payment (M7): amount + optional receivedAt, taken at the
  // cashier's selected branch. The button stays disabled while the
  // request is in flight, so double-clicking "টাকা নাও" cannot
  // create two payments; the server also serializes per student.
  const [paymentAmount, setPaymentAmount] = useState('')
  const [paymentReceivedAt, setPaymentReceivedAt] = useState('')
  const [paying, setPaying] = useState(false)
  const [paymentError, setPaymentError] = useState<string | null>(null)
  const [paymentSuccess, setPaymentSuccess] = useState<string | null>(null)

  // Daily collection report (M9): branch + date picker, totals and
  // breakdown. The date defaults to today in Asia/Dhaka — the
  // report's "day" — whatever timezone the cashier's computer is
  // in. The branch defaults to the cashier's branch picked at the
  // top of the page, but any branch can be picked here.
  const [reportBranchId, setReportBranchId] = useState('')
  const [reportDate, setReportDate] = useState(() =>
    new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Dhaka' }).format(new Date()),
  )
  const [report, setReport] = useState<CollectionReport | null>(null)
  const [reportLoading, setReportLoading] = useState(false)
  const [reportError, setReportError] = useState<string | null>(null)

  // Branch due report (M10 — bonus): the branch's enrolled
  // students grouped by program. The branch defaults to the
  // cashier's branch picked at the top of the page, but any
  // branch can be picked here.
  const [dueBranchId, setDueBranchId] = useState('')
  const [dueReport, setDueReport] = useState<DueReport | null>(null)
  const [dueLoading, setDueLoading] = useState(false)
  const [dueError, setDueError] = useState<string | null>(null)

  const loadDetails = useCallback(
    async (studentId: string) => {
      if (!apiUrl) {
        setDetailsError('Backend-এর ঠিকানা (VITE_API_URL) দেওয়া হয়নি।')
        return
      }
      setDetailsId(studentId)
      setDetails(null)
      setDetailsLoading(true)
      setDetailsError(null)
      setPaymentAmount('')
      setPaymentReceivedAt('')
      setPaymentError(null)
      setPaymentSuccess(null)
      setReversingPaymentId(null)
      setReversalReason('')
      setReversalError(null)
      setReversalSuccess(null)
      try {
        const res = await fetch(`${apiUrl}/students/${studentId}`)
        if (!res.ok) throw new Error(`HTTP ${res.status}`)
        const data = (await res.json()) as StudentDetails
        setDetails(data)
      } catch {
        setDetailsError('স্টুডেন্টের হিসাব আনতে পারিনি। সার্ভার চলছে কি না দেখুন।')
      } finally {
        setDetailsLoading(false)
      }
    },
    [apiUrl],
  )

  async function takePayment() {
    if (!apiUrl || paying || !details) return
    setPaymentError(null)
    setPaymentSuccess(null)
    if (!selectedBranchId) {
      setPaymentError('আগে উপরে থেকে ব্রাঞ্চ বাছুন।')
      return
    }
    const rawAmount = paymentAmount.trim()
    if (!/^\d+$/.test(rawAmount)) {
      setPaymentError('টাকার অংক ঠিক করে লিখুন (শুধু সংখ্যা, শূন্যের বেশি)।')
      return
    }
    const amount = Number(rawAmount)
    if (!Number.isSafeInteger(amount) || amount <= 0) {
      setPaymentError('টাকার অংক শূন্যের বেশি হতে হবে।')
      return
    }
    if (amount > details.due) {
      setPaymentError(`এই টাকা বাকির চেয়ে বেশি — বাকি আছে ${details.due} টাকা।`)
      return
    }
    let receivedAt: string | null = null
    if (paymentReceivedAt !== '') {
      const parsed = new Date(paymentReceivedAt)
      if (Number.isNaN(parsed.getTime())) {
        setPaymentError('সময় ঠিক করে দিন।')
        return
      }
      // 60 seconds of clock-skew tolerance, matching the server:
      // a payment "now" must not be rejected because the cashier's
      // clock is seconds ahead of the server's.
      if (parsed.getTime() > Date.now() + 60_000) {
        setPaymentError('পেমেন্টের সময় ভবিষ্যতে হতে পারবে না।')
        return
      }
      receivedAt = parsed.toISOString()
    }
    setPaying(true)
    try {
      const res = await fetch(`${apiUrl}/students/${details.id}/payments`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          amount,
          receivedAt,
          branchId: selectedBranchId,
        }),
      })
      if (!res.ok) {
        const data = (await res.json().catch(() => null)) as ApiError | null
        if (res.status === 422) {
          const due = typeof data?.due === 'number' ? data.due : details.due
          setPaymentError(`এই টাকা বাকির চেয়ে বেশি — বাকি আছে ${due} টাকা।`)
        } else if (res.status === 409) {
          setPaymentError('এই স্টুডেন্টের আরেকটি পেমেন্ট চলছে। একটু পরে আবার চেষ্টা করুন।')
        } else if (data?.errors?.amount) {
          setPaymentError('টাকার অংক ঠিক করে লিখুন (শূন্যের বেশি হতে হবে)।')
        } else if (data?.errors?.receivedAt) {
          setPaymentError('পেমেন্টের সময় ভবিষ্যতে হতে পারবে না।')
        } else if (data?.errors?.branchId) {
          setPaymentError('শাখা বেছে নিন।')
        } else {
          setPaymentError(apiErrorMessage(data))
        }
        return
      }
      const paid = (await res.json()) as PaymentResult
      // Update the open account in place: the new payment joins the
      // list (kept in received-time order, like the server's) and
      // the totals move, without another round trip.
      setDetails({
        ...details,
        totalPaid: paid.totalPaid,
        due: paid.due,
        payments: [
          ...details.payments,
          {
            id: paid.id,
            receiptNumber: paid.receiptNumber,
            amount: paid.amount,
            receivedAtUtc: paid.receivedAtUtc,
          },
        ].sort(
          (a, b) =>
            a.receivedAtUtc.localeCompare(b.receivedAtUtc) ||
            a.receiptNumber.localeCompare(b.receiptNumber),
        ),
      })
      setPaymentAmount('')
      setPaymentReceivedAt('')
      setPaymentSuccess(`টাকা নেওয়া হয়েছে — রসিদ নম্বর ${paid.receiptNumber}। বাকি ${paid.due} টাকা।`)
      // The student list below shows totals too.
      await loadStudents(searchText)
    } catch {
      setPaymentError('সার্ভারের সাথে যোগাযোগ করা যাচ্ছে না।')
    } finally {
      setPaying(false)
    }
  }

  async function loadReport() {
    if (!apiUrl) {
      setReportError('Backend-এর ঠিকানা (VITE_API_URL) দেওয়া হয়নি।')
      return
    }
    const branchId = reportBranchId || selectedBranchId
    if (!branchId) {
      setReportError('আগে ব্রাঞ্চ বাছুন।')
      return
    }
    if (!/^\d{4}-\d{2}-\d{2}$/.test(reportDate)) {
      setReportError('তারিখ ঠিক করে দিন।')
      return
    }
    setReportLoading(true)
    setReportError(null)
    try {
      const res = await fetch(`${apiUrl}/branches/${branchId}/collections?date=${reportDate}`)
      if (res.status === 404) {
        setReportError('এই শাখা পাওয়া যায়নি।')
        return
      }
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      setReport((await res.json()) as CollectionReport)
    } catch {
      setReportError('দিনের হিসাব আনতে পারিনি। সার্ভার চলছে কি না দেখুন।')
    } finally {
      setReportLoading(false)
    }
  }

  async function loadDueReport() {
    if (!apiUrl) {
      setDueError('Backend-এর ঠিকানা (VITE_API_URL) দেওয়া হয়নি।')
      return
    }
    const branchId = dueBranchId || selectedBranchId
    if (!branchId) {
      setDueError('আগে ব্রাঞ্চ বাছুন।')
      return
    }
    setDueLoading(true)
    setDueError(null)
    try {
      const res = await fetch(`${apiUrl}/branches/${branchId}/due`)
      if (res.status === 404) {
        setDueError('এই শাখা পাওয়া যায়নি।')
        return
      }
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      setDueReport((await res.json()) as DueReport)
    } catch {
      setDueError('বাকির হিসাব আনতে পারিনি। সার্ভার চলছে কি না দেখুন।')
    } finally {
      setDueLoading(false)
    }
  }

  async function reversePayment(paymentId: string) {
    if (!apiUrl || reversing || !details) return
    const reason = reversalReason.trim()
    if (!reason) {
      setReversalError('ফেরতের কারণ লিখুন।')
      return
    }
    setReversing(true)
    setReversalError(null)
    setReversalSuccess(null)
    try {
      const res = await fetch(`${apiUrl}/payments/${paymentId}/reversal`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ reason }),
      })
      if (!res.ok) {
        const data = (await res.json().catch(() => null)) as ApiError | null
        if (res.status === 409) {
          setReversalError('এই পেমেন্ট ইতিমধ্যে ফেরত দেওয়া হয়েছে।')
        } else if (data?.errors?.reason) {
          setReversalError('ফেরতের কারণ লিখুন।')
        } else {
          setReversalError(apiErrorMessage(data))
        }
        return
      }
      const reversed = (await res.json()) as ReversalResult
      // Update the open account in place: the reversal joins the
      // list (kept in reversal-time order, like the server's) and
      // the totals move, without another round trip.
      setDetails({
        ...details,
        totalPaid: reversed.totalPaid,
        due: reversed.due,
        reversals: [
          ...details.reversals,
          {
            id: reversed.id,
            paymentId: reversed.paymentId,
            receiptNumber: reversed.receiptNumber,
            amount: reversed.amount,
            reason: reversed.reason,
            reversedAtUtc: reversed.reversedAtUtc,
          },
        ].sort(
          (a, b) =>
            a.reversedAtUtc.localeCompare(b.reversedAtUtc) ||
            a.receiptNumber.localeCompare(b.receiptNumber),
        ),
      })
      setReversingPaymentId(null)
      setReversalReason('')
      setReversalSuccess(
        `পেমেন্ট ফেরত দেওয়া হয়েছে — রসিদ নম্বর ${reversed.receiptNumber}। বাকি ${reversed.due} টাকা।`,
      )
      // The student list below shows totals too.
      await loadStudents(searchText)
    } catch {
      setReversalError('সার্ভারের সাথে যোগাযোগ করা যাচ্ছে না।')
    } finally {
      setReversing(false)
    }
  }

  const loadStudents = useCallback(
    async (search: string) => {
      if (!apiUrl) {
        setStudentsError('Backend-এর ঠিকানা (VITE_API_URL) দেওয়া হয়নি।')
        setStudentsLoading(false)
        return
      }
      setStudentsLoading(true)
      setStudentsError(null)
      try {
        const url =
          search.trim() === ''
            ? `${apiUrl}/students`
            : `${apiUrl}/students?search=${encodeURIComponent(search.trim())}`
        const res = await fetch(url)
        if (!res.ok) throw new Error(`HTTP ${res.status}`)
        const data = (await res.json()) as StudentListItem[]
        setStudents(data)
      } catch {
        setStudentsError('স্টুডেন্টের তালিকা আনতে পারিনি। সার্ভার চলছে কি না দেখুন।')
      } finally {
        setStudentsLoading(false)
      }
    },
    [apiUrl],
  )

  useEffect(() => {
    const timer = setTimeout(() => {
      void loadStudents(searchText)
    }, 300)
    return () => clearTimeout(timer)
  }, [searchText, loadStudents])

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

  async function enrollStudent() {
    if (!apiUrl || enrolling) return
    const trimmedName = enrollName.trim()
    const trimmedMobile = enrollMobile.trim()
    if (!selectedBranchId) {
      setEnrollError('আগে উপরে থেকে ব্রাঞ্চ বাছুন।')
      return
    }
    if (!trimmedName) {
      setEnrollError('স্টুডেন্টের নাম লিখুন।')
      return
    }
    if (!trimmedMobile) {
      setEnrollError('মোবাইল নম্বর লিখুন।')
      return
    }
    if (!enrollProgramId) {
      setEnrollError('প্রোগ্রাম বাছুন।')
      return
    }
    if (enrollCourseIds.length === 0) {
      setEnrollError('অন্তত একটা কোর্স বাছুন।')
      return
    }
    let discountPercent: number | null = null
    const rawDiscount = enrollDiscount.trim()
    if (rawDiscount !== '') {
      if (!/^\d+(\.\d{1,2})?$/.test(rawDiscount)) {
        setEnrollError('ডিসকাউন্ট ০ থেকে ১০০-এর মধ্যে লিখুন, দশমিকের পর সর্বোচ্চ ২ ঘর।')
        return
      }
      discountPercent = Number(rawDiscount)
      if (!Number.isFinite(discountPercent) || discountPercent < 0 || discountPercent > 100) {
        setEnrollError('ডিসকাউন্ট ০ থেকে ১০০-এর মধ্যে লিখুন।')
        return
      }
    }
    setEnrolling(true)
    setEnrollError(null)
    setEnrollment(null)
    try {
      const res = await fetch(`${apiUrl}/students`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          name: trimmedName,
          mobile: trimmedMobile,
          branchId: selectedBranchId,
          programId: enrollProgramId,
          courseIds: enrollCourseIds,
          discountPercent,
        }),
      })
      if (!res.ok) {
        const data = (await res.json().catch(() => null)) as ApiError | null
        setEnrollError(apiErrorMessage(data))
        return
      }
      const created = (await res.json()) as EnrollmentResult
      setEnrollment(created)
      setEnrollName('')
      setEnrollMobile('')
      setEnrollCourseIds([])
      setEnrollDiscount('')
      // The new enrolment belongs in the list below, whatever the
      // current search is.
      await loadStudents(searchText)
    } catch {
      setEnrollError('সার্ভারের সাথে যোগাযোগ করা যাচ্ছে না।')
    } finally {
      setEnrolling(false)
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

      <header className="topbar" aria-label="ব্রাঞ্চ বাছুন">
        <label htmlFor="working-branch">আপনার ব্রাঞ্চ</label>
        <select
          id="working-branch"
          value={selectedBranchId}
          onChange={(e) => setSelectedBranchId(e.target.value)}
          disabled={loading || branches.length === 0}
        >
          <option value="">— ব্রাঞ্চ বাছুন —</option>
          {branches.map((b) => (
            <option key={b.id} value={b.id}>
              {b.name}
            </option>
          ))}
        </select>
        {branches.length === 0 && !loading && (
          <span className="note">আগে নিচে থেকে একটা ব্রাঞ্চ তৈরি করুন।</span>
        )}
      </header>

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

      <section className="setup" aria-label="ভর্তি">
        <h2>ভর্তি</h2>
        <p className="note">
          ভর্তি হবে উপরে বাছা ব্রাঞ্চে
          {selectedBranchId
            ? ` — ${branches.find((b) => b.id === selectedBranchId)?.name ?? ''}`
            : ' — আগে ব্রাঞ্চ বাছুন'}।
        </p>

        <form
          className="enroll-form"
          onSubmit={(e) => {
            e.preventDefault()
            void enrollStudent()
          }}
        >
          <label htmlFor="enroll-name">স্টুডেন্টের নাম</label>
          <input
            id="enroll-name"
            type="text"
            value={enrollName}
            maxLength={100}
            placeholder="যেমন: রহিম উদ্দিন"
            onChange={(e) => setEnrollName(e.target.value)}
            disabled={enrolling}
          />

          <label htmlFor="enroll-mobile">মোবাইল নম্বর</label>
          <input
            id="enroll-mobile"
            type="tel"
            value={enrollMobile}
            maxLength={20}
            placeholder="যেমন: 01712345678"
            onChange={(e) => setEnrollMobile(e.target.value)}
            disabled={enrolling}
          />

          <label htmlFor="enroll-program">প্রোগ্রাম</label>
          <select
            id="enroll-program"
            value={enrollProgramId}
            onChange={(e) => {
              setEnrollProgramId(e.target.value)
              setEnrollCourseIds([])
              setEnrollment(null)
            }}
            disabled={enrolling || programsLoading || programs.length === 0}
          >
            <option value="">— প্রোগ্রাম বাছুন —</option>
            {programs.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name}
              </option>
            ))}
          </select>
          {programs.length === 0 && !programsLoading && (
            <p className="note">আগে সেটআপ থেকে একটা প্রোগ্রাম তৈরি করুন।</p>
          )}

          {enrollProgramId && (
            <>
              <h3>কোর্স বাছুন</h3>
              <ul className="course-list">
                {programs
                  .find((p) => p.id === enrollProgramId)
                  ?.courses.map((c) => (
                    <li key={c.id}>
                      <label>
                        <input
                          type="checkbox"
                          checked={enrollCourseIds.includes(c.id)}
                          onChange={(e) =>
                            setEnrollCourseIds((prev) =>
                              e.target.checked
                                ? [...prev, c.id]
                                : prev.filter((id) => id !== c.id),
                            )
                          }
                          disabled={enrolling}
                        />{' '}
                        {c.name} — {c.fee} টাকা
                      </label>
                    </li>
                  ))}
              </ul>
            </>
          )}

          <label htmlFor="enroll-discount">ডিসকাউন্ট % (ঐচ্ছিক)</label>
          <input
            id="enroll-discount"
            type="text"
            inputMode="decimal"
            value={enrollDiscount}
            placeholder="যেমন: 15 বা 12.5 (খালি রাখলে ডিসকাউন্ট নেই)"
            onChange={(e) => setEnrollDiscount(e.target.value)}
            disabled={enrolling}
          />

          <button
            type="submit"
            disabled={
              enrolling ||
              !selectedBranchId ||
              enrollName.trim() === '' ||
              enrollMobile.trim() === '' ||
              !enrollProgramId ||
              enrollCourseIds.length === 0
            }
          >
            {enrolling ? 'ভর্তি হচ্ছে…' : 'ভর্তি করুন'}
          </button>
        </form>
        {enrollError && <p className="error" role="alert">{enrollError}</p>}

        {enrollment && (
          <div className="enrollment-result" role="status">
            <h3>ভর্তি হয়েছে — {enrollment.name}</h3>
            <p>
              মোবাইল: {enrollment.mobile} · ডিসকাউন্ট: {enrollment.discountPercent}%
            </p>
            <table className="fee-table">
              <thead>
                <tr>
                  <th>কোর্স</th>
                  <th>ফি</th>
                  <th>ডিসকাউন্ট</th>
                  <th>দিতে হবে</th>
                </tr>
              </thead>
              <tbody>
                {enrollment.courses.map((c) => (
                  <tr key={c.courseId}>
                    <td>{c.courseName}</td>
                    <td>{c.fee} টাকা</td>
                    <td>{c.discount} টাকা</td>
                    <td>{c.payable} টাকা</td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <td>মোট</td>
                  <td>{enrollment.totalFee} টাকা</td>
                  <td>{enrollment.totalDiscount} টাকা</td>
                  <td>{enrollment.totalPayable} টাকা</td>
                </tr>
              </tfoot>
            </table>
            <p>
              মোট বাকি: <strong>{enrollment.due} টাকা</strong> (এখনো কিছু জমা হয়নি)।
            </p>
          </div>
        )}
      </section>

      <section className="setup" aria-label="স্টুডেন্ট তালিকা">
        <h2>স্টুডেন্ট তালিকা</h2>

        <div className="search-row">
          <label htmlFor="student-search">নাম বা মোবাইল দিয়ে খুঁজুন</label>
          <input
            id="student-search"
            type="search"
            value={searchText}
            placeholder="যেমন: রহিম বা 0171…"
            onChange={(e) => setSearchText(e.target.value)}
          />
          {searchText !== '' && (
            <button type="button" className="secondary-button" onClick={() => setSearchText('')}>
              খোঁজা মুছুন
            </button>
          )}
        </div>

        {studentsLoading && <p>তালিকা আনা হচ্ছে…</p>}
        {studentsError && (
          <p className="error" role="alert">
            {studentsError}{' '}
            <button type="button" onClick={() => void loadStudents(searchText)}>
              আবার চেষ্টা করুন
            </button>
          </p>
        )}
        {!studentsLoading && !studentsError && students.length === 0 && searchText.trim() === '' && (
          <p className="note">এখনো কেউ ভর্তি হয়নি।</p>
        )}
        {!studentsLoading && !studentsError && students.length === 0 && searchText.trim() !== '' && (
          <p className="note">“{searchText.trim()}” দিয়ে কাউকে পাওয়া যায়নি।</p>
        )}
        {!studentsLoading && !studentsError && students.length > 0 && (
          <table className="fee-table">
            <thead>
              <tr>
                <th>নাম</th>
                <th>মোবাইল</th>
                <th>প্রোগ্রাম</th>
                <th>ব্রাঞ্চ</th>
                <th>মোট দিতে হবে</th>
                <th>মোট জমা</th>
                <th>বাকি</th>
                <th>হিসাব</th>
              </tr>
            </thead>
            <tbody>
              {students.map((s) => (
                <tr key={s.id}>
                  <td>{s.name}</td>
                  <td>{s.mobile}</td>
                  <td>{s.programName}</td>
                  <td>{s.branchName}</td>
                  <td>{s.totalPayable} টাকা</td>
                  <td>{s.totalPaid} টাকা</td>
                  <td>{s.due} টাকা</td>
                  <td>
                    <button
                      type="button"
                      className="secondary-button"
                      onClick={() => void loadDetails(s.id)}
                      disabled={detailsLoading && detailsId === s.id}
                    >
                      {detailsLoading && detailsId === s.id ? 'আনা হচ্ছে…' : 'হিসাব দেখুন'}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      {(detailsId !== null || detailsLoading || detailsError !== null) && (
        <section className="setup" aria-label="স্টুডেন্টের হিসাব">
          <h2>স্টুডেন্টের হিসাব</h2>

          {detailsLoading && <p>হিসাব আনা হচ্ছে…</p>}
          {detailsError && (
            <p className="error" role="alert">
              {detailsError}{' '}
              <button
                type="button"
                onClick={() => detailsId !== null && void loadDetails(detailsId)}
              >
                আবার চেষ্টা করুন
              </button>
            </p>
          )}
          {details && (
            <>
              <p>
                <strong>{details.name}</strong> · মোবাইল: {details.mobile} ·{' '}
                {details.programName} · {details.branchName} · ডিসকাউন্ট:{' '}
                {details.discountPercent}%
              </p>
              <table className="fee-table">
                <thead>
                  <tr>
                    <th>কোর্স</th>
                    <th>ফি</th>
                    <th>ডিসকাউন্ট</th>
                    <th>দিতে হবে</th>
                  </tr>
                </thead>
                <tbody>
                  {details.courses.map((c) => (
                    <tr key={c.courseId}>
                      <td>{c.courseName}</td>
                      <td>{c.fee} টাকা</td>
                      <td>{c.discount} টাকা</td>
                      <td>{c.payable} টাকা</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <td>মোট</td>
                    <td>{details.totalFee} টাকা</td>
                    <td>{details.totalDiscount} টাকা</td>
                    <td>{details.totalPayable} টাকা</td>
                  </tr>
                </tfoot>
              </table>
              <p>
                মোট জমা: <strong>{details.totalPaid} টাকা</strong> · মোট বাকি:{' '}
                <strong>{details.due} টাকা</strong>
              </p>

              <h3>টাকা নাও</h3>
              {details.due === 0 ? (
                <p className="note">এই স্টুডেন্টের আর কোনো বাকি নেই — পুরো টাকা জমা হয়েছে।</p>
              ) : (
                <form
                  onSubmit={(e) => {
                    e.preventDefault()
                    void takePayment()
                  }}
                >
                  <label>
                    টাকা (বাকি {details.due} টাকা)
                    <input
                      type="number"
                      inputMode="numeric"
                      min={1}
                      max={details.due}
                      value={paymentAmount}
                      onChange={(e) => setPaymentAmount(e.target.value)}
                      placeholder="যেমন ৫০০০"
                      disabled={paying}
                    />
                  </label>
                  <label>
                    নেওয়ার সময় (খালি রাখলে এখন)
                    <input
                      type="datetime-local"
                      value={paymentReceivedAt}
                      onChange={(e) => setPaymentReceivedAt(e.target.value)}
                      disabled={paying}
                    />
                  </label>
                  <p className="note">
                    {selectedBranchId
                      ? `টাকা নেওয়া হবে এই শাখায়: ${branches.find((b) => b.id === selectedBranchId)?.name ?? ''}`
                      : 'আগে উপরে থেকে ব্রাঞ্চ বাছুন।'}
                  </p>
                  <button type="submit" disabled={paying || !selectedBranchId}>
                    {paying ? 'নেওয়া হচ্ছে…' : 'টাকা নাও'}
                  </button>
                  {paymentError && (
                    <p className="error" role="alert">
                      {paymentError}
                    </p>
                  )}
                  {paymentSuccess && (
                    <p className="success" role="status">
                      {paymentSuccess}
                    </p>
                  )}
                </form>
              )}

              <h3>পেমেন্ট</h3>
              {details.payments.length === 0 ? (
                <p className="note">এখনো কোনো পেমেন্ট হয়নি।</p>
              ) : (
                <table className="fee-table">
                  <thead>
                    <tr>
                      <th>রসিদ নম্বর</th>
                      <th>টাকা</th>
                      <th>নেওয়ার সময়</th>
                      <th>ফেরত</th>
                    </tr>
                  </thead>
                  <tbody>
                    {details.payments.map((p) => (
                      <tr key={p.id}>
                        <td>{p.receiptNumber}</td>
                        <td>{p.amount} টাকা</td>
                        <td>{new Date(p.receivedAtUtc).toLocaleString('bn-BD', { timeZone: 'Asia/Dhaka' })}</td>
                        <td>
                          {details.reversals.some((r) => r.paymentId === p.id) ? (
                            <span className="note">ফেরত দেওয়া হয়েছে</span>
                          ) : (
                            <button
                              type="button"
                              className="secondary-button"
                              onClick={() => {
                                setReversingPaymentId(p.id)
                                setReversalReason('')
                                setReversalError(null)
                                setReversalSuccess(null)
                              }}
                              disabled={reversing}
                            >
                              ফেরত দিন
                            </button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}

              {reversingPaymentId !== null && (
                <form
                  onSubmit={(e) => {
                    e.preventDefault()
                    void reversePayment(reversingPaymentId)
                  }}
                >
                  <label>
                    ফেরতের কারণ
                    <input
                      type="text"
                      value={reversalReason}
                      maxLength={500}
                      placeholder="যেমন: ভুল স্টুডেন্টের টাকা নেওয়া হয়েছে"
                      onChange={(e) => setReversalReason(e.target.value)}
                      disabled={reversing}
                    />
                  </label>
                  <button type="submit" disabled={reversing || reversalReason.trim() === ''}>
                    {reversing ? 'ফেরত দেওয়া হচ্ছে…' : 'ফেরত নিশ্চিত করুন'}
                  </button>
                  <button
                    type="button"
                    className="secondary-button"
                    onClick={() => {
                      setReversingPaymentId(null)
                      setReversalReason('')
                      setReversalError(null)
                    }}
                    disabled={reversing}
                  >
                    বাতিল
                  </button>
                  {reversalError && (
                    <p className="error" role="alert">
                      {reversalError}
                    </p>
                  )}
                </form>
              )}
              {reversalSuccess && (
                <p className="success" role="status">
                  {reversalSuccess}
                </p>
              )}

              <h3>ফেরত দেওয়া পেমেন্ট</h3>
              {details.reversals.length === 0 ? (
                <p className="note">এখনো কোনো পেমেন্ট reverse হয়নি।</p>
              ) : (
                <table className="fee-table">
                  <thead>
                    <tr>
                      <th>রসিদ নম্বর</th>
                      <th>টাকা</th>
                      <th>কারণ</th>
                      <th>সময়</th>
                    </tr>
                  </thead>
                  <tbody>
                    {details.reversals.map((r) => (
                      <tr key={r.id}>
                        <td>{r.receiptNumber}</td>
                        <td>{r.amount} টাকা</td>
                        <td>{r.reason}</td>
                        <td>{new Date(r.reversedAtUtc).toLocaleString('bn-BD', { timeZone: 'Asia/Dhaka' })}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}

              <button
                type="button"
                className="secondary-button"
                onClick={() => {
                  setDetailsId(null)
                  setDetails(null)
                  setDetailsError(null)
                  setPaymentAmount('')
                  setPaymentReceivedAt('')
                  setPaymentError(null)
                  setPaymentSuccess(null)
                  setReversingPaymentId(null)
                  setReversalReason('')
                  setReversalError(null)
                  setReversalSuccess(null)
                }}
              >
                হিসাব বন্ধ করুন
              </button>
            </>
          )}
        </section>
      )}

      <section className="setup" aria-label="দৈনিক collection">
        <h2>দৈনিক collection</h2>
        <form
          onSubmit={(e) => {
            e.preventDefault()
            void loadReport()
          }}
        >
          <label>
            শাখা
            <select
              value={reportBranchId || selectedBranchId}
              onChange={(e) => setReportBranchId(e.target.value)}
              disabled={reportLoading}
            >
              <option value="">ব্রাঞ্চ বাছুন</option>
              {branches.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
          </label>
          <label>
            তারিখ
            <input
              type="date"
              value={reportDate}
              onChange={(e) => setReportDate(e.target.value)}
              disabled={reportLoading}
            />
          </label>
          <button type="submit" disabled={reportLoading}>
            {reportLoading ? 'আনা হচ্ছে…' : 'রিপোর্ট দেখুন'}
          </button>
          {reportError && (
            <p className="error" role="alert">
              {reportError}
            </p>
          )}
        </form>
        {report && (
          <>
            <p>
              {report.branchName} · {report.date} — মোট জমা:{' '}
              <strong>{report.totalCollected} টাকা</strong> · মোট ফেরত:{' '}
              <strong>{report.totalReversed} টাকা</strong> · নিট:{' '}
              <strong>{report.netCollected} টাকা</strong>
            </p>

            <h3>জমা</h3>
            {report.payments.length === 0 ? (
              <p className="note">এই দিনে কোনো টাকা জমা হয়নি।</p>
            ) : (
              <table className="fee-table">
                <thead>
                  <tr>
                    <th>রসিদ নম্বর</th>
                    <th>স্টুডেন্ট</th>
                    <th>টাকা</th>
                    <th>নেওয়ার সময়</th>
                  </tr>
                </thead>
                <tbody>
                  {report.payments.map((p) => (
                    <tr key={p.id}>
                      <td>{p.receiptNumber}</td>
                      <td>{p.studentName}</td>
                      <td>{p.amount} টাকা</td>
                      <td>{new Date(p.receivedAtUtc).toLocaleString('bn-BD', { timeZone: 'Asia/Dhaka' })}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}

            <h3>ফেরত</h3>
            {report.reversals.length === 0 ? (
              <p className="note">এই দিনে কোনো পেমেন্ট ফেরত দেওয়া হয়নি।</p>
            ) : (
              <table className="fee-table">
                <thead>
                  <tr>
                    <th>রসিদ নম্বর</th>
                    <th>স্টুডেন্ট</th>
                    <th>টাকা</th>
                    <th>কারণ</th>
                    <th>সময়</th>
                  </tr>
                </thead>
                <tbody>
                  {report.reversals.map((r) => (
                    <tr key={r.id}>
                      <td>{r.receiptNumber}</td>
                      <td>{r.studentName}</td>
                      <td>{r.amount} টাকা</td>
                      <td>{r.reason}</td>
                      <td>{new Date(r.reversedAtUtc).toLocaleString('bn-BD', { timeZone: 'Asia/Dhaka' })}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </>
        )}
      </section>

      <section className="setup" aria-label="ব্রাঞ্চের বাকি">
        <h2>ব্রাঞ্চের বাকি</h2>
        <form
          onSubmit={(e) => {
            e.preventDefault()
            void loadDueReport()
          }}
        >
          <label>
            শাখা
            <select
              value={dueBranchId || selectedBranchId}
              onChange={(e) => setDueBranchId(e.target.value)}
              disabled={dueLoading}
            >
              <option value="">ব্রাঞ্চ বাছুন</option>
              {branches.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>
          </label>
          <button type="submit" disabled={dueLoading}>
            {dueLoading ? 'আনা হচ্ছে…' : 'বাকির হিসাব দেখুন'}
          </button>
          {dueError && (
            <p className="error" role="alert">
              {dueError}
            </p>
          )}
        </form>
        {dueReport && (
          <>
            <p>
              {dueReport.branchName} — মোট স্টুডেন্ট:{' '}
              <strong>{dueReport.studentCount} জন</strong> · মোট payable:{' '}
              <strong>{dueReport.totalPayable} টাকা</strong> · মোট জমা:{' '}
              <strong>{dueReport.totalPaid} টাকা</strong> · মোট বাকি:{' '}
              <strong>{dueReport.totalDue} টাকা</strong>
            </p>

            {dueReport.programs.length === 0 ? (
              <p className="note">এই শাখায় কোনো স্টুডেন্ট ভর্তি হয়নি।</p>
            ) : (
              <table className="fee-table">
                <thead>
                  <tr>
                    <th>প্রোগ্রাম</th>
                    <th>স্টুডেন্ট</th>
                    <th>মোট payable</th>
                    <th>মোট জমা</th>
                    <th>মোট বাকি</th>
                  </tr>
                </thead>
                <tbody>
                  {dueReport.programs.map((p) => (
                    <tr key={p.programId}>
                      <td>{p.programName}</td>
                      <td>{p.studentCount} জন</td>
                      <td>{p.totalPayable} টাকা</td>
                      <td>{p.totalPaid} টাকা</td>
                      <td>{p.totalDue} টাকা</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </>
        )}
      </section>

      <p className="note">
        Milestone 10 — branch due report (enrolled students grouped by program) + daily collection report
        (payments by receivedAt day, reversals by reversal day, Asia/Dhaka).
      </p>
    </main>
  )
}

export default App
