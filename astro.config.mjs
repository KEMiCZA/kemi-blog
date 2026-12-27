// @ts-check
import { defineConfig } from 'astro/config';
import tailwindcss from '@tailwindcss/vite';
import { shikiCodeBlockWrapper } from './src/lib/shiki-code-blocks.mjs';

// https://astro.build/config
export default defineConfig({
  site: 'https://kemicza.com',
  output: 'static',
  vite: {
    plugins: [tailwindcss()],
  },
  markdown: {
    shikiConfig: {
      themes: {
        light: 'github-light',
        dark: 'vitesse-dark',
      },
      langAlias: {
        masm: 'asm',
        x86: 'asm',
        x64: 'asm',
        cs: 'csharp',
        ps1: 'powershell',
      },
      wrap: false,
      transformers: [shikiCodeBlockWrapper()],
    },
  },
  prefetch: {
    prefetchAll: true,
  },
});
