import { readFileSync } from "node:fs"
import { resolve } from "node:path"
import { describe, expect, it } from "vitest"
import { docxToHtml, sanitizeWordHtml } from "./docx-preview-service"

describe("local Word content conversion", () => {
  it("converts real DOCX headings, bold paragraphs and tables while stripping executable links", async () => {
    const bytes = Uint8Array.from(readFileSync(resolve("src/features/government-compliance/__fixtures__/word-preview.docx")))
    const html = await docxToHtml(bytes.buffer)
    const document = new DOMParser().parseFromString(html, "text/html")
    expect(document.querySelector("h1")?.textContent).toBe("Government Compliance Requirements")
    expect(document.querySelector("strong")?.textContent).toBe("Read-only Word preview")
    expect(document.querySelectorAll("tr")).toHaveLength(3)
    expect(document.body.textContent).toContain("Attach one file")
    expect(document.body.textContent).toContain("Untrusted link label")
    expect(document.querySelector("a")).toBeNull()
    expect(html).not.toContain("javascript:")
  })
  it("strips scripts, CSS, active content and external resources from converter output", () => {
    const html = sanitizeWordHtml('<style>body{display:none}</style><script>alert(1)</script><iframe src="https://example.com"></iframe><p id="preview" style="position:fixed" onclick="alert(1)">Safe text</p><img src="https://example.com/private.png" onerror="alert(1)"><svg><script>alert(1)</script></svg><a href="javascript:alert(1)">Link text</a>')
    const document = new DOMParser().parseFromString(html, "text/html")
    expect(document.querySelector("script,style,iframe,svg,a,[style],[onclick],[onerror],[id]")).toBeNull()
    expect(document.querySelector("img")?.hasAttribute("src")).toBe(false)
    expect(document.body.textContent).toContain("Safe text")
  })
  it("retains table spans and embedded raster images without external URLs", () => {
    const html = sanitizeWordHtml('<table><tr><td colspan="2">Cell</td></tr></table><img alt="Embedded" src="data:image/png;base64,YQ==">')
    expect(html).toContain('colspan="2"')
    expect(html).toContain('src="data:image/png;base64,YQ=="')
  })
  it("rejects a corrupt or non-DOCX file for the caller's download fallback", async () => {
    await expect(docxToHtml(new TextEncoder().encode("not a Word package").buffer)).rejects.toThrow()
  })
})
