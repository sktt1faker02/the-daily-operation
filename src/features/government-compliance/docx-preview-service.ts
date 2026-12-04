import mammoth from "mammoth/mammoth.browser"
import DOMPurify from "dompurify"

export function sanitizeWordHtml(html: string): string {
  // Document content gets no scripts, styles, forms, links, frames, SVG or
  // external resources. Only embedded raster images can have a source URI.
  return DOMPurify.sanitize(html, {
    ALLOWED_TAGS: ["p", "br", "h1", "h2", "h3", "h4", "h5", "h6", "strong", "em", "b", "i", "u", "s", "sup", "sub", "ul", "ol", "li", "table", "thead", "tbody", "tr", "td", "th", "blockquote", "pre", "code", "img"],
    ALLOWED_ATTR: ["colspan", "rowspan", "src", "alt"],
    ADD_URI_SAFE_ATTR: ["colspan", "rowspan", "alt"],
    ALLOWED_URI_REGEXP: /^data:image\/(?:png|jpeg|gif|webp);base64,[a-z0-9+/=]+$/i,
    ALLOW_DATA_ATTR: false,
    ALLOW_ARIA_ATTR: false,
  })
}

export async function docxToHtml(arrayBuffer: ArrayBuffer): Promise<string> {
  const result = await mammoth.convertToHtml({ arrayBuffer }, {
    externalFileAccess: false,
    includeEmbeddedStyleMap: false,
    convertImage: mammoth.images.imgElement(async image => {
      if (!["image/png", "image/jpeg", "image/gif", "image/webp"].includes(image.contentType)) return { src: "" }
      return { src: `data:${image.contentType};base64,${await image.readAsBase64String()}` }
    }),
  })
  return sanitizeWordHtml(result.value)
}
