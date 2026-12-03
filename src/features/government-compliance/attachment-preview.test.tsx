import { afterEach, beforeEach, describe, expect, it, vi } from "vitest"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react"
import { readFileSync } from "node:fs"
import { resolve } from "node:path"
import userEvent from "@testing-library/user-event"
import { AttachmentPreview } from "./attachment-preview"
import { complianceService } from "./compliance-service"

vi.mock("./compliance-service", () => ({ complianceService: { file: vi.fn() } }))
const close = vi.fn(), revoke = vi.fn()
function mount() { return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 } } })}><AttachmentPreview itemId="parent" evidenceId="file" name="source.pdf" close={close} /></QueryClientProvider>) }
beforeEach(() => {
  vi.resetAllMocks()
  vi.stubGlobal("URL", Object.assign(class extends URL {}, { createObjectURL: vi.fn(() => "blob:preview"), revokeObjectURL: revoke }))
  vi.mocked(complianceService.file).mockResolvedValue({ fileName: "source.pdf", mimeType: "application/pdf", blob: new Blob(["pdf"], { type: "application/pdf" }) })
})
afterEach(() => { cleanup(); vi.unstubAllGlobals() })
describe("read-only attachment preview", () => {
  it.each(["application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/octet-stream", "application/msword"])("previews DOCX content for %s without changing the download", async mimeType => {
    const bytes = Uint8Array.from(readFileSync(resolve("src/features/government-compliance/__fixtures__/word-preview.docx")))
    const blob = new Blob([bytes], { type: mimeType })
    Object.defineProperty(blob, "arrayBuffer", { value: async () => bytes.buffer })
    vi.mocked(complianceService.file).mockResolvedValue({ fileName: "requirements.docx", mimeType, blob })
    mount()
    expect(await screen.findByRole("heading", { name: "Government Compliance Requirements" }, { timeout: 5000 })).toBeVisible()
    expect(screen.getByRole("table")).toHaveTextContent("Attach one file")
    expect(screen.getByRole("button", { name: "Download file" })).toBeEnabled()
    expect(complianceService.file).toHaveBeenCalledTimes(1)
    expect(screen.queryByText(/Preview is unavailable/)).not.toBeInTheDocument()
    expect(screen.queryByRole("link", { name: "Untrusted link label" })).not.toBeInTheDocument()
  })
  it("keeps Download available if a DOCX file is damaged", async () => {
    const blob = new Blob(["not a Word zip"])
    Object.defineProperty(blob, "arrayBuffer", { value: async () => new TextEncoder().encode("not a Word zip").buffer })
    vi.mocked(complianceService.file).mockResolvedValue({ fileName: "requirements.docx", mimeType: "application/vnd.openxmlformats-officedocument.wordprocessingml.document", blob })
    mount()
    expect(await screen.findByRole("alert")).toHaveTextContent("Word preview could not be generated")
    expect(screen.getByRole("button", { name: "Download file" })).toBeEnabled()
    expect(screen.getByRole("button", { name: "Retry Word preview" })).toBeEnabled()
  })
  it("loads only the selected file and releases its URL when closed", async () => {
    const mounted = mount()
    expect(screen.getByText("Loading attachment…")).toBeVisible()
    expect(await screen.findByTitle("Preview source.pdf")).toHaveAttribute("src", "blob:preview")
    expect(complianceService.file).toHaveBeenCalledWith("parent", "file")
    expect(screen.queryByLabelText(/attachment/i)).not.toBeInTheDocument()
    mounted.unmount()
    expect(revoke).toHaveBeenCalledWith("blob:preview")
  })
  it("previews images and offers download if the image cannot display", async () => {
    vi.mocked(complianceService.file).mockResolvedValue({ fileName: "receipt.png", mimeType: "image/png", blob: new Blob(["image"]) })
    mount()
    const picture = await screen.findByRole("img", { name: "receipt.png" })
    fireEvent.error(picture)
    expect(screen.getByText(/The image could not be displayed/)).toBeVisible()
    expect(screen.getByRole("button", { name: "Download file" })).toBeEnabled()
  })
  it.each(["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "text/csv", "message/rfc822", "text/html", "image/svg+xml"])("offers download without embedding unsupported or active content: %s", async mimeType => {
    vi.mocked(complianceService.file).mockResolvedValue({ fileName: "attachment", mimeType, blob: new Blob(["content"]) })
    const { container } = mount()
    expect(await screen.findByText(/Preview is unavailable/)).toBeVisible()
    expect(container.querySelector("iframe")).toBeNull()
    expect(screen.queryByRole("img")).not.toBeInTheDocument()
    expect(screen.getByRole("button", { name: "Download file" })).toBeEnabled()
  })
  it("recovers a failed file read without showing upload controls", async () => {
    vi.mocked(complianceService.file).mockRejectedValueOnce(new Error("File unavailable")).mockResolvedValue({ fileName: "source.pdf", mimeType: "application/pdf", blob: new Blob(["pdf"]) })
    const user = userEvent.setup(); mount()
    expect(await screen.findByRole("alert")).toHaveTextContent("File unavailable")
    await user.click(screen.getByRole("button", { name: "Retry preview" }))
    expect(await screen.findByTitle("Preview source.pdf")).toBeVisible()
    expect(screen.queryByRole("button", { name: /Upload|Add evidence|Change attachment/ })).not.toBeInTheDocument()
    await user.click(screen.getAllByRole("button", { name: "Close" })[0])
    await waitFor(() => expect(close).toHaveBeenCalled())
  })
})
