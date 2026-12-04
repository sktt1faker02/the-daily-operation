import { Link, useParams } from "react-router-dom"
import { ArrowLeft, Coins } from "lucide-react"
import { LeaveAccess } from "@/features/leave/leave-access"
import { validYear } from "@/features/leave/rules"
import { ConversionEmployees } from "@/features/leave/conversion-employees"
import { YearList } from "@/features/leave/conversion-year-list"

function YearDetail() {
  const { year: yearParam } = useParams()
  const year = Number(yearParam)
  const isDetail = yearParam !== undefined
  const heading = <div className="space-y-2"><h1 className="flex items-center gap-2 text-2xl font-semibold tracking-tight"><Coins className="size-6 text-primary" aria-hidden />Leave Conversion{isDetail && validYear(year) ? ` — ${year}` : ""}</h1><p className="text-sm text-muted-foreground">Annual vacation leave conversion. Maximum of 5 VL days per employee per year.</p></div>
  return <div className="mx-auto w-full max-w-7xl space-y-6 p-4 sm:p-6 lg:p-8">
    {isDetail && <Link to="/leave-conversion" className="inline-flex items-center gap-2 text-sm text-muted-foreground hover:text-foreground"><ArrowLeft className="size-4" aria-hidden />Leave Conversion</Link>}
    {!isDetail ? <YearList heading={heading} /> : !validYear(year) ? <>{heading}<p role="alert">Select a whole year from 1900 to 9998.</p></> : <ConversionEmployees key={year} year={year} heading={heading} notice={
      <p role="note" className="rounded-md border bg-muted/30 p-4 text-sm text-muted-foreground">Daily rate is monthly basic salary ÷ 22, rounded to two decimals and saved with the transaction. Saving records the conversion values; it does not deduct leave credits or make payments. Unpaid conversions follow recorded VL for the same year. Manual limits remain editable; payable days cannot exceed recorded VL, your chosen limits or 5 days. Marking Paid deducts converted days from available VL and posts the ledger expense together. Paid rows preserve their original snapshot and show remaining VL separately. Unlock retains the deduction; re-payment applies only the difference.</p>
    } />}
  </div>
}

export default function LeaveConversionPage() {
  return <LeaveAccess><YearDetail /></LeaveAccess>
}
