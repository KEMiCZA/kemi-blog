/**
 * Native Shiki transformer for Astro 7's Sätteri Markdown pipeline.
 * Wraps each `<pre class="astro-code ...">` block in a mobile-safe container
 * with a top-right language label and Copy button.
 */

const LANG_LABELS = new Map([
  ['csharp', 'C#'],
  ['cs', 'C#'],
  ['ts', 'TS'],
  ['typescript', 'TS'],
  ['js', 'JS'],
  ['javascript', 'JS'],
  ['powershell', 'POWERSHELL'],
  ['ps1', 'POWERSHELL'],
  ['bash', 'BASH'],
  ['shell', 'BASH'],
  ['sh', 'BASH'],
  ['asm', 'ASM'],
  ['masm', 'ASM'],
  ['x86', 'ASM'],
  ['x64', 'ASM'],
  ['yaml', 'YAML'],
  ['yml', 'YAML'],
  ['json', 'JSON'],
  ['sql', 'SQL'],
  ['xml', 'XML'],
  ['html', 'HTML'],
  ['css', 'CSS'],
  ['plaintext', 'TEXT'],
  ['text', 'TEXT'],
]);

function getDisplayLanguage(rawLang) {
  const normalized = String(rawLang ?? 'text').trim().toLowerCase();
  if (!normalized) return 'TEXT';
  return LANG_LABELS.get(normalized) ?? normalized.toUpperCase();
}

export function shikiCodeBlockWrapper() {
  return {
    name: 'nfo-code-block-wrapper',
    root(hast) {
      const preIndex = hast.children.findIndex(
        (child) => child && child.type === 'element' && child.tagName === 'pre',
      );
      if (preIndex === -1) return;

      const preNode = hast.children[preIndex];
      const rawLang =
        this.options?.lang ??
        preNode.properties?.dataLanguage ??
        preNode.properties?.['data-language'] ??
        'text';
      const label = getDisplayLanguage(rawLang);

      hast.children[preIndex] = {
        type: 'element',
        tagName: 'div',
        properties: {
          className: ['code-block'],
        },
        children: [
          {
            type: 'element',
            tagName: 'div',
            properties: {
              className: ['code-block-header'],
            },
            children: [
              {
                type: 'element',
                tagName: 'span',
                properties: {
                  className: ['code-block-lang'],
                },
                children: [{ type: 'text', value: label }],
              },
              {
                type: 'element',
                tagName: 'button',
                properties: {
                  type: 'button',
                  className: ['code-block-copy'],
                  'aria-label': 'Copy code',
                },
                children: [{ type: 'text', value: 'Copy' }],
              },
            ],
          },
          preNode,
        ],
      };
    },
  };
}
