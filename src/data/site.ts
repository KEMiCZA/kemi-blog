export interface SocialLink {
  label: string;
  href: string;
  display: string;
  external?: boolean;
}

export const siteData = {
  brand: 'kemicza',
  domain: 'kemicza.com',
  name: 'Kemal Sinanagic',
  headline: 'Senior .NET, M365 & Azure Systems Architect',
  location: 'Antwerp, Belgium',
  description:
    'Engineering notes on .NET, Azure integrations, SharePoint internals, and automation - plus a print-ready CV.',
  heroIntro:
    'Building reliable .NET backends, Azure integration platforms, and document automation pipelines. Notes from production edge cases, architecture trade-offs, and low-level tinkering.',
  aboutParagraphs: [
    'I am a Senior .NET, M365 & Azure Systems Architect based in Antwerp, Belgium, with over a decade of hands-on experience designing backend systems, enterprise integrations, and automated document workflows.',
    'My work spans greenfield platform architecture, cloud migrations, CI/CD and Infrastructure as Code standardization, and debugging the stubborn integration edge cases that sit between legacy platforms and modern cloud services.',
    'Outside client delivery, I contribute to open-source tooling, experiment with AI-accelerated prototyping and automated release pipelines, and occasionally dip back into low-level x86/x64 assembly and scene-inspired design.',
  ],
  socials: [
    {
      label: 'GitHub',
      href: 'https://github.com/KEMiCZA',
      display: 'github.com/KEMiCZA',
      external: true,
    },
    {
      label: 'LinkedIn',
      href: 'https://www.linkedin.com/in/kemal-s-83a70b139/',
      display: 'linkedin.com/in/kemal-s-83a70b139',
      external: true,
    },
    {
      label: 'X',
      href: 'https://x.com/kemicza',
      display: 'x.com/kemicza',
      external: true,
    },
    {
      label: 'Email',
      href: 'mailto:kemicza@gmail.com',
      display: 'kemicza@gmail.com',
      external: false,
    },
  ] satisfies SocialLink[],
} as const;
