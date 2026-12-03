import { useEffect, useState } from "react"
import { Download } from "lucide-react"
import { Button } from "@/components/ui/button"
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog"
import { useComplianceFile } from "./use-compliance"
import { WordPreview } from "./word-preview"

function useFileUrl(blob: Blob | undefined) {
  const [url, setUrl] = useState<string>()
  useEffect(() => {
    if (!blob) return
    const next = URL.createObjectURL(blob)
    setUrl(next)
    return () => URL.revokeObjectURL(next)
  }, [blob])
  return url
}

export function AttachmentPreview({ itemId, evidenceId, name, close }: { itemId: string; evidenceId: string; name: string; close: () => void }) {
  const file = useComplianceFile(itemId, evidenceId)
  const url = useFileUrl(file.data?.blob)
  const mimeType = file.data?.mimeType.toLowerCase().split(";")[0]
  const image = ["image/jpeg", "image/png", "image/gif", "image/webp", "image/avif", "image/bmp"].includes(mimeType ?? "")
  const pdf = mimeType === "application/pdf"
  const word = mimeType === "application/vnd.openxmlformats-officedocument.wordprocessingml.document" || (file.data?.fileName ?? name).toLowerCase().endsWith(".docx")
  const [imageError, setImageError] = useState(false)
  return <Dialog open onOpenChange={open => { if (!open) close() }}><DialogContent className="flex max-h-[90dvh] flex-col gap-0 overflow-hidden p-0 sm:max-w-5xl">
    <DialogHeader className="shrink-0 border-b px-5 py-4 pr-12 text-left"><DialogTitle className="break-all">{file.data?.fileName ?? name}</DialogTitle><DialogDescription>Read-only attachment. Use Edit to upload or change files.</DialogDescription></DialogHeader>
    <div className="min-h-0 overflow-auto p-5">
      {file.isPending && <p role="status">Loading attachment…</p>}
      {file.isError && <div role="alert" className="space-y-3"><p>{file.error.message}</p><Button variant="outline" onClick={() => void file.refetch()}>Retry preview</Button></div>}
      {file.data && url && !file.isError && (word ? <WordPreview blob={file.data.blob} itemId={itemId} evidenceId={evidenceId} /> : pdf ? <iframe title={`Preview ${file.data.fileName}`} src={url} className="h-[60dvh] w-full rounded-md border" /> : image && !imageError ? <img src={url} alt={file.data.fileName} onError={() => setImageError(true)} className="mx-auto max-h-[60dvh] max-w-full object-contain" /> : <p className="py-8 text-center text-sm text-muted-foreground">{imageError ? "The image could not be displayed." : "Preview is unavailable for this file type."} Download the file to open it in its usual app.</p>)}
    </div>
    <DialogFooter className="shrink-0 border-t px-5 py-4"><Button variant="outline" onClick={close}>Close</Button>{file.data && url && !file.isError && <Button onClick={() => { const link = document.createElement("a"); link.href = url; link.download = file.data!.fileName; link.click() }}><Download className="size-4" aria-hidden />Download file</Button>}</DialogFooter>
  </DialogContent></Dialog>
}
