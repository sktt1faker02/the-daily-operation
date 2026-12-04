import { useQuery } from "@tanstack/react-query"
import { Button } from "@/components/ui/button"
import { complianceKeys } from "./use-compliance"

export function WordPreview({ blob, itemId, evidenceId }: { blob: Blob; itemId: string; evidenceId: string }) {
  const preview = useQuery({
    queryKey: [...complianceKeys.file(itemId, evidenceId), "docx"],
    queryFn: async () => {
      const { docxToHtml } = await import("./docx-preview-service")
      return docxToHtml(await blob.arrayBuffer())
    },
    retry: false, gcTime: 0, staleTime: Infinity, refetchOnWindowFocus: false,
  })
  if (preview.isPending) return <p role="status">Preparing Word preview…</p>
  if (preview.isError) return <div role="alert" className="space-y-3"><p>Word preview could not be generated. Download the original file to open it in Word.</p><Button variant="outline" onClick={() => void preview.refetch()}>Retry Word preview</Button></div>
  if (!preview.data.trim()) return <p className="py-6 text-sm text-muted-foreground">This document has no previewable content. Download the original file to view it in Word.</p>
  return <div className="space-y-4">
    <p className="text-xs text-muted-foreground">Word content preview. Page layout and some formatting may differ from the original.</p>
    <article role="document" aria-label="Word document content" className="min-w-0 overflow-x-auto rounded-md border bg-white p-5 text-sm leading-relaxed text-slate-900 [overflow-wrap:anywhere] [&_p]:mb-3 [&_h1]:mb-3 [&_h1]:text-2xl [&_h1]:font-bold [&_h2]:mb-3 [&_h2]:text-xl [&_h2]:font-semibold [&_h3]:mb-2 [&_h3]:text-lg [&_h3]:font-semibold [&_ul]:mb-3 [&_ul]:list-disc [&_ul]:pl-6 [&_ol]:mb-3 [&_ol]:list-decimal [&_ol]:pl-6 [&_table]:mb-4 [&_table]:w-full [&_table]:border-collapse [&_td]:border [&_td]:p-2 [&_th]:border [&_th]:p-2 [&_th]:text-left [&_img]:max-w-full" dangerouslySetInnerHTML={{ __html: preview.data }} />
  </div>
}
