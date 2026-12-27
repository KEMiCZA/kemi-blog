```text
░░▒▒▓▓█▀ KEMICZA.NFO ───────────────────── CP437 // UTF-8 // REV 2026 ▀█▓▓▒▒░░

                                      ▄▓▄                                     
  ▄█▓▓   ▄▄█▓  ▄▄▄▄▓▓▓▀▀ ▄█▓▄   ▄█▓▄   ▀    ▄▄▄▄▓▓▀▀ ▄▄▄▄▄▄▓▓▓▀   ▄▄██▓▓▄     
 ▐██▓▌ ▄██▓▀  ▐██▓▓▀▀   ▐███▓▌ ▐███▓▌ ▄█▓ ▄██▓▓▀▀    ▀▀▀▀▄██▓▀  ▄██▓▓▀██▓▌    
 ███▓▄██▓▀    ███▓▓▄▄▄  ███▓▓█▄█▀██▓▌▐██▓▌███▓▓         ▄██▓▀  ▐██▓▓▌ ▐██▓▌   
░██████▓▀░░░░░██████▓▓░░███▓▀██▓░██▓▌▐██▓▌███▓▓░░░░░░░░▄██▓▀░░░██████▓████▓░░░
░███▓▀██▓▄░░░░███▓▓▀▀░░░███▓ ▐▓▌ ██▓▌▐██▓▌███▓▓░░░░░░░▄██▓▀░░░░███▓▓▀▀▀███▓░░░
 ███▓  ▀██▓▄  ███▓▓▄▄▄▄ ███▓  ▀  ██▓▌▐██▓▌▐██▓▓▌     ▄██▓▀▄▄▄▄ ███▓▓   ███▓   
 ███▓    ▀██▓▄ ▀▀█████▓ ███▓     ██▓▌▐██▓▌ ▀██▓▓▄▄▄ ▐███▓▓███▓ ███▓▓   ███▓   
 ▓▓▓▓      ▀▓▓▄    ▀▀▀▀ ▓▓▓▓     ▓▓▓  ▓▓▓    ▀▀▀██▓▓▄ ▀▀▀▀▀▀▀  ▓▓▓▓    ▓▓▓▓   
 ▒▒▒▒        ▀▀■        ▒▒▒▒     ▒▒▒  ▒▒▒         ▀▀▀          ▒▒▒▒    ▒▒▒▒   
 ░░░░                   ░░░░     ░░░  ░░░                      ░░░░    ░░░░   

░░▒▒▓▓██▀                   ...PROUDLY PRESENTS...                   ▀██▓▓▒▒░░
                         kemicza.com  ·  .model tiny                          

░░▒▒▓▓█▀ [ RELEASE_INFO ] ─────────────────────────────────────── ▄▓▄ ▀█▓▓▒▒░░
│                                                                            │
│  Title .......... kemicza.com (Engineering Blog, Portfolio & A4 CV)        │
│  URL ............ https://kemicza.com                                      │
│  Author ......... Kemal Sinanagic (KEMiCZA) · Antwerp, Belgium             │
│  Engine ......... Astro 7 (static output, prefetchAll enabled)             │
│  Styling ........ Tailwind CSS v4 (@tailwindcss/vite) + CSS theme tokens   │
│  Highlighting ... Shiki dual-theme (github-light / vitesse-dark)           │
│  Typography ..... JetBrains Mono + Inter (self-hosted via Fontsource)      │
│  Runtime JS ..... Vanilla TS/JS only (no UI framework, no runtime CMS)     │
│  Deployment ..... GitHub Pages via GitHub Actions (Node 24)                │
│  License ........ MIT (see LICENSE)                                        │
│                                                                            │
└────────────────────────────────────────────────────────────────────────────┘

░░▒▒▓▓█▀ [ RELEASE_NOTES ] ────────────────────────────────────── ▄▓▄ ▀█▓▓▒▒░░
│                                                                            │
│  Static personal site, engineering blog, project index, and print-ready    │
│  A4 CV styled after classic scene .NFO release sheets. All content lives   │
│  in typed Markdown collections validated with Zod at build time, with no   │
│  runtime CMS or frontend framework overhead.                               │
│                                                                            │
│  ■ Layouts & Themes                                                        │
│    Dual layout (nfo / clean) and three token-driven themes (nfo-paper      │
│    default, nfo-amber, nfo-ghost) with a dev-only preview switcher.        │
│                                                                            │
│  ■ Content Pipeline                                                        │
│    Native Astro 7 Content Collections (blog, projects) with Zod schema     │
│    validation and client-side instant filtering on /blog and /projects.    │
│                                                                            │
│  ■ Syntax Highlighting                                                     │
│    Build-time Shiki dual-theme rendering with custom language aliases      │
│    (masm/x86/x64 -> asm, cs -> csharp, ps1 -> powershell), mobile-safe     │
│    horizontal scroll containers, and clipboard copy buttons.               │
│                                                                            │
│  ■ Print-Ready CV                                                          │
│    Client-anonymized resume at /cv with @media print pagination rules      │
│    and a one-click PDF export trigger.                                     │
│                                                                            │
│  ■ Ambient Visuals                                                         │
│    Scroll-driven copper progress bar, outer-margin blueprint drafting      │
│    rulers, and perspective wireframe horizon (AmbientBackdrop.astro).      │
│                                                                            │
└────────────────────────────────────────────────────────────────────────────┘

░░▒▒▓▓█▀ [ DIRECTORY_TREE ] ───────────────────────────────────── ▄▓▄ ▀█▓▓▒▒░░
│                                                                            │
│  .                                                                         │
│  ├── .github/workflows/deploy.yml   GitHub Pages CI/CD (Node 24)           │
│  ├── public/                        CNAME, favicon.svg, static assets      │
│  ├── src/                                                                  │
│  │   ├── components/                NfoAsciiBanner, NfoSectionHeader,      │
│  │   │                              AmbientBackdrop, ThemeSwitcher (dev)   │
│  │   ├── content/                                                          │
│  │   │   ├── blog/                  Markdown posts (Zod-validated)         │
│  │   │   └── projects/              Project entries (status, stack, order) │
│  │   ├── data/                      site.ts, cv.ts, nfo-art.ts             │
│  │   ├── layouts/                   Layout.astro (shell, nav, copy script) │
│  │   ├── lib/                       content.ts, shiki-code-blocks.mjs      │
│  │   ├── pages/                     /, /blog, /projects, /cv, /about       │
│  │   ├── styles/                                                           │
│  │   │   ├── themes/                nfo-amber.css, nfo-ghost.css,          │
│  │   │   │                          nfo-paper.css                          │
│  │   │   ├── ambient.css            Scroll progress, rulers, wireframe     │
│  │   │   ├── global.css             Tailwind v4 entry & typography         │
│  │   │   └── nfo-layout.css         NFO frames, tables, print rules        │
│  │   └── content.config.ts          Astro content collection schemas       │
│  ├── astro.config.mjs               Static output, Shiki, prefetch config  │
│  └── package.json                   Scripts & dependencies                 │
│                                                                            │
└────────────────────────────────────────────────────────────────────────────┘

░░▒▒▓▓█▀ [ INSTALL_&_BUILD ] ──────────────────────────────────── ▄▓▄ ▀█▓▓▒▒░░
│                                                                            │
│  Requires Node.js 24+.                                                     │
│                                                                            │
│  npm ci ................. Install dependencies from package-lock.json      │
│  npm run dev ............ Start dev server at localhost:4321 (+ switcher)  │
│  npm run check .......... Run Astro and TypeScript checks (astro check)    │
│  npm run build .......... Build static site to ./dist/                     │
│  npm run preview ........ Serve ./dist/ locally                            │
│                                                                            │
│  Deployment: pushes to main trigger .github/workflows/deploy.yml, which    │
│  builds ./dist/ and deploys to GitHub Pages (public/CNAME -> kemicza.com). │
│                                                                            │
└────────────────────────────────────────────────────────────────────────────┘

░░▒▒▓▓█▀ [ CONTACT_&_LICENSE ] ────────────────────────────────── ▄▓▄ ▀█▓▓▒▒░░
│                                                                            │
│  Web ............ https://kemicza.com                                      │
│  GitHub ......... https://github.com/KEMiCZA                               │
│  LinkedIn ....... https://www.linkedin.com/in/kemal-s-83a70b139/           │
│  Email .......... kemicza@gmail.com                                        │
│  License ........ MIT (Copyright 2026 Kemal Sinanagic)                     │
│                                                                            │
└────────────────────────────────────────────────────────────────────────────┘

 ██▀▄                                                                    ▄▀██ 
 ███▌░░░        KEMiCZA.NFO  ·  CP437 / UTF-8  ·  .MODEL TINY         ░░░▐███ 
 ██▀█▄   ▄▄▄                                                      ▄▄▄   ▄█▀██ 
 ▓▓▓ ▀▀█▄▄▄ ▀▀▀▀▀█▄▄▄▄▄▄             ▄▓▄              ▄▄▄▄▄▄█▀▀▀▀▀ ▄▄▄█▀▀ ▓▓▓ 
 ▒▒▒      ▀▀▀▀█▄▄▄▄▄   ▀▀▀▀▀██▄▄▄     ▀      ▄▄▄██▀▀▀▀▀   ▄▄▄▄▄█▀▀▀▀      ▒▒▒ 
 ░░░                 ▀▀▀▀▀▀█▄▄▄▄▄▄▄█▄▄▄▄▄▄█▄▄▄▄▄▄▄█▀▀▀▀▀▀                 ░░░ 
```

<p align="center">
  <a href="https://kemicza.com">kemicza.com</a> ·
  <a href="https://kemicza.com/blog">blog</a> ·
  <a href="https://kemicza.com/projects">projects</a> ·
  <a href="https://kemicza.com/cv">cv</a> ·
  <a href="LICENSE">license</a>
</p>
