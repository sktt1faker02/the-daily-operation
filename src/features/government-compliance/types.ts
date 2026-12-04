export interface Choice { value: number; label: string }
export interface ComplianceOptions { agencies: Choice[]; paymentTypes: Choice[]; maxEncodedFileBytes: number; blockedExtensions: string }
export interface Month { year: string; month: string }
export interface ComplianceItem {
  id: string; version: string; name: string; year: number; month: number; agency: number; paymentType: number;
  dueDate: string; amount: string | null; status: "pending" | "paid"; paymentDate: string | null;
  paidOn: string | null; paidBy: string | null; unlockedOn: string | null; unlockedBy: string | null;
  copiedFrom: string | null; ledgerId: string | null; ledgerAmount: string | null;
}
export interface Evidence { id: string; version: string; name: string; category: number; referenceType: "file" | "url"; url: string | null; fileReady: boolean; fileName: string | null; copiedFile: boolean }
export interface ComplianceDetail { item: ComplianceItem; evidence: Evidence[] }
export interface CompliancePage { rows: ComplianceItem[]; next: string | null }
export interface ComplianceMonthSummary {
  year: number; month: number; count: number; paidCount: number; unentered: number;
  total: string; paid: string; pending: string;
}
export interface ItemValues extends Month { agency: string; paymentType: string; dueDate: string; amount: string }
export interface CopyPreview { count: number; evidenceCount: number; supported: boolean; workLimit: number; revision: string }
export interface DeleteMonthPreview { count: number; paidCount: number; supported: boolean; workLimit: number; revision: string }
